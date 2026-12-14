using UnityEngine;

public static class ThrowAim
{
    private const float Reach = 40f;
    private static readonly RaycastHit[] hits = new RaycastHit[16];

    public static Vector3 Centre(PhysicsScene physics, PlayerView view, float ahead)
    {
        Vector3 forward = view.Rotation * Vector3.forward;
        if (physics.Raycast(view.Eye, forward, out RaycastHit hit, ahead + .2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            ahead = Mathf.Max(.2f, hit.distance - .2f);
        return view.Eye + forward * ahead;
    }

    public static Vector3 Velocity(PhysicsScene physics, PlayerView view, Vector3 from, float speed, Vector3 lift, Transform thrown, Transform thrower)
    {
        Vector3 forward = view.Rotation * Vector3.forward;
        Vector3 target = view.Eye + forward * Reach;
        int count = physics.Raycast(view.Eye, forward, hits, Reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = Reach;
        for (int i = 0; i < count; i++)
        {
            Transform part = hits[i].collider.transform;
            if (hits[i].distance >= nearest || part.IsChildOf(thrown) || thrower != null && part.IsChildOf(thrower)) continue;
            nearest = hits[i].distance;
            target = hits[i].point;
        }
        Vector3 gap = target - from;
        Vector3 flat = new Vector3(gap.x, 0f, gap.z);
        float across = flat.magnitude, gravity = -Physics.gravity.y, squared = speed * speed;
        float root = squared * squared - gravity * (gravity * across * across + 2f * gap.y * squared);
        if (across < .01f || gravity <= 0f || root < 0f) return forward * speed + lift;
        float angle = Mathf.Atan((squared - Mathf.Sqrt(root)) / (gravity * across));
        return flat / across * (Mathf.Cos(angle) * speed) + Vector3.up * (Mathf.Sin(angle) * speed);
    }
}
