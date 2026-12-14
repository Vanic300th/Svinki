using System;
using System.Collections;
using System.Linq;
using FishNet.Connection;
using FishNet.Managing.Scened;
using FishNet.Object;
using UnityEngine;
using UnityEngine.SceneManagement;
using SceneManager = UnityEngine.SceneManagement.SceneManager;

public sealed partial class NetworkLobby
{
    public void Ready(bool value) => Send(SessionAction.Ready, value);
    public void StartRound() => Send(SessionAction.Start);
    public void EndRound() => FinishReady(true);

    public void FinishReady(bool value)
    {
    }

    private void PresentOfflineOutfit()
    {
        if (Results != null) return;
        var rules = OutfitRatingCatalog.Load();
        if (rules == null)
        {
            Report("Outfit rating rules could not be found.");
            return;
        }
        var player = PlayerRegistry.Players.FirstOrDefault(p => p != null && p.IsLocal);
        if (player == null) return;
        BeginRunwayClock();
        offlineResults = new OutfitRoundResults
        {
            round = offlineRound,
            entries = new[]
            {
                OutfitRoundResults.Rate(rules, "offline", Nickname,
                    player.GetComponentInChildren<PigAppearance>(true)?.FaceCode ?? SelectedAppearance,
                    player.Outfit.Items, !player.IsAlive)
            }
        };
        InventoryOpen = false;
        CargoOpen = false;
        MenuVisible = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Changed?.Invoke();
    }

    public void ContinueAfterResults()
    {
        if (!Offline)
        {
            Send(SessionAction.Continue);
            return;
        }
        if (!Busy) StartCoroutine(RestartOffline());
    }

    private void BeginRound()
    {
        if (phase != SessionPhase.Lobby || !gameSelected || !AllInStartLift()) return;
        try
        {
            var defaultItems = playerPrefab.GetComponent<PlayerOutfit>().StartingItems.Select(p => p.name).ToArray();
            CheckpointStore.Write(new SessionCheckpoint
            {
                round = round,
                scene = SelectedGameScene,
                players = members.Values.Select(p => new CheckpointPlayer
                {
                    id = p.Id,
                    nickname = p.Name,
                    outfit = resume?.players.FirstOrDefault(saved => saved.id == p.Id)?.outfit ?? defaultItems
                }).ToArray()
            });
        }
        catch (Exception error)
        {
            Report("Could not start the round: checkpoint could not be saved. " + error.Message);
            return;
        }
        phase = SessionPhase.Loading;
        DespawnSessionAvatars();
        ResetRoundPhotos();
        foreach (Member member in members.Values)
        {
            member.Spectator = false;
            member.FinishReady = false;
            member.Eliminated = false;
        }
        var data = new SceneLoadData(SelectedGameScene) { ReplaceScenes = ReplaceOption.OnlineOnly };
        data.Options.AllowStacking = false;
        manager.SceneManager.LoadConnectionScenes(connections.Keys.ToArray(), data);
        Publish();
    }

    private void OnLoadEnd(SceneLoadEndEventArgs args)
    {
        Scene presentation = args.LoadedScenes.FirstOrDefault(scene => SessionGameModes.IsGameplayScene(scene.name) || scene.name == FriendslopSceneName);
        if (!presentation.IsValid())
            foreach (string skipped in args.SkippedSceneNames.Where(SessionGameModes.IsGameplayScene))
            {
                presentation = SceneManager.GetSceneByName(skipped);
                if (presentation.IsValid()) break;
            }
        if (!presentation.IsValid() && args.SkippedSceneNames.Contains(FriendslopSceneName))
            presentation = SceneManager.GetSceneByName(FriendslopSceneName);
        if (presentation.IsValid() && presentation.isLoaded) SceneManager.SetActiveScene(presentation);
        if (args.QueueData.AsServer && phase == SessionPhase.Lobby && presentation.name == FriendslopSceneName)
        {
            roundScene = presentation;
            Publish();
            return;
        }
        if (!args.QueueData.AsServer || phase != SessionPhase.Loading) return;
        Scene loaded = args.LoadedScenes.FirstOrDefault(scene => scene.name == SelectedGameScene);
        if (!loaded.IsValid() && args.SkippedSceneNames.Contains(SelectedGameScene))
            loaded = SceneManager.GetSceneByName(SelectedGameScene);
        if (!loaded.IsValid() || !loaded.isLoaded) return;
        roundScene = loaded;
        if (selectedGame == SessionGameMode.BecomeAModel)
        {
            RoundClothingLayout.Begin(roundScene);
            RoundWorldLayout.Begin(roundScene);
            RoundMonkeySpawner.Begin(roundScene, members.Values.Count(p => !p.Spectator));
            phase = SessionPhase.Round;
        }
        else BeginGrandpaSelection();
        Publish();
    }

