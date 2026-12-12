using UnityEngine;

public sealed partial class GrandpaBrain
{
    private void EnterNotice(PlayerAvatar pig)
    {
        Remember(pig);
        AddAnger(tuning.angerPerSighting);
        Stop();
        agent.updateRotation = false;
        PlayAction(GrandpaAction.FistShake);
        Enter(GrandpaState.Notice);
    }

    private void TickNotice()
    {
        if (Eligible(target) && CanSee(target)) Remember(target);
        Face(lastKnown, 360f);
        if (Time.time - stateSince >= tuning.noticeSeconds) EnterChase();
    }

    private void EnterChase()
    {
        CancelAction();
        stuckTime = 0f;
        Enter(GrandpaState.Chase);
        Go(ApproachPoint(target != null ? target.Position : lastKnown, out chaseDirect), ChaseSpeed, false);
        agent.stoppingDistance = chaseDirect ? 1.1f : 0.1f;
    }

    private void TickChase()
    {
        if (!Eligible(target))
        {
            if (TrySpot(out PlayerAvatar other)) Remember(other);
            else { EnterSearch(); return; }
        }
        if (CanSee(target)) Remember(target);
        else if (Time.time - lastSeen <= tuning.trackAfterLost) lastKnown = target.Position;
        else { EnterInvestigate(); return; }

        if (attack == AttackKind.None && TrySpot(out PlayerAvatar nearer) && nearer != target &&
            FlatDistance(nearer.Position, transform.position) < FlatDistance(target.Position, transform.position) * 0.6f)
            Remember(nearer);

        chaseTime += Time.deltaTime;
        Pursue(target, Time.deltaTime);
        if (chaseTime >= tuning.chaseStaminaSeconds && attack == AttackKind.None && !IsDown(target)) { EnterWinded(); return; }

        agent.speed = ChaseSpeed;
        Follow(target.Position);

        float distance = FlatDistance(target.Position, transform.position);
        bool standing = !agent.pathPending && agent.velocity.sqrMagnitude < 0.09f;
        bool outOfHands = distance > tuning.catchRange || Mathf.Abs(target.Position.y - transform.position.y) > 1.6f;
        bool cornered = outOfHands && (standing || !chaseDirect && FlatDistance(destination, transform.position) < 0.8f);
        if (cornered && attack == AttackKind.None)
        {
            HidingSpot den = Den(target);
            if (den != null && (!checkedAt.TryGetValue(den, out float checkedTime) || Time.time - checkedTime >= tuning.hideRecheckSeconds))
            {
                EnterCheckHide(den);
                return;
            }
            Face(target.Position, 360f);
        }
        stuckTime = cornered ? stuckTime + Time.deltaTime : 0f;
        if (stuckTime >= tuning.stuckSeconds && attack == AttackKind.None)
        {
            Ignore(target, 6f);
            AddAnger(tuning.angerPerEscape);
            EnterGiveUp();
            return;
        }
        TryStartAttack(distance, cornered && stuckTime >= 0.25f);
    }

    private void EnterInvestigate()
    {
        Enter(GrandpaState.Investigate);
        agent.stoppingDistance = 0.3f;
        Go(ApproachPoint(lastKnown, out _), ChaseSpeed, true);
    }

    private void TickInvestigate()
    {
        if (TrySpot(out PlayerAvatar seen)) { Remember(seen); EnterChase(); return; }
        chaseTime += Time.deltaTime;
        if (Arrived(1f) || Time.time - stateSince > 6f) EnterSearch();
    }

    private void EnterSearch()
    {
        agent.stoppingDistance = 0.3f;
        agent.updateRotation = true;
        hasDestination = false;
        lookUntil = 0f;
        searchEnds = Time.time + tuning.searchDuration;
        QueueHideChecks();
        Enter(GrandpaState.Search);
    }

    private void QueueHideChecks()
    {
        hideQueue.Clear();
        foreach (HidingSpot spot in HidingSpot.All)
        {
            if (spot == null || spot.gameObject.scene != gameObject.scene) continue;
            if (Mathf.Abs(spot.Center.y - lastKnown.y) > 2.5f) continue;
            if (FlatDistance(spot.Center, lastKnown) > tuning.hideCheckRadius) continue;
            if (checkedAt.TryGetValue(spot, out float at) && Time.time - at < tuning.hideRecheckSeconds) continue;
            hideQueue.Add(spot);
        }
        Vector3 origin = lastKnown;
        hideQueue.Sort((a, b) => FlatDistance(a.Center, origin).CompareTo(FlatDistance(b.Center, origin)));
        if (hideQueue.Count > tuning.hideChecksPerSearch)
            hideQueue.RemoveRange(tuning.hideChecksPerSearch, hideQueue.Count - tuning.hideChecksPerSearch);
    }

