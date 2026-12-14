using UnityEngine;

public sealed partial class GrandpaBrain
{
    private bool Hurrying => State == GrandpaState.Chase || State == GrandpaState.Investigate || State == GrandpaState.Search ||
        State == GrandpaState.CheckNoise || State == GrandpaState.CheckHide || State == GrandpaState.Carry;

    private bool StepOnTrap()
    {
        if (StepOnProps()) return true;
        if (traps == null || !Hurrying) return false;
        Vector3 velocity = agent.velocity;
        velocity.y = 0f;
        if (velocity.magnitude < tuning.trapFallSpeed) return false;
        int trap = traps.Under(transform.position, tuning.trapFootReach.x);
        if (trap < 0) return false;
        Fall(trap);
        return true;
    }

    private void Fall(int trap)
    {
        bool tripped = traps.Kind(trap) == FoodSpill.Peas;
        traps.Spring(trap);
        Tumble(tripped);
    }

    private void Tumble(bool tripped)
    {
        if (carried != null && carried.InHands)
        {
            var pig = carried.GetComponent<PlayerAvatar>();
            DropCarried(tuning.rescueImmunitySeconds);
            if (pig != null) lastKnown = pig.Position;
        }
        carried = null;
        placeTarget = null; pullTarget = null; checking = null; inspecting = null;
        if (attack == AttackKind.Sweep) anim.Play(GrandpaAction.None);
        attack = AttackKind.None;
        anim.SetGait(GrandpaGait.Normal);
        AddAnger(tuning.angerPerFall);
        Stop();
        agent.updateRotation = false;
        GrandpaAction fall = tripped ? GrandpaAction.TripFall : GrandpaAction.SlipFall;
        PlayAction(fall);
        float length = anim.Length(fall);
        fallUntil = Time.time + (length > 0f ? length * tuning.trapRiseShare : FallWithoutClip);
        Enter(tripped ? GrandpaState.Tripped : GrandpaState.Slipped);
    }

    private void TickFallen()
    {
        if (Time.time < fallUntil) return;
        agent.updateRotation = true;
        if (TrySpot(out PlayerAvatar seen)) { Remember(seen); EnterChase(); return; }
        EnterSearch();
    }

    private void EnterScold(int trap)
    {
        traps.Notice(trap);
        scoldPoint = traps.Position(trap);
        AddAnger(tuning.angerPerTrap);
        Stop();
        agent.updateRotation = false;
        PlayAction(AngerEmote());
        scoldUntil = Mathf.Max(actionUntil, Time.time + tuning.trapScoldSeconds);
        Enter(GrandpaState.Scold);
    }

    private void TickScold()
    {
        if (TrySpot(out PlayerAvatar seen))
        {
            CancelAction();
            EnterNotice(seen);
            return;
        }
        Face(scoldPoint, 300f);
        if (Time.time >= scoldUntil) EnterPatrol();
    }

    private bool Sidestep()
    {
        if (traps == null || Time.time < nextSidestep || agent.pathPending || !agent.hasPath) return false;
        nextSidestep = Time.time + SidestepInterval;
        Vector3 from = transform.position;
        Vector3 ahead = agent.steeringTarget - from;
        ahead.y = 0f;
        float length = ahead.magnitude;
        if (length < 0.3f) return false;
        Vector3 heading = ahead / length;
        Vector3 right = Vector3.Cross(Vector3.up, heading);
        length = Mathf.Min(length, tuning.trapLookAhead);
        for (int i = 0; i < traps.Count; i++)
        {
            if (!traps.Laid(i) || !traps.Known(i) || sidestepped.Contains(i)) continue;
            Vector3 place = traps.Position(i);
            Vector3 offset = place - from;
            if (Mathf.Abs(offset.y) > 1.2f) continue;
            offset.y = 0f;
            float keep = traps.Radius(i) + tuning.trapFootReach.x;
            float along = Vector3.Dot(offset, heading);
            if (along < 0f || (offset - heading * Mathf.Min(along, length)).magnitude > keep) continue;
            sidestepped.Add(i);
            float clear = traps.Radius(i) + agent.radius + tuning.trapSidestepGap;
            float side = Vector3.Dot(offset, right) >= 0f ? -1f : 1f;
            for (int attempt = 0; attempt < 2; attempt++, side = -side)
            {
                if (!Walkable(place + right * (side * clear), out Vector3 point)) continue;
                sidestepResume = destination;
                sidestepping = true;
                sidestepSince = Time.time;
                Go(point, tuning.patrolSpeed, false);
                return true;
            }
        }
        return false;
    }

    public void LoseCarried(bool sneezing)
    {
        if (!HasAuthority || carried == null || !carried.InHands) return;
        var pig = carried.GetComponent<PlayerAvatar>();
        DropCarried(tuning.rescueImmunitySeconds);
        placeTarget = null;
        attack = AttackKind.None;
        anim.SetGait(GrandpaGait.Normal);
        AddAnger(tuning.angerPerEscape);
        if (pig != null) lastKnown = pig.Position;
        Stop();
        agent.updateRotation = false;
        if (sneezing)
        {
            windedRecovering = false;
            windedUntil = Time.time + tuning.pepperStunSeconds;
            anim.Play(GrandpaAction.BreathIn);
            Enter(GrandpaState.Sneeze);
            return;
        }
        PlayAction(GrandpaAction.CatchMiss, tuning.catchDecisionTime);
        fumbleUntil = Mathf.Max(actionUntil, Time.time + tuning.fumbleSeconds);
        Enter(GrandpaState.Fumble);
    }

    private void TickFumble()
    {
        if (Time.time >= fumbleUntil) EnterSearch();
    }

    private void TickSneeze()
    {
        if (!windedRecovering)
        {
            if (Time.time < windedUntil) return;
            windedRecovering = true;
            PlayAction(GrandpaAction.BreathOut);
            return;
        }
        if (Time.time >= actionUntil) EnterSearch();
    }

    private void DropCarried(float ignoreSeconds)
    {
        if (carried == null) return;
        if (carried.IsHeld)
        {
            var pig = carried.GetComponent<PlayerAvatar>();
            carried.Release(FloorPointNear(carried.HeldBodyPosition, carried.transform));
            if (ignoreSeconds > 0f) Ignore(pig, ignoreSeconds);
        }
        carried = null;
    }
}
