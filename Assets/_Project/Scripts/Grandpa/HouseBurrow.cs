using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class HouseBurrow : MonoBehaviour
{
    private static readonly List<HouseBurrow> burrows = new List<HouseBurrow>();

    [Tooltip("Pigs standing inside this box are at the burrow.")]
    [SerializeField] private BoxCollider zone;
    [Tooltip("Turned on only while the burrow is open: the light in the hole and the sign above it.")]
    [SerializeField] private GameObject[] shownWhenOpen = new GameObject[0];

    [Header("Hole")]
    [Tooltip("The burrow mound. Its hole glows while the burrow is open.")]
    [SerializeField] private Renderer hole;
    [SerializeField, Min(0)] private int holeSlot = 1;
    [SerializeField] private Material openHole;

    [Header("Glow")]
    [SerializeField] private Light glow;
    [Tooltip("How much the light breathes, as a share of its intensity.")]
    [SerializeField, Range(0f, 1f)] private float pulse = 0.18f;
    [SerializeField, Min(0.1f)] private float pulseSeconds = 1.6f;

    [Header("Sign")]
    [SerializeField] private Transform sign;
    [SerializeField] private TMP_Text signTitle;
    [SerializeField] private TMP_Text signHint;

    private readonly List<PlayerAvatar> pigs = new List<PlayerAvatar>();
    private HouseRound round;
    private Material closedHole;
    private float glowIntensity;
    private bool open;

    public bool Open => open;

    public static HouseBurrow ForScene(Scene scene)
    {
        foreach (HouseBurrow burrow in burrows)
            if (burrow != null && burrow.gameObject.scene == scene) return burrow;
        return null;
    }

    private void Awake()
    {
        if (hole != null && holeSlot < hole.sharedMaterials.Length) closedHole = hole.sharedMaterials[holeSlot];
        if (glow != null) glowIntensity = glow.intensity;
        Apply(false);
    }

    private void OnEnable() { if (!burrows.Contains(this)) burrows.Add(this); }
    private void OnDisable() => burrows.Remove(this);

    public int Gather(out int living)
    {
        PlayerRegistry.GetPlayers(gameObject.scene, pigs);
        living = 0;
        int inside = 0;
        foreach (PlayerAvatar pig in pigs)
        {
            if (!Counts(pig) || pig.GetComponent<PigCapture>()?.IsHeld == true) continue;
            living++;
            if (Contains(pig.Position)) inside++;
        }
        return inside;
    }

    public bool Contains(Vector3 point)
    {
        if (zone == null) return false;
        Vector3 local = zone.transform.InverseTransformPoint(point) - zone.center;
        Vector3 half = zone.size * 0.5f;
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
    }

    private static bool Counts(PlayerAvatar pig)
    {
        if (pig == null || !pig.isActiveAndEnabled || !pig.IsAlive) return false;
        var player = pig.GetComponent<NetworkPlayer>();
        return player == null || !player.IsSpawned || player.Owner.IsValid;
    }

    private void Update()
    {
        if (round == null) round = HouseRound.ForScene(gameObject.scene);
        bool wanted = round != null && round.Running && round.QuotaMet;
        if (wanted != open) Apply(wanted);
        if (open && glow != null)
            glow.intensity = glowIntensity * (1f + pulse * Mathf.Sin(Time.time * Mathf.PI * 2f / pulseSeconds));
    }

    private void LateUpdate()
    {
        if (!open || sign == null) return;
        Camera view = Camera.main;
        if (view != null)
        {
            Vector3 away = sign.position - view.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude > 0.0001f) sign.rotation = Quaternion.LookRotation(away, Vector3.up);
        }
        bool russian = GameLanguage.Code == "ru";
        Write(signTitle, russian ? "НОРА" : "BURROW");
        Write(signHint, russian ? "все сюда!" : "everyone here!");
    }

    private void Apply(bool value)
    {
        open = value;
        foreach (GameObject part in shownWhenOpen)
            if (part != null && part.activeSelf != value) part.SetActive(value);
        if (hole == null || openHole == null || closedHole == null) return;
        Material[] set = hole.sharedMaterials;
        if (holeSlot >= set.Length) return;
        set[holeSlot] = value ? openHole : closedHole;
        hole.sharedMaterials = set;
    }

    private static void Write(TMP_Text label, string text)
    {
        if (label != null && label.text != text) label.text = text;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => burrows.Clear();
}
