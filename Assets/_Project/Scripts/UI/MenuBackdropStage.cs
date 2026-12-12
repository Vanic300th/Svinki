using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class MenuBackdropStage : MonoBehaviour
{
    private const int StageLayer = 30;
    private const float FarPicture = 150f;
    private const float NearPicture = 0.5f;
    private const float WalkClipSpeed = 1.22f;
    private static readonly Vector3 StageOrigin = new Vector3(0f, -4000f, 0f);
    private static readonly int SpeedParameter = Animator.StringToHash("Speed");
    private static readonly int RateParameter = Animator.StringToHash("LocomotionRate");

    private MenuBackdrop backdrop;
    private GameObject stage;
    private Transform eye;
    private RenderTexture texture;
    private RawImage screen;
    private Graphic background;
    private Vector2 fitted;
    private Transform grandpa;
    private Animator grandpaAnimator;
    private float at, target, pace;
    private bool lookingOut;
    private Coroutine wander;
    private float swayClock;
    private float swayScale;

    private void Start()
    {
        backdrop = MenuBackdrop.Current;
        if (backdrop == null) { Destroy(this); return; }
        Build();
        Begin();
    }

    private void OnEnable()
    {
        if (stage == null) return;
        stage.SetActive(true);
        if (background != null) background.enabled = false;
        Begin();
    }

    private void OnDisable()
    {
        if (wander != null) StopCoroutine(wander);
        wander = null;
        if (stage != null) stage.SetActive(false);
        if (background != null && screen != null) background.enabled = true;
    }

    private void OnDestroy()
    {
        if (stage != null) Destroy(stage);
        if (screen != null) Destroy(screen.gameObject);
        if (texture != null) { texture.Release(); Destroy(texture); }
    }

    private void Begin()
    {
        if (wander != null) StopCoroutine(wander);
        wander = grandpa != null ? StartCoroutine(Wander()) : null;
    }

    private void Build()
    {
        stage = new GameObject("Menu backdrop stage");
        stage.transform.position = StageOrigin;

        eye = new GameObject("Camera").transform;
        eye.SetParent(stage.transform, false);
        eye.SetPositionAndRotation(StageOrigin + backdrop.cameraPosition, backdrop.cameraRotation);
        var view = eye.gameObject.AddComponent<Camera>();
        view.fieldOfView = backdrop.fieldOfView;
        view.aspect = backdrop.aspect;
        view.nearClipPlane = 0.05f;
        view.farClipPlane = FarPicture * 1.5f;
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = Color.black;
        view.cullingMask = 1 << StageLayer;
        view.allowHDR = false;
        int height = Mathf.Clamp(Screen.height, 720, 1440);
        texture = new RenderTexture(Mathf.RoundToInt(height * backdrop.aspect), height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Menu backdrop" };
        view.targetTexture = texture;

        Picture("Picture", backdrop.picture, FarPicture);
        Picture("Picture front", backdrop.front, NearPicture);
        float spare = (backdrop.pictureFieldOfView - backdrop.fieldOfView) * 0.5f - 0.3f;
        float need = Mathf.Max(backdrop.swayDegrees.x, backdrop.swayDegrees.y) + backdrop.swayDegrees.z;
        swayScale = need > 0.001f ? Mathf.Clamp01(spare / need) : 0f;
        swayClock = Random.Range(0f, 30f);

        var lamp = new GameObject("Light").AddComponent<Light>();
        lamp.transform.SetParent(stage.transform, false);
        lamp.transform.rotation = Quaternion.Euler(35f, backdrop.cameraRotation.eulerAngles.y + 25f, 0f);
        lamp.type = LightType.Directional;
        lamp.color = backdrop.lightColor;
        lamp.intensity = backdrop.lightIntensity;
        lamp.cullingMask = 1 << StageLayer;
        lamp.shadows = LightShadows.None;

        if (backdrop.Walks)
        {
            var model = Instantiate(backdrop.grandpaModel, stage.transform);
            model.name = "Grandpa";
            foreach (Transform part in model.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = StageLayer;
            foreach (Collider part in model.GetComponentsInChildren<Collider>(true)) part.enabled = false;
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>(true))
            {
                part.shadowCastingMode = ShadowCastingMode.Off;
                part.receiveShadows = false;
            }
            grandpaAnimator = model.GetComponentInChildren<Animator>();
            if (grandpaAnimator != null)
            {
                if (backdrop.grandpaAnimator != null) grandpaAnimator.runtimeAnimatorController = backdrop.grandpaAnimator;
                grandpaAnimator.applyRootMotion = false;
                grandpaAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            grandpa = model.transform;
            at = target = backdrop.walkStops[Random.Range(0, backdrop.walkStops.Length)];
            grandpa.position = Spot(at);
            grandpa.rotation = TowardsCamera();
            lookingOut = true;
        }

        screen = new GameObject("Live backdrop", typeof(RectTransform)).AddComponent<RawImage>();
        var frame = (RectTransform)screen.transform;
        frame.SetParent(transform, false);
        frame.SetAsFirstSibling();
        frame.anchorMin = Vector2.zero;
        frame.anchorMax = Vector2.one;
        frame.offsetMin = Vector2.zero;
        frame.offsetMax = Vector2.zero;
        screen.texture = texture;
        screen.raycastTarget = false;
        background = GetComponent<Graphic>();
        screen.color = new Color(1f, 1f, 1f, background != null ? background.color.a : 1f);
        if (background != null) background.enabled = false;
        Fit();
    }

    private void Picture(string label, Material material, float distance)
    {
        if (material == null) return;
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = label;
        quad.layer = StageLayer;
        Destroy(quad.GetComponent<Collider>());
        quad.transform.SetParent(stage.transform, false);
        quad.transform.SetPositionAndRotation(StageOrigin + backdrop.cameraPosition + backdrop.cameraRotation * Vector3.forward * distance, backdrop.cameraRotation);
        float tall = 2f * distance * Mathf.Tan(backdrop.pictureFieldOfView * 0.5f * Mathf.Deg2Rad);
        quad.transform.localScale = new Vector3(tall * backdrop.aspect, tall, 1f);
        var surface = quad.GetComponent<Renderer>();
        surface.sharedMaterial = material;
        surface.shadowCastingMode = ShadowCastingMode.Off;
        surface.receiveShadows = false;
    }

    private IEnumerator Wander()
    {
        var choices = new List<float>();
        while (true)
        {
            choices.Clear();
            foreach (float stop in backdrop.walkStops)
                if (Mathf.Abs(stop - at) > 0.3f) choices.Add(stop);
            bool away = choices.Count == 0 || Random.value < 0.3f;
            float next = away ? (Random.value < 0.5f ? backdrop.walkFrom : backdrop.walkTo) : choices[Random.Range(0, choices.Count)];
            lookingOut = false;
            target = next;
            yield return new WaitUntil(() => Mathf.Approximately(at, target));
            lookingOut = !away;
            Vector2 wait = away ? backdrop.awaySeconds : backdrop.lookSeconds;
            yield return new WaitForSeconds(Random.Range(wait.x, Mathf.Max(wait.x, wait.y)));
        }
    }

    private Vector3 Spot(float along) => StageOrigin + backdrop.walkOrigin + backdrop.walkAlong.normalized * along;

    private Quaternion Facing(float direction)
    {
        Vector3 along = backdrop.walkAlong * direction;
        along.y = 0f;
        return along.sqrMagnitude > 0.001f ? Quaternion.LookRotation(along.normalized, Vector3.up) : grandpa.rotation;
    }

    private Quaternion TowardsCamera()
    {
        Vector3 look = StageOrigin + backdrop.cameraPosition - grandpa.position;
        look.y = 0f;
        return look.sqrMagnitude > 0.001f ? Quaternion.LookRotation(look.normalized, Vector3.up) : grandpa.rotation;
    }

    private void Update()
    {
        if (stage == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        swayClock += dt;
        Vector3 swing = backdrop.swayDegrees * swayScale;
        Vector3 period = Vector3.Max(backdrop.swaySeconds, Vector3.one);
        eye.rotation = backdrop.cameraRotation * Quaternion.Euler(
            swing.x * Mathf.Sin(swayClock * Mathf.PI * 2f / period.x),
            swing.y * Mathf.Sin(swayClock * Mathf.PI * 2f / period.y + 1.3f),
            swing.z * Mathf.Sin(swayClock * Mathf.PI * 2f / period.z + 2.1f));

        if (grandpa == null) return;
        float before = at;
        at = Mathf.MoveTowards(at, target, backdrop.walkSpeed * dt);
        bool walking = !Mathf.Approximately(at, target);
        pace = Mathf.Lerp(pace, Mathf.Abs(at - before) / dt, 1f - Mathf.Exp(-dt * 12f));
        grandpa.position = Spot(at);
        Quaternion goal = walking ? Facing(Mathf.Sign(target - at)) : lookingOut ? TowardsCamera() : grandpa.rotation;
        grandpa.rotation = Quaternion.Slerp(grandpa.rotation, goal, 1f - Mathf.Exp(-dt * (walking ? 8f : 4f)));
        if (grandpaAnimator != null)
        {
            grandpaAnimator.SetFloat(SpeedParameter, Mathf.Clamp01(pace / 0.6f));
            grandpaAnimator.SetFloat(RateParameter, pace > 0.3f ? Mathf.Clamp(pace / WalkClipSpeed, 0.7f, 3f) : 1f);
        }
    }

    private void LateUpdate()
    {
        if (screen != null && ((RectTransform)transform).rect.size != fitted) Fit();
    }

    private void Fit()
    {
        Vector2 size = ((RectTransform)transform).rect.size;
        fitted = size;
        if (size.x <= 0f || size.y <= 0f) return;
        float view = size.x / size.y;
        float shot = backdrop.aspect;
        if (view > shot)
        {
            float tall = shot / view;
            screen.uvRect = new Rect(0f, (1f - tall) * 0.5f, 1f, tall);
        }
        else
        {
            float wide = view / shot;
            screen.uvRect = new Rect((1f - wide) * 0.5f, 0f, wide, 1f);
        }
    }
}
