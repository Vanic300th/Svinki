using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A local stage driven by the shared server result snapshot; inventories stay untouched.</summary>
public sealed class FinalRunwayView : MonoBehaviour
{
    public const float SecondsPerPlayer = 10;
    public static FinalRunwayView Active { get; private set; }
    public bool OwnControl => Showing && results != null && index >= 0 && index < results.entries.Length && (lobby.Offline || results.entries[index].id == lobby.Identity);
    private RunwayMovement localMovement;
    private float jumpVelocity, nextMovementSend;
    public void Emote(PigEmote kind)
    {
        if (!OwnControl) return;
        localMovement.emote = (int)kind; localMovement.emoteAt = lobby.RunwayElapsed;
        lobby.SubmitRunwayMovement(localMovement);
    }

    [SerializeField, Tooltip("Shown while the pigs walk the runway.")] private GameObject panel;
    [SerializeField] private TMP_Text nameLabel, progress, reaction, poseLabel, controlHint;
    [SerializeField] private Button poseButton, applaud, heart, oink, viewScores;
    [SerializeField, Tooltip("Catwalk, backdrop, lights and camera, far away from the game world.")] private GameObject stagePrefab;
    [SerializeField, Tooltip("Layer only the runway camera and lights see.")] private int stageLayer = 30;
    [SerializeField, Tooltip("Pictures per second while the runway is on screen.")] private float renderRate = 25;

    private NetworkLobby lobby;
    private GameObject stage, pig;
    private PigMotion motion;
    private Camera cameraStage;
    private OutfitRoundResults results;
    private int index = -1, seenReaction;
    private float nextRender, reactionUntil;
    private Vector3 previousPresentedPosition, presentedVelocity;
    public bool Showing => panel != null && panel.activeSelf;
    public int PresentedIndex => index;

