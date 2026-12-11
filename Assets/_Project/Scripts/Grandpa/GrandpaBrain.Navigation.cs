using UnityEngine;
using UnityEngine.AI;

public sealed partial class GrandpaBrain
{
    private bool EnsureAgent()
    {
        if (!agent.enabled)
        {
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
            if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 4f, filter)) return false;
            agent.enabled = true;
            agent.Warp(hit.position);
        }
        return agent.isOnNavMesh;
    }

    private void Go(Vector3 point, float speed, bool braking)
    {
        agent.isStopped = false;
        agent.updateRotation = true;
        agent.autoBraking = braking;
        agent.speed = speed;
        destination = point;
        hasDestination = true;
        lastRequested = point;
        repathAt = Time.time + 0.15f;
        agent.SetDestination(point);
    }

    private void Follow(Vector3 point)
    {
        if (Time.time < repathAt && (point - lastRequested).sqrMagnitude < 4f) return;
        lastRequested = point;
        repathAt = Time.time + 0.15f;
        destination = ApproachPoint(point, out chaseDirect);
        agent.stoppingDistance = chaseDirect ? 1.1f : 0.1f;
        agent.SetDestination(destination);
    }

    private Vector3 ApproachPoint(Vector3 place, out bool direct)
    {
        direct = true;
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
        bool floor = NavMesh.SamplePosition(place, out NavMeshHit near, 3f, filter) && Mathf.Abs(near.position.y - place.y) <= 1.2f;
        if (Mathf.Abs(place.y - transform.position.y) > 1.6f) return floor ? near.position : place;
        if (floor)
        {
            if (FlatDistance(near.position, place) < 0.35f) return near.position;
            float straight = FlatDistance(place, transform.position);
            if (agent.CalculatePath(near.position, scratchPath) && scratchPath.status == NavMeshPathStatus.PathComplete &&
                PathLength(scratchPath) <= straight * 2.5f + 4f) return near.position;
        }
        direct = false;
        agent.Raycast(place, out NavMeshHit edge);
        return edge.position;
    }

    private void Stop()
    {
        hasDestination = false;
        if (!agent.isOnNavMesh) return;
        agent.isStopped = true;
        agent.velocity = Vector3.zero;
        agent.ResetPath();
    }

    private bool Arrived(float tolerance) =>
        !agent.pathPending && (!agent.hasPath || agent.remainingDistance <= agent.stoppingDistance + tolerance);

    private bool Unreachable => !agent.pathPending && agent.pathStatus != NavMeshPathStatus.PathComplete;

    private void Face(Vector3 point, float degreesPerSecond)
    {
        Vector3 direction = point - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0004f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), degreesPerSecond * Time.deltaTime);
    }

    private static float PathLength(NavMeshPath path)
    {
        float length = 0f;
        Vector3[] corners = path.corners;
        for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
        return length;
    }

    private bool RandomPointNear(Vector3 center, float radius, out Vector3 result)
    {
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
        for (int i = 0; i < 8; i++)
        {
            Vector2 offset = Random.insideUnitCircle * radius;
            if (NavMesh.SamplePosition(center + new Vector3(offset.x, 0f, offset.y), out NavMeshHit hit, 2f, filter))
            {
                result = hit.position;
                return true;
            }
        }
        result = center;
        return false;
    }

    private bool Facing(Vector3 point, float fullAngle)
    {
        Vector3 direction = point - transform.position;
        direction.y = 0f;
        return direction.sqrMagnitude < 0.04f || Vector3.Angle(transform.forward, direction) <= fullAngle * 0.5f;
    }

    private bool Walkable(Vector3 candidate, out Vector3 point)
    {
        point = candidate;
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
        if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 0.3f, filter) ||
            Mathf.Abs(hit.position.y - transform.position.y) > 1f || agent.Raycast(hit.position, out _)) return false;
        if (!NavMesh.CalculatePath(hit.position, destination, filter, scratchPath) ||
            scratchPath.status != NavMeshPathStatus.PathComplete) return false;
        point = hit.position;
        return true;
    }

    private Vector3 FloorPointNear(Vector3 near, Transform pig)
    {
        Transform socket = anim.PigSocket;
        Vector3[] candidates =
        {
            near, socket != null ? socket.position : transform.position,
            transform.position + transform.forward * 1.4f, transform.position - transform.forward * 1.4f
        };
        PhysicsScene physics = gameObject.scene.GetPhysicsScene();
        var capsule = pig.GetComponent<CharacterController>();
        var motor = pig.GetComponent<GrayboxPlayerController>();
        float radius = capsule != null ? capsule.radius : .38f;
        float halfHeight = motor != null ? motor.StandingCapsuleHeight * .5f : .94f;
        float halfSpan = Mathf.Max(0f, halfHeight - radius);
        foreach (Vector3 candidate in candidates)
        {
            Vector3 start = new Vector3(candidate.x, Mathf.Max(candidate.y, transform.position.y) + 0.6f, candidate.z);
            int count = physics.Raycast(start, Vector3.down, hits, 5f, sightBlockers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            Vector3 floor = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                Collider collider = hits[i].collider;
                if (Transparent(collider) || collider.transform.IsChildOf(pig) || hits[i].distance >= nearest) continue;
                nearest = hits[i].distance;
                floor = hits[i].point;
            }
            if (float.IsPositiveInfinity(nearest)) continue;
            Vector3 landing = floor + Vector3.up * .06f;
            Vector3 center = motor != null ? motor.CapsuleCenterAt(landing) : landing + Vector3.up * halfHeight;
            int blocking = physics.OverlapCapsule(center - Vector3.up * halfSpan, center + Vector3.up * halfSpan,
                radius, overlaps, sightBlockers, QueryTriggerInteraction.Ignore);
            bool free = true;
            for (int i = 0; i < blocking; i++)
                if (!Transparent(overlaps[i]) && !overlaps[i].transform.IsChildOf(pig))
                {
                    free = false;
                    break;
                }
            if (free) return landing;
        }
        return transform.position;
    }
}
