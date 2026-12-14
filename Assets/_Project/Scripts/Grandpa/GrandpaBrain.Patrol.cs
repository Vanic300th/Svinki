using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public sealed partial class GrandpaBrain
{
    private void EnterWaiting()
    {
        DropCarried(0f);
        attack = AttackKind.None; target = null; pullTarget = null;
        dozePoint = null; inspecting = null; checking = null; placeTarget = null;
        hideQueue.Clear(); exposed.Clear(); seenAt.Clear(); checkedAt.Clear();
        sidestepping = false; sidestepped.Clear();
        anger = 0f; attention = 0f;
        CancelAction();
        anim.SetGait(GrandpaGait.Normal);
        Stop();
        Enter(GrandpaState.Waiting);
    }

    private void BeginLevel()
    {
        ApplyDay();
        patrolsUntilDoze = NextDozeGap();
        EnterPatrol();
        HeadToDoze(Random.Range(tuning.dozeAtStartSeconds.x, tuning.dozeAtStartSeconds.y));
    }

    private void EnterPatrol()
    {
        target = null; chaseTime = 0f; stuckTime = 0f;
        dozePoint = null;
        sidestepping = false;
        agent.updateRotation = true;
        agent.stoppingDistance = 0.3f;
        hasDestination = false;
        pauseUntil = Time.time + Random.Range(0.3f, 1f);
        Enter(GrandpaState.Patrol);
    }

    private void TickPatrol()
    {
        if (TrySpot(out PlayerAvatar seen)) { EnterNotice(seen); return; }
        if (TrySpotTrace(out HouseTrace trace)) { EnterInspect(trace); return; }
        if (TrySpotTrap(out int trap)) { EnterScold(trap); return; }
        if (!hasDestination)
        {
            if (Time.time < pauseUntil) return;
            sidestepped.Clear();
            if (patrolsUntilDoze <= 0 && HeadToDoze(Random.Range(tuning.dozeSeconds.x, tuning.dozeSeconds.y))) return;
            PickPatrolPoint();
            return;
        }
        if (sidestepping)
        {
            if (!Arrived(0.3f) && !Unreachable && Time.time - sidestepSince <= SidestepTimeout) return;
            sidestepping = false;
            Go(sidestepResume, tuning.patrolSpeed, true);
            return;
        }
        if (Sidestep()) return;
        if (!Arrived(0.5f) && !Unreachable && Time.time - stateSince <= 60f) return;
        if (dozePoint != null) { EnterDoze(); return; }
        Stop();
        stateSince = Time.time;
        patrolsUntilDoze--;
        pauseUntil = Time.time + Random.Range(tuning.patrolPause.x, tuning.patrolPause.y);
    }

    private void PickPatrolPoint()
    {
        IReadOnlyList<Transform> points = layout != null ? layout.PatrolPoints : null;
        if (points == null || points.Count == 0)
        {
            if (RandomPointNear(transform.position, 10f, out Vector3 anywhere)) Go(anywhere, tuning.patrolSpeed, true);
            else pauseUntil = Time.time + 1f;
            return;
        }
        int chosen = -1;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            int index = Random.Range(0, points.Count);
            if (index == lastPatrolIndex || points[index] == null) continue;
            if (!agent.CalculatePath(points[index].position, scratchPath) || scratchPath.status != NavMeshPathStatus.PathComplete) continue;
            chosen = index;
            float length = PathLength(scratchPath);
            if (length >= 4f && length <= 35f) break;
        }
        if (chosen < 0) { pauseUntil = Time.time + 1f; return; }
        lastPatrolIndex = chosen;
        stateSince = Time.time;
        Go(points[chosen].position, tuning.patrolSpeed, true);
    }

    private int NextDozeGap() =>
        Random.Range(tuning.patrolPointsBetweenDozes.x, Mathf.Max(tuning.patrolPointsBetweenDozes.x, tuning.patrolPointsBetweenDozes.y) + 1);

    private bool HeadToDoze(float seconds)
    {
        IReadOnlyList<Transform> points = layout != null ? layout.DozePoints : null;
        Transform nearest = null;
        float nearestLength = float.PositiveInfinity;
        if (points != null)
            foreach (Transform point in points)
            {
                if (point == null) continue;
                if (!agent.CalculatePath(point.position, scratchPath) || scratchPath.status != NavMeshPathStatus.PathComplete) continue;
                float length = PathLength(scratchPath);
                if (length < nearestLength) { nearestLength = length; nearest = point; }
            }
        if (nearest == null)
        {
            patrolsUntilDoze = NextDozeGap();
            return false;
        }
        dozePoint = nearest;
        dozeDuration = seconds;
        stateSince = Time.time;
        Go(nearest.position, tuning.patrolSpeed, true);
        return true;
    }

    private void EnterDoze()
    {
        Vector3 forward = dozePoint != null ? dozePoint.forward : transform.forward;
        forward.y = 0f;
        dozeFacing = forward.sqrMagnitude > 0.001f ? Quaternion.LookRotation(forward) : transform.rotation;
        dozePoint = null;
        Stop();
        agent.updateRotation = false;
        anim.SetGait(GrandpaGait.Crouch);
        dozeUntil = Time.time + dozeDuration;
        Enter(GrandpaState.Doze);
    }

    private void TickDoze()
    {
        transform.rotation = Quaternion.RotateTowards(transform.rotation, dozeFacing, 180f * Time.deltaTime);
        foreach (PlayerAvatar pig in pigs)
        {
            if (!Eligible(pig) || Mathf.Abs(pig.Position.y - transform.position.y) > 1.6f) continue;
            if (FlatDistance(pig.Position, transform.position) > tuning.dozeTouchDistance) continue;
            if (!ClearLine(transform.position + Vector3.up, pig.Position + Vector3.up * 0.5f)) continue;
            EnterNotice(pig);
            return;
        }
        if (Time.time >= dozeUntil) EnterPatrol();
    }

    private void EnterListen(Vector3 point, bool thenCheck, bool loud)
    {
        CancelAction();
        Stop();
        agent.updateRotation = false;
        listenPoint = point; listenThenCheck = thenCheck; listenLoud = loud;
        listenUntil = Time.time + (thenCheck ? tuning.listenSeconds * 0.5f : tuning.listenSeconds);
        Enter(GrandpaState.Listen);
    }

    private void TickListen()
    {
        if (TrySpot(out PlayerAvatar seen)) { EnterNotice(seen); return; }
        Face(listenPoint, 240f);
        if (Time.time < listenUntil) return;
        if (listenThenCheck) EnterCheckNoise(listenPoint, listenLoud);
        else EnterPatrol();
    }

    private void EnterCheckNoise(Vector3 point, bool loud)
    {
        CancelAction();
        target = null;
        noiseLoud = loud;
        lastKnown = point;
        agent.stoppingDistance = 0.3f;
        Enter(GrandpaState.CheckNoise);
        Go(ApproachPoint(point, out _), loud ? ChaseSpeed : tuning.investigateSpeed, true);
    }

    private void TickCheckNoise()
    {
        if (TrySpot(out PlayerAvatar seen)) { EnterNotice(seen); return; }
        if (Arrived(1f) || Unreachable || Time.time - stateSince > tuning.checkNoiseTimeout) EnterSearch();
    }

    private void EnterInspect(HouseTrace trace)
    {
        trace.Noticed = true;
        inspecting = trace;
        inspectStanding = false;
        agent.stoppingDistance = 0.3f;
        Enter(GrandpaState.Inspect);
        Go(ApproachPoint(trace.Position, out _), tuning.investigateSpeed, true);
    }

    private void TickInspect()
    {
        if (TrySpot(out PlayerAvatar seen)) { EnterNotice(seen); return; }
        if (!inspectStanding)
        {
            if (!Arrived(1.2f) && !Unreachable && Time.time - stateSince <= 10f) return;
            Stop();
            agent.updateRotation = false;
            inspectStanding = true;
            AddAnger(inspecting.Anger);
            PlayAction(AngerEmote());
            inspectUntil = Mathf.Max(actionUntil, Time.time + tuning.inspectSeconds);
            return;
        }
        Face(inspecting.Position, 300f);
        if (Time.time < inspectUntil) return;
        lastKnown = inspecting.Position;
        inspecting = null;
        EnterSearch();
    }
}
