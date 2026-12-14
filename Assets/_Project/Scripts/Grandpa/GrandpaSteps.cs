using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(GrandpaAnimator))]
public sealed class GrandpaSteps : MonoBehaviour
{
    private const float TeleportDistance = 2f;

    [SerializeField, Tooltip("Boot steps, heard from Grandpa's feet so pigs can tell where he walks.")] private SoundEffect steps;
    [SerializeField, Tooltip("Metres between two steps at patrol speed (X) and at chase speed (Y).")] private Vector2 stride = new Vector2(.8f, 1.6f);
    [SerializeField, Tooltip("Step volume at patrol speed (X) and at chase speed (Y).")] private Vector2 loudness = new Vector2(.7f, 1f);
    [SerializeField, Range(0f, 1f), Tooltip("Volume of a step while Grandpa sneaks crouched.")] private float crouchLoudness = .4f;
    [SerializeField, Min(0f), Tooltip("Steps are at full volume this close, metres.")] private float nearDistance = 2f;
    [SerializeField, Min(1f), Tooltip("Steps fade out completely this far away, metres.")] private float farDistance = 30f;

    private GrandpaAnimator body;
    private GrandpaTuning tuning;
    private AudioSource feet;
    private Vector3 last;
    private float travelled;

    private void Awake()
    {
        body = GetComponent<GrandpaAnimator>();
        tuning = GrandpaTuning.Current;
        var holder = new GameObject("Footsteps");
        holder.transform.SetParent(transform, false);
        feet = holder.AddComponent<AudioSource>();
        AudioSource voice = GetComponentInChildren<AudioSource>(true);
        if (voice != null && voice != feet) feet.outputAudioMixerGroup = voice.outputAudioMixerGroup;
        feet.playOnAwake = false;
        feet.spatialBlend = 1f;
        feet.spread = 0f;
        feet.dopplerLevel = 0f;
        feet.rolloffMode = AudioRolloffMode.Linear;
        feet.minDistance = nearDistance;
        feet.maxDistance = farDistance;
    }

    private void OnEnable()
    {
        last = transform.position;
        travelled = 0f;
    }

    private void Update()
    {
        Vector3 moved = Vector3.ProjectOnPlane(transform.position - last, Vector3.up);
        last = transform.position;
        float distance = moved.magnitude;
        if (distance > TeleportDistance)
        {
            travelled = 0f;
            return;
        }
        travelled += distance;
        float pace = Mathf.InverseLerp(tuning.patrolSpeed, tuning.chaseSpeed, body.Speed);
        if (body.Speed < .2f || travelled < Mathf.Lerp(stride.x, stride.y, pace)) return;
        travelled = 0f;
        float volume = Mathf.Lerp(loudness.x, loudness.y, pace) * (body.Gait == GrandpaGait.Crouch ? crouchLoudness : 1f);
        steps.Play(feet, volume);
    }
}
