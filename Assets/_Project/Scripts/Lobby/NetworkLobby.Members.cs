using System.Collections;
using System.Linq;
using FishNet.Connection;
using FishNet.Managing.Scened;
using FishNet.Transporting;
using UnityEngine;

public sealed partial class NetworkLobby
{
    public long SelectedAppearance => PigFace.Selected;

    public bool CanCustomizeAppearance => !Busy && (Offline
        ? OfflineLobbyAvatar() != null
        : Snapshot.phase == SessionPhase.Menu || Snapshot.phase == SessionPhase.Lobby);

    private static PlayerAvatar OfflineLobbyAvatar() => PlayerRegistry.Players.FirstOrDefault(player =>
        player != null && player.IsLocal && player.gameObject.scene.name == FriendslopSceneName);

    public void SelectAppearance(long value)
    {
        if (!CanCustomizeAppearance) return;
        PigFace.SaveSelection(value);
        if (Offline)
            OfflineLobbyAvatar()?.GetComponentInChildren<PigAppearance>(true)?.Apply(SelectedAppearance);
        else if (InSession)
            Send(SessionAction.Appearance);
    }

    public void ToggleAdmission() => Send(SessionAction.ToggleAdmission);
    public void Kick(string target) => Send(SessionAction.Kick, false, target);

    private void OnRequest(NetworkConnection connection, SessionRequest request, Channel channel)
    {
        if (request.Action == SessionAction.Hello)
        {
            AdmitGuest(connection, request);
            return;
        }
        if (!connections.TryGetValue(connection, out Member caller)) return;
        if (HandleRequest(caller, request)) Publish();
    }

    private void AdmitGuest(NetworkConnection connection, SessionRequest request)
    {
        if (connections.ContainsKey(connection)) return;
        string refusal = AdmissionRefusal(connection, request, out Member member);
        if (refusal != null)
        {
            Reject(connection, refusal);
            return;
        }
        if (member == null) member = AddMember(request);
        member.Connection = connection;
        member.ReservedUntil = 0;
        member.Ready = false;
        connections.Add(connection, member);
        Publish();
        SendSessionScenes(connection);
    }

    private string AdmissionRefusal(NetworkConnection connection, SessionRequest request, out Member member)
    {
        member = null;
        string id = request.Identity;
        if (request.Version != ProtocolVersion || string.IsNullOrEmpty(id) || id.Length > 64) return "Incompatible game version.";
        if (online && manager.TransportManager.Transport.GetConnectionAddress(connection.ClientId) != id)
            return "Could not verify the guest profile.";
        if (banned.Contains(id)) return "The host removed you from this session.";
        members.TryGetValue(id, out member);
        if (member != null && member.Connection != null) return "This profile is already connected.";
        bool returning = member != null && member.ReservedUntil > Time.unscaledTime;
        if (!returning && (admissionClosed || members.Count >= Capacity || phase == SessionPhase.Loading
            || phase == SessionPhase.Returning || IsGrandpaSelection(phase)))
            return admissionClosed ? "The host closed the lobby to new players." : "The lobby is full or changing rounds. Try again later.";
        return null;
    }

    private Member AddMember(SessionRequest request)
    {
        var member = new Member
        {
            Id = request.Identity,
            Name = CleanNickname(request.Nickname),
            Spectator = phase == SessionPhase.Round || phase == SessionPhase.Results,
            ColorSlot = Enumerable.Range(0, Capacity).First(slot => members.Values.All(p => p.ColorSlot != slot)),
            Appearance = PigFace.Sanitize(request.Appearance)
        };
        members.Add(request.Identity, member);
        return member;
    }

    private void SendSessionScenes(NetworkConnection connection)
    {
        if (phase == SessionPhase.Lobby) LoadFriendslop(connection);
        else if (roundScene.IsValid() && (phase == SessionPhase.Round || phase == SessionPhase.Results || IsGrandpaSelection(phase)))
            manager.SceneManager.LoadConnectionScenes(connection, new SceneLoadData(roundScene));
    }

