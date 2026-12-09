using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PigPortraits : MonoBehaviour
{
    [SerializeField, Tooltip("Pig, camera and lights that draw the heads, far away from the game world.")] private GameObject studioPrefab;
    [SerializeField, Tooltip("Where the studio stands. Keep it far from the game world and from the studio of the pig editor.")] private Vector3 studioPosition = new Vector3(10000, 10000, 10200);
    [SerializeField, Tooltip("Layer only the studio camera and lights see.")] private int studioLayer = 31;
    [SerializeField, Min(32), Tooltip("Side of a head picture in pixels.")] private int pixels = 256;
    [SerializeField, Min(1), Tooltip("How many head pictures are kept. The ones nobody looked at longest are dropped first.")] private int kept = 18;

    [Header("Framing")]
    [SerializeField, Tooltip("Height the camera looks at, in metres above the feet of the pig.")] private float focus = 1.56f;
    [SerializeField, Min(.5f), Tooltip("Distance from the camera to the pig, in metres.")] private float distance = 2.4f;
    [SerializeField, Tooltip("Camera shift to the side and up, for a slight three-quarter view.")] private Vector2 shift = new Vector2(.12f, .04f);
    [SerializeField, Range(0, 1), Tooltip("How much white is mixed into the skin colour behind the head.")] private float backdropWhite = .5f;

    private static PigPortraits current;

    private readonly Dictionary<(long face, bool cut), RenderTexture> heads = new Dictionary<(long face, bool cut), RenderTexture>();
    private readonly Dictionary<(long face, bool cut), int> seen = new Dictionary<(long face, bool cut), int>();
    private readonly Queue<(long face, bool cut)> waiting = new Queue<(long face, bool cut)>();
    private readonly HashSet<(long face, bool cut)> asked = new HashSet<(long face, bool cut)>();
    private GameObject studio;
    private PigAppearance pig;
    private Camera lens;
    private (long face, bool cut) posed;
    private bool posing, broken;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        current = null;
    }

    public static Texture Head(long appearance) => current != null ? current.Find((PigFace.Sanitize(appearance), false)) : null;

    public static Texture Cutout(long appearance) => current != null ? current.Find((PigFace.Sanitize(appearance), true)) : null;

    private void Awake()
    {
        current = this;
    }

    private void OnDestroy()
    {
        if (current == this) current = null;
        foreach (RenderTexture head in heads.Values) Drop(head);
        heads.Clear();
        if (studio != null) Destroy(studio);
    }

    private Texture Find((long face, bool cut) key)
    {
        seen[key] = Time.frameCount;
        if (heads.TryGetValue(key, out RenderTexture head) && head.IsCreated()) return head;
        if (!broken && asked.Add(key)) waiting.Enqueue(key);
        return head;
    }

    private void LateUpdate()
    {
        if (posing)
        {
            posing = false;
            Draw(posed);
            return;
        }
        if (waiting.Count == 0)
        {
            if (studio != null && studio.activeSelf) studio.SetActive(false);
            return;
        }
        if (!Build())
        {
            waiting.Clear();
            return;
        }
        posed = waiting.Dequeue();
        studio.SetActive(true);
        pig.Apply(posed.face);
        posing = true;
    }

    private bool Build()
    {
        if (studio != null) return true;
        if (broken || studioPrefab == null) return false;
        studio = Instantiate(studioPrefab, studioPosition, Quaternion.identity);
        studio.transform.SetParent(transform, true);
        pig = studio.GetComponentInChildren<PigAppearance>(true);
        lens = studio.GetComponentInChildren<Camera>(true);
        if (pig == null || lens == null)
        {
            broken = true;
            Destroy(studio);
            studio = null;
            return false;
        }
        foreach (Transform part in studio.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = studioLayer;
        lens.enabled = false;
        lens.clearFlags = CameraClearFlags.SolidColor;
        return true;
    }

    private void Draw((long face, bool cut) key)
    {
        asked.Remove(key);
        if (!heads.TryGetValue(key, out RenderTexture head))
        {
            head = new RenderTexture(pixels, pixels, 24, RenderTextureFormat.ARGB32)
            {
                name = key.cut ? "Pig head cutout" : "Pig head", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp
            };
            heads.Add(key, head);
        }
        Vector3 target = new Vector3(0, focus, 0);
        lens.transform.localPosition = target + new Vector3(shift.x, shift.y, distance);
        lens.transform.LookAt(studio.transform.TransformPoint(target));
        Color backdrop = Color.Lerp(PigAppearance.SkinColors[PigFace.Decode(key.face).skinColor], Color.white, backdropWhite);
        backdrop.a = 1;
        lens.backgroundColor = key.cut ? Color.clear : backdrop;
        lens.targetTexture = head;
        lens.ResetAspect();
        lens.Render();
        lens.targetTexture = null;
        Trim();
    }

    private void Trim()
    {
        while (heads.Count > kept)
        {
            (long face, bool cut) oldest = default;
            int frame = int.MaxValue;
            foreach ((long face, bool cut) key in heads.Keys)
            {
                int last = seen.TryGetValue(key, out int value) ? value : 0;
                if (last < frame) { frame = last; oldest = key; }
            }
            if (frame >= Time.frameCount - 1) return;
            Drop(heads[oldest]);
            heads.Remove(oldest);
            seen.Remove(oldest);
        }
    }

    private static void Drop(RenderTexture head)
    {
        if (head == null) return;
        head.Release();
        Destroy(head);
    }
}
