using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum GrandpaRole : byte { None, Pig, Hunter }

public sealed partial class NetworkLobby
{
    private const double GrandpaChoiceSeconds = 30;
    private const double GrandpaLoadTimeout = 20;
    private const double GrandpaClassSeconds = 15;
    private double grandpaSelectionDeadline;
    private double grandpaLoadDeadline;
    private bool grandpaSoloChoice;
    internal bool CanEatGrandpaFood(NetworkPlayer player) =>
        selectedGame == SessionGameMode.GrandpasFridge && player.HouseRole == GrandpaRole.Pig &&
        player.gameObject.scene == roundScene && CanEditOutfit(player);
    private Scene offlineGrandpaClassScene;
    private string chosenPigClassId = PigClassPreset.DefaultId;

    public string ChosenPigClassId => chosenPigClassId;
    public string OfflinePigClassId { get; private set; } = PigClassPreset.DefaultId;

    private const string DefaultHunterClassId = "grandpa-standard";
    private static bool IsGrandpaSelection(SessionPhase state) =>
        state == SessionPhase.ChoosingGrandpaRoles || state == SessionPhase.ChoosingGrandpaClasses;
    private static bool HouseLoaded => SceneManager.GetSceneByName(SessionGameModes.GrandpaScene).isLoaded;

    public bool ChoosingGrandpaRole => !Offline && Snapshot.phase == SessionPhase.ChoosingGrandpaRoles && HouseLoaded;
    public bool ChoosingGrandpaClass => Offline ? offlineGrandpaClassScene.isLoaded :
        Snapshot.phase == SessionPhase.ChoosingGrandpaClasses && HouseLoaded;
    public bool ChoosingSoloGrandpaClass => ChoosingGrandpaClass && (Offline || Snapshot.grandpaSoloChoice);
    public GrandpaRole AssignedGrandpaRole => Offline ? GrandpaRole.Pig : LocalGrandpaChoice?.grandpaRole ?? GrandpaRole.None;
    public ParticipantSnapshot LocalGrandpaChoice => Snapshot.players.FirstOrDefault(player => player.id == identity);
    public int GrandpaChoiceRemaining => Mathf.CeilToInt((float)System.Math.Max(0, Snapshot.grandpaSelectionDeadline - GrandpaClock));
    public float GrandpaChoiceProgress => Snapshot.grandpaSelectionDeadline <= 0 ? 0f :
        1f - (float)(System.Math.Max(0, Snapshot.grandpaSelectionDeadline - GrandpaClock) /
        (Snapshot.phase == SessionPhase.ChoosingGrandpaRoles ? GrandpaChoiceSeconds : GrandpaClassSeconds));
    private double GrandpaClock => manager.TimeManager.TicksToTime(manager.TimeManager.Tick);

    public void VolunteerForGrandpa(bool volunteer) => Send(SessionAction.GrandpaVolunteer, volunteer);

    public void ChoosePigClass(string id)
    {
        if (!ChoosingGrandpaClass || AssignedGrandpaRole != GrandpaRole.Pig || PigClassPreset.Find(id) == null ||
            PigClassFull(id) || LocalGrandpaChoice?.grandpaClassReady == true) return;
        chosenPigClassId = id;
        if (!Offline) Send(SessionAction.GrandpaPreviewClass, target: id);
        Changed?.Invoke();
    }

    public bool PigClassFull(string id)
    {
        var preset = PigClassPreset.Find(id);
        if (Offline || preset == null || preset.MaxPerTeam <= 0) return false;
        return Snapshot.players.Count(player => player.id != identity && player.grandpaClassReady && player.pigClassId == id) >= preset.MaxPerTeam;
    }

    public async void ConfirmGrandpaClass()
    {
        var role = AssignedGrandpaRole;
        if (!ChoosingGrandpaClass || role == GrandpaRole.None) return;
        if (PigClassPreset.Find(chosenPigClassId) == null) chosenPigClassId = PigClassPreset.DefaultId;
        if (!Offline)
        {
            Send(SessionAction.GrandpaConfirmClass, target: role == GrandpaRole.Hunter ? DefaultHunterClassId : chosenPigClassId);
            return;
        }
        if (Busy) return;

        var scene = offlineGrandpaClassScene;
        offlineGrandpaClassScene = default;
        try
        {
            OfflinePigClassId = chosenPigClassId;
            Vector3 spawn = HouseLayout.PigSpawn(scene, 1);
            var player = SpawnOfflineAvatar(scene, spawn, HouseLayout.PigFacing(scene, spawn));
            player.GetComponent<PlayerAvatar>().SetPigClass(PigClassPreset.Find(OfflinePigClassId) ?? PigClassPreset.Default);
            MenuVisible = false;
            Report(SessionGameModes.Title(SelectedGame) + ". Esc — menu.");
        }
        catch (System.Exception error) { await StopSession(); Report(error.Message); }
    }

    private void BeginGrandpaSelection()
    {
        grandpaSoloChoice = members.Count == 1;
        phase = SessionPhase.ChoosingGrandpaClasses;
        grandpaSelectionDeadline = 0;
        grandpaLoadDeadline = GrandpaClock + GrandpaLoadTimeout;
        foreach (var member in members.Values)
        {
            member.WantsGrandpa = false;
            member.GrandpaRole = GrandpaRole.Pig;
            member.GrandpaClassReady = false;
            member.PigClassId = PigClassPreset.DefaultId;
            member.ClassPreviewId = null;
        }
    }

    private bool InGrandpaHouse(Member member) => member.Connection?.IsActive == true &&
        member.Connection.Scenes.Contains(roundScene);