    private void OnPresence(ClientPresenceChangeEventArgs args)
    {
        if (!args.Added || !connections.TryGetValue(args.Connection, out Member member) || member.Spectator ||
            (phase == SessionPhase.Lobby ? args.Scene.name != FriendslopSceneName : args.Scene != roundScene)) return;
        if (phase == SessionPhase.Lobby) roundScene = args.Scene;
        if (IsGrandpaSelection(phase) || phase == SessionPhase.Loading || phase == SessionPhase.Returning) return;
        SpawnMember(member, args.Connection);
    }

    private void SpawnMember(Member member, NetworkConnection connection)
    {
        if (member.Avatar != null)
        {
            member.Avatar.GiveOwnership(connection);
            return;
        }
        int slot = members.Values.ToList().IndexOf(member);
        var role = phase == SessionPhase.Round && selectedGame == SessionGameMode.GrandpasFridge
            ? member.GrandpaRole : GrandpaRole.None;
        bool inLobby = role == GrandpaRole.None && phase == SessionPhase.Lobby;
        Vector3 spawn = inLobby ? LobbySpawn(slot)
            : role == GrandpaRole.None ? new Vector3((slot % 3 - 1) * 1.5f, .05f, -3 + slot / 3 * 1.5f)
            : GrandpaSpawnPosition(member);
        Quaternion facing = role == GrandpaRole.Pig ? HouseLayout.PigFacing(roundScene, spawn) : inLobby ? LobbyFacing(spawn) : Quaternion.identity;
        NetworkObject player = Instantiate(playerPrefab, spawn, facing);
        string[] saved = resume?.players.FirstOrDefault(p => p.id == member.Id)?.outfit;
        if (saved != null) player.GetComponent<NetworkPlayer>().RestoreOutfit(saved);
        player.GetComponent<NetworkPlayer>().SetIdentity(member.Id, member.Name);
        player.GetComponent<NetworkPlayer>().SetAppearance(member.Appearance);
        player.GetComponent<NetworkPlayer>().SetGrandpaRole(role, member.PigClassId);
        manager.ServerManager.Spawn(player, connection, roundScene);
        member.Avatar = player;
        if (member.Eliminated) player.GetComponent<NetworkPlayer>().RestoreEliminated();
    }

    private static Vector3 LobbySpawn(int slot)
    {
        int column = slot % 3;
        float side = column == 0 ? 0f : column == 1 ? -1.2f : 1.2f;
        return new Vector3(1.2f + slot / 3 * 1.4f, .05f, -24.1f + side);
    }

    private static Quaternion LobbyFacing(Vector3 spawn)
    {
        Vector3 toward = new Vector3(-4.19f, spawn.y, -25.55f) - spawn;
        return Quaternion.LookRotation(toward);
    }

    private void ReturnToLobby()
    {
        phase = SessionPhase.Returning;
        grandpaSelectionDeadline = 0;
        foreach (Member member in members.Values)
        {
            if (member.Avatar != null) manager.ServerManager.Despawn(member.Avatar);
            member.Avatar = null;
            member.Ready = false;
            member.Spectator = false;
            member.FinishReady = false;
            member.Eliminated = false;
        }
        Publish();
        manager.SceneManager.UnloadConnectionScenes(connections.Keys.ToArray(), new SceneUnloadData(roundScene));
    }

