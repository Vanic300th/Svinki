using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed class BasketballHoop : LobbyScore
{
    [SerializeField, Min(.1f)] private float scoringRadius = .22f;
    [SerializeField, Min(1f)] private float threePointDistance = 6f;
    [SerializeField] private Vector3 tableOffset = new Vector3(1.9f, 1.3f, 0f);
    private readonly Dictionary<LobbyProp, Vector3> previous = new Dictionary<LobbyProp, Vector3>();
    private readonly Dictionary<LobbyProp, int> scored = new Dictionary<LobbyProp, int>();
    private LobbyProp[] balls;
    private Vector3 rim;
    protected override string Title => GameLanguage.Code == "ru" ? "БАСКЕТБОЛ" : "BASKETBALL";
    protected override Vector3 TableOffset => tableOffset;
    public override string Prompt(PlayerAvatar player) => GameLanguage.Code == "ru" ? "Забрось мяч в кольцо сверху" : "Throw a basketball through the hoop from above";
    public override void Apply(PlayerAvatar player, LobbyAction action, string text, int index, Vector2[] points) { }

    private void Awake()
    {
        var parts = GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger && c.name.StartsWith("Hoop rim")).ToArray();
        rim = parts.Length > 0 ? parts.Aggregate(Vector3.zero, (sum, c) => sum + c.transform.position) / parts.Length : transform.position;
    }

    private void FixedUpdate()
    {
        if (!Authority) return;
        balls ??= FindObjectsByType<LobbyProp>(FindObjectsSortMode.None).Where(p => p.Kind == LobbyPropKind.Basketball && p.gameObject.scene == gameObject.scene).ToArray();
        foreach (var ball in balls)
        {
            if (ball == null) continue;
            Vector3 now = ball.transform.position;
            if (ball.Holder == null && previous.TryGetValue(ball, out var before) && before.y > rim.y && now.y <= rim.y)
            {
                Vector3 cross = Vector3.Lerp(before, now, (before.y - rim.y) / (before.y - now.y));
                if (new Vector2(cross.x - rim.x, cross.z - rim.z).sqrMagnitude <= scoringRadius * scoringRadius) Basket(ball);
            }
            previous[ball] = now;
        }
    }

    private void Basket(LobbyProp ball)
    {
        if (!ball.CanScore || scored.TryGetValue(ball, out int serial) && serial == ball.ThrowSerial) return;
        scored[ball] = ball.ThrowSerial;
        float distance = new Vector2(ball.ThrowOrigin.x - rim.x, ball.ThrowOrigin.z - rim.z).magnitude;
        Record(ball.LastThrowerId, ball.LastThrower, distance >= threePointDistance ? 3 : 2);
    }
}
