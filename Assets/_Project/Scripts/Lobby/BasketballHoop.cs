using System.Collections.Generic;
using UnityEngine;

public sealed class BasketballHoop : LobbyScore
{
    [SerializeField, Min(.1f)] private float scoringRadius = .22f;
    private readonly Dictionary<LobbyProp, (int serial, float at)> entered = new Dictionary<LobbyProp, (int, float)>();
    private readonly Dictionary<LobbyProp, int> scored = new Dictionary<LobbyProp, int>();
    public override string Prompt(PlayerAvatar player) => "Throw a basketball through the hoop from above";
    public override void Apply(PlayerAvatar player, LobbyAction action, string text, int index, Vector2[] points) { }
    public void Cross(LobbyProp ball, bool upper)
    {
        if (!Authority || ball == null || ball.Kind != LobbyPropKind.Basketball || !ball.CanScore ||
            ball.GetComponent<Rigidbody>().linearVelocity.y >= -.05f) return;
        Vector3 point = transform.InverseTransformPoint(ball.transform.position);
        if (new Vector2(point.x, point.z + .35f).sqrMagnitude > scoringRadius * scoringRadius) return;
        if (upper) entered[ball] = (ball.ThrowSerial, Time.unscaledTime);
        else if (entered.TryGetValue(ball, out var pass) && pass.serial == ball.ThrowSerial && Time.unscaledTime - pass.at < 1.2f &&
            (!scored.TryGetValue(ball, out var previous) || previous != ball.ThrowSerial))
        {
            scored[ball] = ball.ThrowSerial; entered.Remove(ball);
            var value = Score; Record(ball.LastThrower, value.Player == ball.LastThrower ? value.Last + 1 : 1);
        }
    }
}