    private void TickSearch()
    {
        if (TrySpot(out PlayerAvatar seen)) { Remember(seen); EnterChase(); return; }
        if (hideQueue.Count > 0)
        {
            HidingSpot next = hideQueue[0];
            hideQueue.RemoveAt(0);
            if (next != null) { EnterCheckHide(next); return; }
        }
        if (Time.time >= searchEnds) { EnterGiveUp(); return; }
        if (!hasDestination)
        {
            if (lookUntil > 0f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, lookYaw, 0f), 140f * Time.deltaTime);
                if (Time.time < lookUntil) return;
                lookUntil = 0f;
            }
            if (RandomPointNear(lastKnown, tuning.searchRadius, out Vector3 point)) Go(point, tuning.investigateSpeed, true);
            else searchEnds = 0f;
            return;
        }
        if (Arrived(0.5f) || Unreachable)
        {
            Stop();
            lookUntil = Time.time + tuning.lookAroundTime;
            lookYaw = transform.eulerAngles.y + Random.Range(70f, 160f) * (Random.value < 0.5f ? -1f : 1f);
        }
    }

    private void EnterCheckHide(HidingSpot spot)
    {
        checking = spot;
        checkStanding = false;
        agent.stoppingDistance = 0.3f;
        Enter(GrandpaState.CheckHide);
        Go(ApproachPoint(spot.CheckPosition, out _), tuning.investigateSpeed, true);
    }

    private void TickCheckHide()
    {
        if (checking == null) { ReturnToSearch(); return; }
        if (TrySpot(out PlayerAvatar seen))
        {
            Remember(seen);
            if (!checking.Holds(seen)) { EnterChase(); return; }
        }
        if (!checkStanding)
        {
            if (!Arrived(0.6f) && !Unreachable && Time.time - stateSince <= 10f) return;
            if (FlatDistance(transform.position, checking.CheckPosition) > 2f) { ReturnToSearch(); return; }
            Stop();
            agent.updateRotation = false;
            checkStanding = true;
            HouseDoors doors = HouseDoors.ForScene(gameObject.scene);
            if (doors != null) doors.Open(checking);
            anim.SetGait(GrandpaGait.Crouch);
            checkUntil = Time.time + tuning.hideCheckSeconds;
            return;
        }
        Face(checking.Center, 300f);
        if (Time.time < checkUntil) return;
        checkedAt[checking] = Time.time;

        PlayerAvatar found = null;
        float nearest = float.PositiveInfinity;
        foreach (PlayerAvatar pig in pigs)
        {
            if (!Eligible(pig) || !checking.Holds(pig)) continue;
            exposed[pig] = checking;
            float distance = FlatDistance(pig.Position, transform.position);
            if (distance < nearest) { nearest = distance; found = pig; }
        }
        if (found == null) { ReturnToSearch(); return; }

        Remember(found);
        AddAnger(tuning.angerPerSighting);
        if (CanPull(found))
        {
            pullTarget = found;
            StartStanding(AttackKind.Catch);
        }
        else EnterChase();
    }

    private static HidingSpot Den(PlayerAvatar pig)
    {
        foreach (HidingSpot spot in HidingSpot.All)
            if (spot != null && spot.Holds(pig)) return spot;
        return null;
    }

    private bool CanPull(PlayerAvatar pig) => checking != null && Eligible(pig) && checking.Holds(pig) &&
        Mathf.Abs(pig.Position.y - transform.position.y) <= 1.6f &&
        FlatDistance(pig.Position, transform.position) <= tuning.hidePullReach;

    private void ReturnToSearch()
    {
        checking = null;
        agent.updateRotation = true;
        hasDestination = false;
        lookUntil = 0f;
        if (hideQueue.Count == 0) searchEnds = Time.time + tuning.searchDuration * 0.5f;
        Enter(GrandpaState.Search);
    }

    private void EnterGiveUp()
    {
        Stop();
        if (target != null) exposed.Remove(target);
        target = null;
        PlayAction(AngerEmote());
        Enter(GrandpaState.GiveUp);
    }

    private void TickGiveUp()
    {
        if (TrySpot(out PlayerAvatar seen)) { Remember(seen); EnterChase(); return; }
        if (Time.time >= actionUntil) EnterPatrol();
    }

    private void EnterWinded()
    {
        Stop();
        chaseTime = 0f;
        windedRecovering = false;
        windedUntil = Time.time + tuning.windedSeconds;
        anim.Play(GrandpaAction.BreathIn);
        Enter(GrandpaState.Winded);
    }

    private void TickWinded()
    {
        if (Eligible(target) && CanSee(target)) Remember(target);
        if (!windedRecovering)
        {
            if (Time.time < windedUntil) return;
            windedRecovering = true;
            PlayAction(GrandpaAction.BreathOut);
            return;
        }
        if (Time.time >= actionUntil) ResumeHunt();
    }

    private void ResumeHunt()
    {
        agent.updateRotation = true;
        if (Eligible(target) && Time.time - lastSeen <= 1.5f) { EnterChase(); return; }
        if (TrySpot(out PlayerAvatar seen)) { Remember(seen); EnterChase(); return; }
        if (target != null || Time.time - lastSeen <= 6f) EnterSearch();
        else EnterPatrol();
    }
}
