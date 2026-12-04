using System.Linq;
using UnityEngine;

[CreateAssetMenu(menuName = "Svinki/Grandpa's Fridge/Pig Class Preset")]
public sealed class PigClassPreset : ScriptableObject
{
    public const string DefaultId = "standard";

    [SerializeField] private string id = DefaultId;
    [SerializeField] private string englishName = "Standard pig";
    [SerializeField] private string russianName = "Обычная свинья";
    [SerializeField, TextArea] private string englishDescription = "";
    [SerializeField, TextArea] private string russianDescription = "";
    [Tooltip("Order from the smallest class. A hiding place fits every class up to its own rank.")]
    [SerializeField, Min(0)] private int rank = 1;
    [SerializeField, Range(.5f, 1.5f)] private float movementMultiplier = 1f;
    [Tooltip("Loudness of footsteps and landings compared with the standard pig.")]
    [SerializeField, Range(.2f, 2f)] private float footstepLoudness = 1f;
    [Tooltip("How far away Grandpa can see this pig compared with the standard pig.")]
    [SerializeField, Range(.3f, 2f)] private float visibility = 1f;
    [Tooltip("How fast this pig eats compared with the standard pig.")]
    [SerializeField, Range(.3f, 2f)] private float eatingSpeed = 1f;
    [Tooltip("Speed while carrying heavy food compared with light food. 0: too small to lift it.")]
    [SerializeField, Range(0f, 1f)] private float heavyCarrySpeed = .6f;
    [Tooltip("Pigs of this class one team may have. 0: no limit.")]
    [SerializeField, Min(0)] private int maxPerTeam;
    [Header("For the pig's own setup")]
    [Tooltip("Share of the current pig's size. The class system does not apply it: the pig setup scales the model, its clothes, the collider and the camera.")]
    [SerializeField, Range(.2f, 1.5f)] private float size = 1f;

    private static PigClassPreset[] presets;

    public string Id => id;
    public string DisplayName => GameLanguage.Code == "ru" ? russianName : englishName;
    public string Description => GameLanguage.Code == "ru" ? russianDescription : englishDescription;
    public int Rank => rank;
    public float MovementMultiplier => movementMultiplier;
    public float FootstepLoudness => footstepLoudness;
    public float Visibility => visibility;
    public float EatingSpeed => eatingSpeed;
    public float HeavyCarrySpeed => heavyCarrySpeed;
    public bool CanLiftHeavy => heavyCarrySpeed > 0f;
    public int MaxPerTeam => maxPerTeam;
    public float Size => size;

    public static PigClassPreset[] Presets => presets ??= Resources.LoadAll<PigClassPreset>("GrandpaPigClasses")
        .Where(preset => !string.IsNullOrWhiteSpace(preset.Id))
        .OrderBy(preset => preset.Rank).ThenBy(preset => preset.Id).ToArray();

    public static PigClassPreset Find(string id) => Presets.FirstOrDefault(preset => preset.Id == id);

    public static PigClassPreset Default => Find(DefaultId);

    public static PigClassPreset For(PlayerAvatar pig)
    {
        if (pig == null) return Default;
        var network = pig.GetComponent<NetworkPlayer>();
        string chosen = network != null ? network.PigClassId : NetworkLobby.Instance?.OfflinePigClassId;
        return Find(chosen) ?? Default;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => presets = null;
}
