using UnityEngine;
using UnityEngine.AI;

public sealed partial class GrandpaBrain
{
    private void TryStartAttack(float distance, bool cornered)
    {
        if (attack != AttackKind.None) return;
        if (Mathf.Abs(target.Position.y - transform.position.y) > 1.6f) return;
        bool down = IsDown(target);
        if (distance <= tuning.catchRange && (down || Time.time >= nextAttackAt)) { StartStanding(AttackKind.Catch); return; }
        if (down || Time.time < nextAttackAt) return;
        if (distance <= tuning.sweepRange && HouseNoise.GroundSpeed(target) >= 1f && Facing(target.Position, 150f)) { StartSweep(); return; }
        if (cornered && distance <= tuning.chopRange && Facing(target.Position, 40f)) StartStanding(AttackKind.Chop);
    }

    private void StartSweep()
    {
        attack = AttackKind.Sweep;
        attackSince = Time.time; attackResolved = false;
        attackEnds = Time.time + anim.Length(GrandpaAction.MeleeSweep);
        anim.Play(GrandpaAction.MeleeSweep);
    }

    private void TickSweep()
    {
        if (!attackResolved && Time.time - attackSince >= tuning.sweepHitTime)
        {
            attackResolved = true;
            StrikePigs(tuning.sweepReach, tuning.sweepArc);
        }
        if (Time.time < attackEnds) return;
        attack = AttackKind.None;
        nextAttackAt = Time.time + tuning.attackCooldown;
    }

    private void StartStanding(AttackKind kind)
    {
        attack = kind;
        attackSince = Time.time; attackResolved = false; grabbed = false;
        Stop();
        agent.updateRotation = false;
        GrandpaAction action = kind == AttackKind.Catch ? GrandpaAction.Catch : GrandpaAction.MeleeChop;
        attackEnds = Time.time + anim.Length(action);
        PlayAction(action);
        Enter(GrandpaState.Attack);
    }

    private void TickStandingAttack()
    {
        float elapsed = Time.time - attackSince;
        if (!attackResolved)
        {
            if (Eligible(target))
            {
                if (CanSee(target)) Remember(target);
                Face(target.Position, 300f);
            }
            if (attack == AttackKind.Catch && elapsed >= tuning.catchDecisionTime)
            {
                attackResolved = true;
                PlayerAvatar pig = pullTarget != null && CanPull(pullTarget) ? pullTarget : PigInReach(tuning.catchReach, tuning.catchArc);
                pullTarget = null;
                PigCapture capture = pig != null ? pig.GetComponent<PigCapture>() : null;
                if (capture != null && capture.TryHold(anim))
                {
                    HouseRound.Note(pig, PigFeat.Caught);
                    grabbed = true; carried = capture;
                    anim.SetGait(GrandpaGait.Carry);
                }
                else
                {
                    AddAnger(tuning.angerPerEscape);
                    PlayAction(GrandpaAction.CatchMiss, tuning.catchDecisionTime);
                    attackEnds = actionUntil;
                }
            }
            else if (attack == AttackKind.Chop && elapsed >= tuning.chopHitTime)
            {
                attackResolved = true;
                StrikePigs(tuning.chopReach, tuning.chopArc);
            }
        }
        if (Time.time < attackEnds) return;
        attack = AttackKind.None;
        checking = null;
        nextAttackAt = Time.time + tuning.attackCooldown;
        if (grabbed && carried != null && carried.IsHeld) EnterCarry();
        else { carried = null; ResumeHunt(); }
    }

    private bool Reachable(PlayerAvatar pig, float reach, float fullArc)
    {
        if (!Eligible(pig) || Mathf.Abs(pig.Position.y - transform.position.y) > 1.6f) return false;
        if (FlatDistance(pig.Position, transform.position) > reach || !Facing(pig.Position, fullArc)) return false;
        return ClearLine(transform.position + Vector3.up * 1f, pig.Position + Vector3.up * 0.5f);
    }

    private PlayerAvatar PigInReach(float reach, float fullArc)
    {
        if (target != null && Reachable(target, reach, fullArc)) return target;
        PlayerAvatar best = null;
        float bestDistance = float.PositiveInfinity;
        foreach (PlayerAvatar pig in pigs)
        {
            if (!Reachable(pig, reach, fullArc)) continue;
            float distance = FlatDistance(pig.Position, transform.position);
            if (distance < bestDistance) { bestDistance = distance; best = pig; }
        }
        return best;
    }

