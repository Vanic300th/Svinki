using UnityEngine;

public sealed partial class HouseRound
{
    public HouseDay Day => (HouseDay)State.Day;
    public HouseDay Day2 => (HouseDay)State.Day2;
    public int DaysPassed => State.Passed;
    public int DaySeed => State.DaySeed;
    public string DayRoom => State.DayRoom ?? "";

    public bool Has(HouseDay day) => day != HouseDay.None && (Day == day || Day2 == day);

    private int Crowd(int pigs) => Has(HouseDay.Invasion) ? pigs + HouseDays.InvasionExtraPigs : pigs;

    private void Start()
    {
        var show = new GameObject("Grandpa's day");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(show, gameObject.scene);
        show.AddComponent<HouseDayShow>();
    }
}
