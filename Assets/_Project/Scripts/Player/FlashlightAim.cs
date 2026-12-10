using UnityEngine;

public sealed class FlashlightAim
{
    private readonly int mask = Flashlight.ProbeMask;
    private float distance = 4f;

    public Quaternion Toward(Vector3 eye, Quaternion look, Vector3 from, PhysicsScene physics)
    {
        FlashlightTuning tuning = FlashlightTuning.Current;
        Vector3 forward = look * Vector3.forward;
        float wanted = tuning.range;
        if (physics.Raycast(eye, forward, out RaycastHit hit, tuning.range, mask, QueryTriggerInteraction.Ignore))
            wanted = hit.distance;
        wanted = Mathf.Max(wanted, tuning.aimMinimumDistance);
        distance = Mathf.Lerp(distance, wanted, 1f - Mathf.Exp(-tuning.aimSmoothing * Time.deltaTime));
        Vector3 direction = eye + forward * distance - from;
        return direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction, look * Vector3.up) : look;
    }
}