    private void StrikePigs(float reach, float fullArc)
    {
        foreach (PlayerAvatar pig in pigs)
        {
            if (!Reachable(pig, reach, fullArc)) continue;
            Vector3 push = pig.Position - transform.position; push.y = 0f;
            pig.GetComponent<PlayerKnockdown>()?.TryFall(push.sqrMagnitude > 0.01f ? push.normalized : transform.forward);
        }
    }

    private void EnterCarry()
    {
        target = null; chaseTime = 0f;
        anim.SetGait(GrandpaGait.Carry);
        agent.stoppingDistance = 0.3f;
        Enter(GrandpaState.Carry);
        if (!PickPlace()) { EnterRelease(); return; }
        Go(placeTarget.StandPosition, tuning.carrySpeed, true);
    }

    private bool PickPlace()
    {
        placeTarget = null;
        placeSlot = -1;
        if (executions == null) return false;
        float bestLength = float.PositiveInfinity;
        for (int i = 0; i < executions.Count; i++)
        {
            ExecutionPoint point = executions.Point(i);
            if (point == null) continue;
            int slot = point.FreeSlot();
            if (slot < 0) continue;
            if (!agent.CalculatePath(point.StandPosition, scratchPath) || scratchPath.status != NavMeshPathStatus.PathComplete) continue;
            float length = PathLength(scratchPath);
            if (length >= bestLength) continue;
            bestLength = length;
            placeTarget = point;
            placeSlot = slot;
        }
        return placeTarget != null;
    }

    private void TickCarry()
    {
        if (carried == null || !carried.InHands)
        {
            carried = null;
            placeTarget = null;
            anim.SetGait(GrandpaGait.Normal);
            EnterPatrol();
            return;
        }
        bool late = Time.time - stateSince > tuning.carryTimeout;
        if (placeTarget != null && !late && Arrived(0.6f) &&
            FlatDistance(transform.position, placeTarget.StandPosition) <= PlaceStandTolerance)
        {
            EnterPlace();
            return;
        }
        if (Arrived(0.6f) || Unreachable || late) EnterRelease();
    }

    private void EnterPlace()
    {
        Stop();
        agent.updateRotation = false;
        releaseDone = false;
        PlayAction(placeTarget.PlaceAction);
        Enter(GrandpaState.Release);
    }

    private void EnterRelease()
    {
        placeTarget = null;
        Stop();
        releaseDone = false;
        PlayAction(GrandpaAction.ReleaseFloor);
        Enter(GrandpaState.Release);
    }

    private void TickRelease()
    {
        float moment = tuning.releaseFloorTime;
        if (placeTarget != null)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, placeTarget.StandRotation, 360f * Time.deltaTime);
            if (!releaseDone)
            {
                Vector3 step = placeTarget.StandPosition - transform.position;
                step.y = 0f;
                agent.Move(Vector3.ClampMagnitude(step, PlaceShuffleSpeed * Time.deltaTime));
            }
            moment = placeTarget.PlaceAction == GrandpaAction.ReleaseFire ? tuning.releaseFireTime : tuning.releaseTableTime;
        }
        if (!releaseDone && Time.time - stateSince >= moment)
        {
            releaseDone = true;
            if (placeTarget != null && carried != null && carried.InHands && placeTarget.Occupant(placeSlot) == null)
            {
                carried.PutOn(executions, placeTarget, placeSlot);
                carried = null;
            }
            else
            {
                DropCarried(tuning.afterReleaseIgnoreSeconds);
                placeTarget = null;
            }
            anim.SetGait(GrandpaGait.Normal);
        }
        if (Time.time < actionUntil) return;
        if (placeTarget != null) EnterGloat();
        else EnterPatrol();
    }

    private void EnterGloat()
    {
        gloatPoint = placeTarget.LookPosition;
        placeTarget = null;
        PlayAction(GrandpaAction.Happy);
        gloatUntil = Time.time + tuning.executionWatchSeconds;
        Enter(GrandpaState.Gloat);
    }

    private void TickGloat()
    {
        if (TrySpot(out PlayerAvatar seen))
        {
            CancelAction();
            EnterNotice(seen);
            return;
        }
        Face(gloatPoint, 240f);
        if (Time.time < gloatUntil) return;
        CancelAction();
        EnterPatrol();
    }
}
