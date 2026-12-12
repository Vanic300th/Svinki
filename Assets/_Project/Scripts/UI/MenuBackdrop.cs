using UnityEngine;

[CreateAssetMenu(menuName = "Svinki/Menu Backdrop", fileName = "MenuBackdrop")]
public sealed class MenuBackdrop : ScriptableObject
{
    public bool live = true;
    public Texture2D image;
    public Material picture;
    public Material front;
    [Min(0.1f)] public float aspect = 16f / 9f;
    public Vector3 cameraPosition;
    public Quaternion cameraRotation = Quaternion.identity;
    [Range(10f, 100f)] public float fieldOfView = 55f;
    [Range(10f, 120f)] public float pictureFieldOfView = 55f;
    public Vector3 swayDegrees = new Vector3(0.8f, 2.5f, 0.6f);
    public Vector3 swaySeconds = new Vector3(11f, 16f, 21f);
    public GameObject grandpaModel;
    public RuntimeAnimatorController grandpaAnimator;
    public Vector3 walkOrigin;
    public Vector3 walkAlong = Vector3.right;
    public float walkFrom;
    public float walkTo;
    public float[] walkStops = new float[0];
    [Min(0.1f)] public float walkSpeed = 1.1f;
    public Vector2 lookSeconds = new Vector2(2.5f, 5f);
    public Vector2 awaySeconds = new Vector2(2f, 6f);
    public Color lightColor = new Color(1f, 0.86f, 0.68f);
    [Min(0f)] public float lightIntensity = 0.9f;

    private static MenuBackdrop loaded;
    private static bool searched;

    public static MenuBackdrop Current
    {
        get
        {
            if (!searched) { searched = true; loaded = Resources.Load<MenuBackdrop>("UI/MenuBackdrop"); }
            return loaded != null && loaded.live && loaded.picture != null ? loaded : null;
        }
    }

    public bool Walks => grandpaModel != null && walkStops != null && walkStops.Length > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { loaded = null; searched = false; }
}
