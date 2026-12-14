using UnityEngine;

public sealed partial class GrandpaBrain
{
    private float angerGain = 1f, angerFloor, nextWetSlip;
    private GrandpaTuning dayTuning;

    private void ApplyDay()
    {
        HouseDay first = round != null ? round.Day : HouseDay.None;
        HouseDay second = round != null ? round.Day2 : HouseDay.None;
        GrandpaTuning baseline = GrandpaTuning.Current;
        if (dayTuning != null) Destroy(dayTuning);
        dayTuning = null;
        tuning = HouseDays.Tune(baseline, first, second);
        if (tuning != baseline) dayTuning = tuning;
        bool mood = first == HouseDay.BadMood || second == HouseDay.BadMood;
        angerGain = mood ? HouseDays.MoodAngerGain : 1f;
        angerFloor = mood ? HouseDays.MoodAngerFloor : 0f;
        if (mood) anger = Mathf.Max(anger, HouseDays.MoodStartAnger);
        nextWetSlip = 0f;
    }

    private bool StepOnProps()
    {
        if (round == null || round.PropCount == 0) return false;
        if (State == GrandpaState.Waiting || State == GrandpaState.Slipped || State == GrandpaState.Tripped) return false;
        if (round.SnapUnder(transform.position, tuning.trapFootReach.x))
        {
            Tumble(true);
            return true;
        }
        if (!Hurrying || Time.time < nextWetSlip) return false;
        Vector3 velocity = agent.velocity;
        velocity.y = 0f;
        if (velocity.magnitude < tuning.investigateSpeed * 0.8f || !round.WetUnder(transform.position, 0f)) return false;
        nextWetSlip = Time.time + HouseDays.WetGrandpaCooldown;
        Tumble(false);
        return true;
    }

    private void OnDestroy()
    {
        if (dayTuning != null) Destroy(dayTuning);
    }
}
