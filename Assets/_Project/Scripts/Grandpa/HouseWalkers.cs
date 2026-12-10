using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class HouseWalkers
{
    public struct Walker
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public float Radius;
        public float Height;

        public Bounds Body => new Bounds(Position + Vector3.up * (Height * 0.5f), new Vector3(Radius * 2f, Height, Radius * 2f));
    }

    private const float GrandpaRadius = 0.75f;
    private const float GrandpaHeight = 3.7f;
    private const float TeleportStep = 1.5f;

    private readonly float pigRadius;
    private readonly float pigHeight;
    private readonly List<PlayerAvatar> pigs = new List<PlayerAvatar>();
    private readonly Dictionary<Transform, Vector3> before = new Dictionary<Transform, Vector3>();
    private readonly SceneSearch<GrandpaAnimator> grandpa = new SceneSearch<GrandpaAnimator>();

    public HouseWalkers(float pigRadius, float pigHeight)
    {
        this.pigRadius = pigRadius;
        this.pigHeight = pigHeight;
    }

    public List<Walker> All { get; } = new List<Walker>();

    public void Gather(Scene scene, float deltaTime)
    {
        All.Clear();
        PlayerRegistry.GetPlayers(scene, pigs);
        if (before.Count > pigs.Count + 1) before.Clear();
        foreach (PlayerAvatar pig in pigs)
            if (pig != null) Note(pig.transform, pigRadius, pigHeight, deltaTime);
        GrandpaAnimator found = grandpa.Find(scene);
        if (found != null) Note(found.transform, GrandpaRadius, GrandpaHeight, deltaTime);
    }

    private void Note(Transform body, float radius, float height, float deltaTime)
    {
        Vector3 position = body.position;
        Vector3 velocity = Vector3.zero;
        if (before.TryGetValue(body, out Vector3 last))
        {
            Vector3 step = position - last;
            step.y = 0f;
            if (step.sqrMagnitude <= TeleportStep * TeleportStep) velocity = step / deltaTime;
        }
        before[body] = position;
        All.Add(new Walker { Position = position, Velocity = velocity, Radius = radius, Height = height });
    }
}