    private bool HandleRequest(Member caller, SessionRequest request)
    {
        switch (request.Action)
        {
            case SessionAction.Appearance:
                ChangeAppearance(caller, request.Appearance);
                break;
            case SessionAction.RunwayReact:
                ReactOnRunway(caller, request.Target);
                break;
            case SessionAction.RunwayControl:
                AcceptRunwayMovement(caller, request.Target);
                break;
            case SessionAction.RunwayPose:
                ChooseRunwayPose(caller, request.Target);
                break;
            case SessionAction.GrandpaVolunteer:
                return AcceptGrandpaVolunteer(caller, request.Value);
            case SessionAction.GrandpaPreviewClass:
                return AcceptClassPreview(caller, request.Target);
            case SessionAction.GrandpaConfirmClass:
                return AcceptClassChoice(caller, request.Target);
            case SessionAction.ChoosingGame:
                caller.ChoosingGame = request.Value && InLobbyRoom(caller);
                break;
            case SessionAction.ReturnToLobby:
                if (caller.Id == hostIdentity && phase == SessionPhase.Round && selectedGame == SessionGameMode.GrandpasFridge)
                    ReturnToLobby();
                break;
            case SessionAction.Continue:
                if (caller.Id == hostIdentity && phase == SessionPhase.Results
                    && ServerRunwayElapsed >= (roundResults?.entries.Length ?? 0) * FinalRunwayView.SecondsPerPlayer)
                    ReturnToLobby();
                break;
            case SessionAction.ToggleAdmission:
                if (caller.Id == hostIdentity) admissionClosed = !admissionClosed;
                break;
            case SessionAction.Kick:
                KickMember(caller, request.Target);
                break;
            case SessionAction.Leave:
                if (caller.Id != hostIdentity) RemoveMember(caller);
                break;
        }
        return true;
    }

    private void ChangeAppearance(Member caller, long appearance)
    {
        if (phase == SessionPhase.Lobby)
        {
            caller.Appearance = PigFace.Sanitize(appearance);
            if (caller.Avatar != null) caller.Avatar.GetComponent<NetworkPlayer>().SetAppearance(caller.Appearance);
            caller.Ready = false;
        }
    }

    private void KickMember(Member caller, string target)
    {
        if (caller.Id == hostIdentity && target != hostIdentity && members.TryGetValue(target ?? "", out Member kicked))
        {
            banned.Add(kicked.Id);
            RemoveMember(kicked);
            eos.Kick(kicked.Id);
            if (kicked.Connection != null) Reject(kicked.Connection, "The host removed you from the session.");
        }
    }

    private void Reject(NetworkConnection connection, string message)
    {
        manager.ServerManager.Broadcast(connection, new SessionMessage { Error = message, Terminal = true });
        StartCoroutine(DisconnectSoon(connection));
    }

    private IEnumerator DisconnectSoon(NetworkConnection connection)
    {
        yield return new WaitForSecondsRealtime(0.3f);
        if (connection.IsActive) connection.Disconnect(true);
    }

    private void OnRemoteState(NetworkConnection connection, RemoteConnectionStateArgs args)
    {
        if (args.ConnectionState != RemoteConnectionState.Stopped || !connections.TryGetValue(connection, out Member member)) return;
        connections.Remove(connection);
        member.Connection = null;
        member.Ready = false;
        member.FinishReady = false;
        member.ChoosingGame = false;
        if (closing) return;
        if (member.Id == hostIdentity)
        {
            EndFromService("The host ended the session.");
            return;
        }
        if (phase == SessionPhase.Round || phase == SessionPhase.Lobby || IsGrandpaSelection(phase))
        {
            member.ReservedUntil = Time.unscaledTime + ReconnectGrace;
            if (member.Avatar != null) member.Avatar.GetComponent<NetworkPlayer>().FreezeDisconnected();
        }
        else RemoveMember(member);
        Publish();
    }

    private void RemoveMember(Member member)
    {
        for (int slot = 0; slot < 6; slot++) lockerStore.Put(LockerKey(member.Id, slot), null);
        if (member.Avatar != null && member.Avatar.IsSpawned) manager.ServerManager.Despawn(member.Avatar);
        member.Avatar = null;
        members.Remove(member.Id);
        if (member.Connection != null) connections.Remove(member.Connection);
        TallyGameVotes();
    }
}
