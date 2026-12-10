using UnityEngine;
using UnityEngine.AI;

public static class MannequinSteering
{
    public static void SnapToNavMesh(NavMeshAgent agent)
    {
        if (!agent.isOnNavMesh && NavMesh.SamplePosition(agent.transform.position, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            agent.Warp(hit.position);
    }

    public static void Stop(NavMeshAgent agent)
    {
        if (!agent.isOnNavMesh) return;
        agent.isStopped = true;
        agent.velocity = Vector3.zero;
    }

    public static void Face(Transform body, Vector3 point, float degreesPerSecond)
    {
        Vector3 direction = point - body.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;
        body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(direction), degreesPerSecond * Time.deltaTime);
    }
}