    public void Bind(NetworkLobby session)
    {
        lobby = session; Active = this;
        poseButton.onClick.AddListener(SaveOutfit);
        applaud.onClick.AddListener(() => React("clap"));
        heart.onClick.AddListener(() => React("heart"));
        oink.onClick.AddListener(() => React("oink"));
        viewScores.onClick.AddListener(Skip);
        stage = Instantiate(stagePrefab);
        stage.name = stagePrefab.name;
        DontDestroyOnLoad(stage);
        cameraStage = stage.GetComponentInChildren<Camera>(true);
        panel.SetActive(false);
    }
    public void Begin(OutfitRoundResults snapshot)
    {
        results = snapshot; index = -1;
        seenReaction = lobby.Snapshot.runwayReactionSequence; reactionUntil = 0; GameLanguage.Set(reaction, "");
        panel.SetActive(snapshot != null && snapshot.entries.Length > 0);
        if (Showing) Tick(snapshot);
    }
    public void Hide() { if (panel != null) panel.SetActive(false); ClearPig(); results = null; }
    public void Skip() { if (panel != null) panel.SetActive(false); ClearPig(); }
    public void Tick(OutfitRoundResults snapshot)
    {
        if (!Showing || snapshot == null) return;
        results = snapshot;
        float elapsed = lobby.RunwayElapsed;
        int next = Mathf.FloorToInt(elapsed / SecondsPerPlayer);
        if (next >= results.entries.Length) { Skip(); return; }
        if (next != index) { index = next; Present(results.entries[index]); }
        var entry = results.entries[index];
        bool own = lobby.Offline || entry.id == lobby.Identity;
        poseButton.interactable = own && !entry.eliminated;
        controlHint.gameObject.SetActive(own);
        if (own) ReadMovement();
        GameLanguage.Set(poseLabel, own ? "SAVE OUTFIT" : "Player's turn");
        GameLanguage.Set(progress, "Walk " + (index + 1) + " of " + results.entries.Length + " · " + Mathf.CeilToInt(SecondsPerPlayer - elapsed % SecondsPerPlayer) + (index + 1 == results.entries.Length ? "s until scores" : "s until next"));
        if (lobby.Snapshot.runwayReactionSequence != seenReaction)
        {
            seenReaction = lobby.Snapshot.runwayReactionSequence;
            GameLanguage.Set(reaction, lobby.Snapshot.runwayReaction); reactionUntil = Time.unscaledTime + 3;
        }
        if (Time.unscaledTime > reactionUntil) GameLanguage.Set(reaction, "");
        Animate(own ? localMovement : entry.movement, entry.eliminated);
        if (Time.unscaledTime >= nextRender && cameraStage != null)
        { nextRender = Time.unscaledTime + 1f / renderRate; cameraStage.Render(); }
    }
    private void SaveOutfit()
    {
        if (!OwnControl || results.entries[index].eliminated) return;
        bool saved = OutfitMemoryStore.Save(results.entries[index], results.round);
        GameLanguage.Set(reaction, saved ? "Outfit saved to your locker" : OutfitMemoryStore.Error ?? "Could not save outfit");
        reactionUntil = Time.unscaledTime + 3;
    }
    private void React(string kind)
    {
        lobby.RunwayReact(kind);
        if (lobby.Offline) { GameLanguage.Set(reaction, lobby.Nickname + ": " + NetworkLobby.ReactionText(kind)); reactionUntil = Time.unscaledTime + 3; }
    }
    private void Present(OutfitResultEntry entry)
    {
        ClearPig(); localMovement = entry.movement; jumpVelocity = 0; nextMovementSend = 0;
        previousPresentedPosition = entry.movement.position; presentedVelocity = Vector3.zero;
        GameLanguage.Set(nameLabel, entry.nickname + (entry.eliminated ? " · ghost — eliminated" : " · outfit on show"));
        var prefab = Resources.Load<GameObject>("Pigs/PigAvatar"); if (prefab == null) return;
        pig = Instantiate(prefab, stage.transform); pig.name = "Runway Pig";
        motion = pig.GetComponent<PigMotion>(); if (motion != null) motion.enabled = false;
        var appearance = pig.GetComponent<PigAppearance>(); appearance.Apply(entry.appearance);
        var rules = OutfitRatingCatalog.Load();
        foreach (string id in entry.clothing)
        {
            var definition = rules?.FindClothing(id); if (definition == null) continue;
            var holder = new GameObject(definition.DisplayName);
            if (!PigClothingBinding.TryAttach(definition, appearance.ModelRoot, holder.transform)) Destroy(holder);
        }
        foreach (Transform part in pig.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = stageLayer;
        if (entry.eliminated) { pig.name = "Runway Ghost Pig"; pig.AddComponent<RunwayGhost>().Apply(); }
    }
    private void ReadMovement()
    {
        var keys = UnityEngine.InputSystem.Keyboard.current;
        float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
        bool allowed = !EmoteWheel.BlocksInput && !HowToPlay.BlocksInput && !PhotoAlbum.BlocksInput && !PlayerChat.BlocksInput;
        var input = allowed ? GrayboxPlayerController.ReadMoveInput() : Vector2.zero;
        localMovement.crouch = allowed && (keys?.leftCtrlKey.isPressed == true || keys?.rightCtrlKey.isPressed == true) ? 1 : 0;
        localMovement.position += new Vector3(input.x, 0, input.y) * dt * (localMovement.crouch > 0 ? 1 : 2.2f);
        if (input.sqrMagnitude > .01f)
        {
            localMovement.yaw = Mathf.Atan2(input.x, input.y) * Mathf.Rad2Deg;
            if (localMovement.emote != (int)PigEmote.Ball) localMovement.emote = 0;
        }
        if (allowed && keys?.spaceKey.wasPressedThisFrame == true && localMovement.position.y <= .001f) jumpVelocity = 5;
        jumpVelocity -= dt * 12; localMovement.position.y = Mathf.Max(0, localMovement.position.y + jumpVelocity * dt);
        if (localMovement.position.y <= 0) jumpVelocity = 0;
        localMovement.position.x = Mathf.Clamp(localMovement.position.x, -.85f, .85f); localMovement.position.z = Mathf.Clamp(localMovement.position.z, -3.5f, 1.1f);
        if (Time.unscaledTime >= nextMovementSend) { nextMovementSend = Time.unscaledTime + .05f; lobby.SubmitRunwayMovement(localMovement); }
    }
    private void Animate(RunwayMovement movement, bool eliminated)
    {
        if (pig == null) return;
        float dt = Mathf.Clamp(Time.unscaledDeltaTime, .001f, .1f);
        Vector3 velocity = (movement.position - previousPresentedPosition) / dt;
        presentedVelocity = Vector3.Lerp(presentedVelocity, Vector3.ClampMagnitude(velocity, 5f), 1f - Mathf.Exp(-dt * 13f));
        previousPresentedPosition = movement.position;
        pig.transform.localPosition = movement.position + Vector3.up * (eliminated ? .18f : 0f);
        pig.transform.localRotation = Quaternion.Euler(0, movement.yaw, 0);
        float age = lobby.RunwayElapsed - movement.emoteAt;
        bool ball = movement.emote == (int)PigEmote.Ball && age < PigMotion.EmoteDuration;
        pig.transform.localScale = ball ? new Vector3(1.15f, .55f, 1.15f) : Vector3.one;
        Vector3 horizontal = new Vector3(presentedVelocity.x, 0, presentedVelocity.z);
        motion?.ApplyRunwayPose(horizontal.magnitude, horizontal, movement.crouch, movement.position.y <= .05f,
            presentedVelocity.y, (PigEmote)movement.emote, age, dt, Time.unscaledTime);
    }

    private void ClearPig()
    {
        motion = null;
        if (pig != null) { pig.SetActive(false); Destroy(pig); pig = null; }
    }
    private void OnDestroy()
    {
        if (Active == this) Active = null;
        if (stage != null) Destroy(stage);
    }
}