    private bool CanChooseGrandpaRole(Member member) => phase == SessionPhase.ChoosingGrandpaRoles &&
        InGrandpaHouse(member) && (grandpaSelectionDeadline == 0 || GrandpaClock < grandpaSelectionDeadline);

    private bool CanConfirmGrandpaClass(Member member, string id) => phase == SessionPhase.ChoosingGrandpaClasses &&
        member.GrandpaRole != GrandpaRole.None && !member.GrandpaClassReady && InGrandpaHouse(member) &&
        (member.GrandpaRole == GrandpaRole.Hunter ? id == DefaultHunterClassId : PigClassAvailable(member, id)) &&
        (grandpaSelectionDeadline == 0 || GrandpaClock < grandpaSelectionDeadline);

    private bool CanPreviewPigClass(Member member, string id) => phase == SessionPhase.ChoosingGrandpaClasses &&
        member.GrandpaRole == GrandpaRole.Pig && !member.GrandpaClassReady && member.ClassPreviewId != id &&
        PigClassAvailable(member, id) && (grandpaSelectionDeadline == 0 || GrandpaClock < grandpaSelectionDeadline);

    private bool AcceptGrandpaVolunteer(Member caller, bool wants)
    {
        if (!CanChooseGrandpaRole(caller)) return false;
        caller.WantsGrandpa = wants;
        return true;
    }

    private bool AcceptClassPreview(Member caller, string id)
    {
        if (!CanPreviewPigClass(caller, id)) return false;
        caller.ClassPreviewId = id;
        return true;
    }

    private bool AcceptClassChoice(Member caller, string id)
    {
        if (!CanConfirmGrandpaClass(caller, id)) return false;
        caller.GrandpaClassReady = true;
        if (caller.GrandpaRole == GrandpaRole.Pig) caller.PigClassId = id;
        return true;
    }

    private bool PigClassAvailable(Member member, string id)
    {
        var preset = PigClassPreset.Find(id);
        if (preset == null) return false;
        return preset.MaxPerTeam <= 0 ||
            members.Values.Count(other => other != member && other.GrandpaClassReady && other.PigClassId == id) < preset.MaxPerTeam;
    }

    private void TickGrandpaSelection()
    {
        if (!hosting) return;
        if (phase == SessionPhase.ChoosingGrandpaClasses) TickGrandpaClasses();
        else if (phase == SessionPhase.ChoosingGrandpaRoles) TickGrandpaRoles();
    }

    private void TickGrandpaRoles()
    {
        if (members.Values.Count(member => member.Connection?.IsActive == true) < 2)
        {
            ReturnToLobby();
            return;
        }

        double now = GrandpaClock;
        if (grandpaSelectionDeadline == 0)
        {
            if (now < grandpaLoadDeadline && members.Values.Any(member =>
                member.Connection?.IsActive == true && !InGrandpaHouse(member))) return;
            grandpaSelectionDeadline = now + GrandpaChoiceSeconds;
            Publish();
            return;
        }
        if (now < grandpaSelectionDeadline) return;

        var loadedPlayers = members.Values.Where(InGrandpaHouse).ToArray();
        if (loadedPlayers.Length < 2)
        {
            ReturnToLobby();
            return;
        }

        var volunteers = loadedPlayers.Where(player => player.WantsGrandpa).ToArray();
        var candidates = volunteers.Length > 0 ? volunteers : loadedPlayers;
        var hunter = candidates[Random.Range(0, candidates.Length)];
        foreach (var member in members.Values)
            member.GrandpaRole = member == hunter ? GrandpaRole.Hunter : GrandpaRole.Pig;

        phase = SessionPhase.ChoosingGrandpaClasses;
        grandpaSelectionDeadline = now + GrandpaClassSeconds;
        Publish();
    }

    private void TickGrandpaClasses()
    {
        var loadedPlayers = members.Values.Where(InGrandpaHouse).ToArray();
        if (loadedPlayers.Length == 0) return;

        if (!grandpaSoloChoice && grandpaSelectionDeadline == 0)
        {
            double now = GrandpaClock;
            if (now < grandpaLoadDeadline && members.Values.Any(member =>
                member.Connection?.IsActive == true && !InGrandpaHouse(member))) return;
            grandpaSelectionDeadline = now + GrandpaClassSeconds;
            Publish();
            return;
        }

        bool allReady = loadedPlayers.All(player => player.GrandpaClassReady);
        bool timedOut = grandpaSelectionDeadline > 0 && GrandpaClock >= grandpaSelectionDeadline;
        if (!allReady && !timedOut) return;

        foreach (var member in loadedPlayers)
        {
            if (member.GrandpaClassReady || member.GrandpaRole != GrandpaRole.Pig) continue;
            if (PigClassAvailable(member, member.ClassPreviewId)) member.PigClassId = member.ClassPreviewId;
            member.GrandpaClassReady = true;
        }

        phase = SessionPhase.Round;
        grandpaSelectionDeadline = 0;
        Publish();
        foreach (var member in loadedPlayers)
            SpawnMember(member, member.Connection);
    }

    private Vector3 GrandpaSpawnPosition(Member member)
    {
        if (member.GrandpaRole == GrandpaRole.Hunter)
        {
            var spawn = roundScene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(point => point.name == "GrandpaSpawn");
            return spawn != null ? spawn.position : new Vector3(-5.5f, .05f, 13f);
        }

        int slot = members.Values.Where(player => player.GrandpaRole == GrandpaRole.Pig)
            .OrderBy(player => player.ColorSlot).ToList().IndexOf(member);
        return HouseLayout.PigSpawn(roundScene, slot);
    }
}