    private void PresentOutfits()
    {
        var rules = OutfitRatingCatalog.Load();
        if (rules == null)
        {
            Report("Outfit rating rules could not be found.");
            return;
        }
        var entries = members.Values.Where(p => !p.Spectator && p.Avatar != null).Select(p =>
            OutfitRoundResults.Rate(rules, p.Id, p.Name, p.Appearance, p.Avatar.GetComponent<PlayerOutfit>().Items,
                p.Eliminated || p.Avatar.GetComponent<NetworkPlayer>().IsDead))
            .OrderByDescending(p => p.rating.score).ThenBy(p => p.nickname, StringComparer.Ordinal).ToArray();
        roundResults = new OutfitRoundResults { round = round, entries = entries };
        BeginRunwayClock();
        phase = SessionPhase.Results;
        Publish();
    }

    private void TryFinishRound()
    {
        if (!hosting || phase != SessionPhase.Round || selectedGame != SessionGameMode.BecomeAModel) return;
        var all = members.Values.Where(p => !p.Spectator).ToArray();
        if (all.Length > 0 && all.All(p => p.Eliminated))
        {
            PresentOutfits();
            return;
        }
        var participants = all.Where(p => !p.Eliminated).ToArray();
        var station = RoundFinishStation.ForScene(roundScene);
        var lift = station?.Elevator;
        if (lift == null) return;
        int inside = participants.Count(p => p.Connection != null && p.Avatar != null && station.Contains(p.Avatar.GetComponent<PlayerAvatar>()));
        if (lift.Step(inside, participants.Length, participants.All(p => p.Connection != null && p.Avatar != null))) PresentOutfits();
    }

    public bool CanEditOutfit(NetworkPlayer player) => hosting && phase == SessionPhase.Round && player != null &&
        members.TryGetValue(player.ParticipantId, out Member member) && member.Avatar == player.NetworkObject && !member.Spectator
            && !member.Eliminated && !player.IsDead;

    public void PlayerEliminated(NetworkPlayer player)
    {
        if (!hosting || player == null || !player.IsDead || !members.TryGetValue(player.ParticipantId, out Member member)) return;
        member.Eliminated = true;
        member.FinishReady = false;
        Publish();
        TryFinishRound();
    }

    public void PlayerRevived(NetworkPlayer player)
    {
        if (!hosting || phase != SessionPhase.Round || player == null || player.IsDead || !members.TryGetValue(player.ParticipantId, out var member))
            return;
        member.Eliminated = false;
        member.FinishReady = false;
        Publish();
    }

    public void RestartOfflineRound()
    {
        if (Offline && IsEliminated && !Busy) StartCoroutine(RestartOffline());
    }

    private IEnumerator RestartOffline()
    {
        Busy = true;
        Scene scene = SceneManager.GetSceneByName(SelectedGameScene);
        if (scene.IsValid())
        {
            var unload = SceneManager.UnloadSceneAsync(scene);
            while (unload != null && !unload.isDone) yield return null;
        }
        offlineRound++;
        ClearGameVotes();
        offlineResults = null;
        Busy = false;
        LoadOfflineWorld(FriendslopSceneName);
    }

    public void OutfitChanged(NetworkPlayer player)
    {
        if (CanEditOutfit(player) && members.TryGetValue(player.ParticipantId, out Member member) && member.FinishReady)
        {
            member.FinishReady = false;
            Publish();
        }
    }

    private void OnUnloadEnd(SceneUnloadEndEventArgs args)
    {
        if (!args.QueueData.AsServer || phase != SessionPhase.Returning) return;
        roundScene = default;
        phase = SessionPhase.Lobby;
        round++;
        resume = null;
        ClearGameVotes();
        roundResults = null;
        foreach (Member member in members.Values.Where(p => p.Connection == null).ToArray()) RemoveMember(member);
        Publish();
        LoadFriendslop(connections.Keys.ToArray());
    }
}
