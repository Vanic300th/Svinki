using UnityEngine;

public sealed partial class GrandpaBrain
{
    private static bool IsDown(PlayerAvatar pig) => pig.GetComponent<PlayerKnockdown>()?.IsDown == true;

    private bool Eligible(PlayerAvatar pig)
    {
        if (pig == null || !pig.isActiveAndEnabled || !pig.IsAlive || pig.gameObject.scene != gameObject.scene) return false;
        if (pig.GetComponent<PigCapture>()?.IsHeld == true) return false;
        var player = pig.GetComponent<NetworkPlayer>();
        if (player != null && player.IsSpawned && !player.Owner.IsValid) return false;
        return !ignoreUntil.TryGetValue(pig, out float until) || Time.time >= until;
    }

    private void Ignore(PlayerAvatar pig, float seconds)
    {
        if (pig != null) ignoreUntil[pig] = Time.time + seconds;
    }

    public void LeaveAlone(PlayerAvatar pig, float seconds)
    {
        if (!HasAuthority || pig == null || seconds <= 0f) return;
        if (!ignoreUntil.TryGetValue(pig, out float until) || until < Time.time + seconds) Ignore(pig, seconds);
        if (target == pig) target = null;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private bool CanSee(PlayerAvatar pig)
    {
        Vector3 feet = pig.Position;
        Vector3 flat = feet - transform.position; flat.y = 0f;
        float distance = flat.magnitude;
        float crouch = IsDown(pig) ? 0f : pig.CrouchAmount;

        HidingSpot spot = HidingSpot.Hiding(pig);
        if (spot == null) exposed.Remove(pig);
        else if (!exposed.TryGetValue(pig, out HidingSpot known) || known != spot)
        {
            bool sawItHide = seenAt.TryGetValue(pig, out float at) && Time.time - at <= tuning.hideSeenGrace;
            if (!sawItHide && distance > tuning.hidingRevealDistance) return false;
            exposed[pig] = spot;
        }

        if (distance > tuning.sightDistance * Mathf.Lerp(1f, tuning.crouchedSightMultiplier, crouch) * PigClassPreset.For(pig).Visibility) return false;
        if (distance > tuning.closeAwareness && Vector3.Angle(transform.forward, flat) > tuning.sightAngle * 0.5f) return false;
        Vector3 eye = EyePoint;
        bool visible = ClearLine(eye, feet + Vector3.up * Mathf.Lerp(0.8f, 0.45f, crouch)) ||
                       ClearLine(eye, feet + Vector3.up * Mathf.Lerp(1.35f, 0.75f, crouch));
        if (visible) seenAt[pig] = Time.time;
        return visible;
    }

    private bool ClearLine(Vector3 from, Vector3 to)
    {
        Vector3 direction = to - from;
        float distance = direction.magnitude;
        if (distance < 0.01f) return true;
        int count = gameObject.scene.GetPhysicsScene().Raycast(from, direction / distance, hits, distance, sightBlockers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (!Transparent(hits[i].collider)) return false;
        return true;
    }

    private bool Transparent(Collider collider) =>
        collider.transform.IsChildOf(transform) || collider.GetComponentInParent<PlayerAvatar>() != null ||
        collider.GetComponent<PlayerBallCollision>() != null;

    private bool TrySpot(out PlayerAvatar seen)
    {
        seen = null;
        float best = float.PositiveInfinity;
        foreach (PlayerAvatar pig in pigs)
        {
            if (!Eligible(pig)) continue;
            float distance = FlatDistance(pig.Position, transform.position);
            if (distance < best && CanSee(pig)) { best = distance; seen = pig; }
        }
        return seen != null;
    }

    private void Remember(PlayerAvatar pig)
    {
        HouseRound.Note(pig, PigFeat.Spotted);
        target = pig;
        lastKnown = pig.Position;
        lastSeen = Time.time;
    }

    private void OnNoise(NoiseEvent heard)
    {
        if (!isActiveAndEnabled || noise == null || !HasAuthority) return;
        switch (State)
        {
            case GrandpaState.Patrol:
            case GrandpaState.Doze:
            case GrandpaState.Listen:
            case GrandpaState.CheckNoise:
            case GrandpaState.Search:
            case GrandpaState.Inspect:
            case GrandpaState.GiveUp:
            case GrandpaState.Scold:
                break;
            default:
                return;
        }
        if (heard.Source != null && !Eligible(heard.Source)) return;
        float level = noise.Level(heard, EyePoint) * Hearing;
        if (level < 1f) return;

        bool clear = level >= tuning.clearNoiseLevel;
        if (!clear)
        {
            attention += tuning.faintNoiseAttention;
            if (attention < 1f)
            {
                if (State == GrandpaState.Patrol) EnterListen(heard.Position, false, false);
                else if (State == GrandpaState.Listen && !listenThenCheck) listenPoint = heard.Position;
                return;
            }
        }
        attention = 0f;
        bool loud = level >= tuning.loudNoiseLevel;
        if (State == GrandpaState.Doze) { EnterListen(heard.Position, true, loud); return; }
        if (State == GrandpaState.CheckNoise && noiseLoud && !loud) return;
        EnterCheckNoise(heard.Position, loud);
    }

    private bool TrySpotTrace(out HouseTrace seen)
    {
        seen = null;
        if (traces == null || Time.time < nextTraceLook) return false;
        nextTraceLook = Time.time + 0.25f;
        float best = float.PositiveInfinity;
        Vector3 eye = EyePoint;
        foreach (HouseTrace trace in traces.All)
        {
            if (trace.Noticed) continue;
            Vector3 flat = trace.Position - transform.position;
            if (Mathf.Abs(flat.y) > 2.5f) continue;
            flat.y = 0f;
            float distance = flat.magnitude;
            if (distance >= best || distance > tuning.traceSightDistance) continue;
            if (distance > tuning.closeAwareness && Vector3.Angle(transform.forward, flat) > tuning.sightAngle * 0.5f) continue;
            if (!ClearLine(eye, trace.Position + Vector3.up * 0.3f)) continue;
            best = distance; seen = trace;
        }
        return seen != null;
    }

    private bool TrySpotTrap(out int seen)
    {
        seen = -1;
        if (traps == null || Time.time < nextTrapLook) return false;
        nextTrapLook = Time.time + TrapLookInterval;
        float best = float.PositiveInfinity;
        Vector3 eye = EyePoint;
        for (int i = 0; i < traps.Count; i++)
        {
            if (!traps.Laid(i) || traps.Known(i)) continue;
            Vector3 place = traps.Position(i);
            Vector3 flat = place - transform.position;
            if (Mathf.Abs(flat.y) > 2.5f) continue;
            flat.y = 0f;
            float distance = flat.magnitude;
            if (distance >= best || distance > tuning.trapSightDistance) continue;
            if (distance > tuning.closeAwareness && Vector3.Angle(transform.forward, flat) > tuning.sightAngle * 0.5f) continue;
            if (!ClearLine(eye, place + Vector3.up * 0.15f)) continue;
            best = distance; seen = i;
        }
        return seen >= 0;
    }
}
