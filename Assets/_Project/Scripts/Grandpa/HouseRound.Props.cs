using System.Collections.Generic;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.AI;

public enum HousePropKind : byte { None = 0, Wet = 1, Mousetrap = 2 }

public struct HouseProp
{
    public HousePropKind Kind;
    public bool Sprung;
    public bool Pushed;
    public byte Turn;
    public Vector3 Position;
    public float Yaw;
    public float Size;
}

public sealed partial class HouseRound
{
    private const float PropFloor = 1.2f;
    private const float IndoorCheck = 8f;
    private const int PropTries = 14;
    private const float WetGap = 1.8f;
    private const float TrapGap = 1f;
    private const float PushFloor = 0.7f;

    private readonly SyncList<HouseProp> props = new SyncList<HouseProp>();
    private readonly List<HouseProp> offlineProps = new List<HouseProp>();
    private readonly List<float> rearmAt = new List<float>();
    private readonly Dictionary<PlayerAvatar, float> propCooldown = new Dictionary<PlayerAvatar, float>();

    public int PropCount => OfflineMode ? offlineProps.Count : props.Count;

    public HouseProp Prop(int index)
    {
        if (OfflineMode) return index >= 0 && index < offlineProps.Count ? offlineProps[index] : default;
        return index >= 0 && index < props.Count ? props[index] : default;
    }

    private void StoreProp(int index, HouseProp prop)
    {
        if (OfflineMode) offlineProps[index] = prop;
        else props[index] = prop;
    }

    private void AddProp(HouseProp prop)
    {
        if (OfflineMode) offlineProps.Add(prop);
        else props.Add(prop);
        rearmAt.Add(0f);
    }

    private void LayProps()
    {
        if (!Driving) return;
        if (OfflineMode) offlineProps.Clear();
        else props.Clear();
        rearmAt.Clear();
        propCooldown.Clear();
        bool wet = Has(HouseDay.WetFloors);
        bool traps = Has(HouseDay.Mousetraps);
        if (!wet && !traps) return;
        List<Vector3> rooms = IndoorPoints();
        if (rooms.Count == 0) return;
        var random = new System.Random(State.DaySeed);
        for (int i = rooms.Count - 1; i > 0; i--)
        {
            int other = random.Next(i + 1);
            (rooms[i], rooms[other]) = (rooms[other], rooms[i]);
        }
        int used = 0;
        if (wet)
        {
            for (int room = 0; room < Mathf.Min(HouseDays.WetRooms, rooms.Count); room++)
                for (int patch = 0; patch < HouseDays.WetPatchesPerRoom; patch++)
                    if (FloorNear(rooms[room], HouseDays.WetSpread, WetGap, random, out Vector3 floor))
                        AddProp(new HouseProp
                        {
                            Kind = HousePropKind.Wet, Position = floor, Yaw = (float)random.NextDouble() * 360f,
                            Size = Mathf.Lerp(0.8f, 1.2f, (float)random.NextDouble()), Turn = (byte)patch
                        });
            used = HouseDays.WetRooms;
        }
        if (!traps) return;
        for (int trap = 0; trap < HouseDays.Mousetraps; trap++)
        {
            Vector3 centre = rooms[(used + trap) % rooms.Count];
            if (FloorNear(centre, HouseDays.MousetrapSpread, TrapGap, random, out Vector3 floor))
                AddProp(new HouseProp { Kind = HousePropKind.Mousetrap, Position = floor, Yaw = (float)random.NextDouble() * 360f, Size = 1f });
        }
    }

    private List<Vector3> IndoorPoints()
    {
        var points = new List<Vector3>();
        HouseLayout layout = HouseLayout.ForScene(gameObject.scene);
        if (layout == null) return points;
        PhysicsScene physics = gameObject.scene.GetPhysicsScene();
        foreach (Transform point in layout.PatrolPoints)
            if (point != null && physics.Raycast(point.position + Vector3.up * 0.5f, Vector3.up, IndoorCheck, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
                points.Add(point.position);
        return points;
    }

    private bool FloorNear(Vector3 centre, float spread, float gap, System.Random random, out Vector3 floor)
    {
        for (int attempt = 0; attempt < PropTries; attempt++)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = Mathf.Sqrt((float)random.NextDouble()) * spread;
            Vector3 wanted = centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            if (!NavMesh.SamplePosition(wanted, out NavMeshHit hit, 1f, NavMesh.AllAreas)) continue;
            if (Mathf.Abs(hit.position.y - centre.y) > PropFloor || Crowded(hit.position, gap)) continue;
            floor = hit.position;
            return true;
        }
        floor = default;
        return false;
    }

    private bool Crowded(Vector3 point, float gap)
    {
        for (int i = 0; i < PropCount; i++)
        {
            Vector3 offset = Prop(i).Position - point;
            if (Mathf.Abs(offset.y) > PropFloor) continue;
            offset.y = 0f;
            if (offset.sqrMagnitude < gap * gap) return true;
        }
        return false;
    }

    private static bool Near(HouseProp prop, Vector3 feet, float reach)
    {
        Vector3 offset = feet - prop.Position;
        if (Mathf.Abs(offset.y) > PropFloor) return false;
        offset.y = 0f;
        return offset.sqrMagnitude <= reach * reach;
    }

    public bool WetUnder(Vector3 feet, float reach)
    {
        for (int i = 0; i < PropCount; i++)
        {
            HouseProp prop = Prop(i);
            if (prop.Kind == HousePropKind.Wet && Near(prop, feet, HouseDays.WetRadius * prop.Size + reach)) return true;
        }
        return false;
    }

    public bool SnapUnder(Vector3 feet, float reach)
    {
        if (!Driving) return false;
        for (int i = 0; i < PropCount; i++)
        {
            HouseProp prop = Prop(i);
            if (prop.Kind != HousePropKind.Mousetrap || prop.Sprung || !prop.Pushed || !Near(prop, feet, HouseDays.MousetrapReach + reach)) continue;
            Snap(i, prop);
            return true;
        }
        return false;
    }

    private void Snap(int index, HouseProp prop)
    {
        prop.Sprung = true;
        prop.Pushed = false;
        prop.Turn++;
        StoreProp(index, prop);
        rearmAt[index] = Time.time + HouseDays.MousetrapRearmSeconds;
    }

    private void TickProps()
    {
        int count = PropCount;
        if (count == 0) return;
        float now = Time.time;
        for (int i = 0; i < count && i < rearmAt.Count; i++)
        {
            if (rearmAt[i] <= 0f || now < rearmAt[i]) continue;
            rearmAt[i] = 0f;
            HouseProp prop = Prop(i);
            prop.Sprung = false;
            prop.Turn++;
            StoreProp(i, prop);
        }
        GrandpaTuning tuning = GrandpaTuning.Current;
        HouseNoise noise = HouseNoise.ForScene(gameObject.scene);
        foreach (PlayerAvatar pig in present)
        {
            if (pig == null || !pig.isActiveAndEnabled || !pig.IsAlive || !HouseNoise.OnGround(pig)) continue;
            if (propCooldown.TryGetValue(pig, out float until) && now < until) continue;
            if (!pig.TryGetComponent(out PlayerKnockdown footing) || !footing.CanFall) continue;
            if (pig.TryGetComponent(out PigCapture capture) && capture.IsHeld) continue;
            Vector3 heading = pig.transform.forward;
            heading.y = 0f;
            for (int i = 0; i < count; i++)
            {
                HouseProp prop = Prop(i);
                if (prop.Kind == HousePropKind.Wet)
                {
                    if (!Near(prop, pig.Position, HouseDays.WetRadius * prop.Size)) continue;
                    if (HouseNoise.GroundSpeed(pig) < tuning.runSpeedThreshold * PigClassPreset.For(pig).MovementMultiplier) continue;
                    if (!footing.TryFall(heading, tuning.pigSlipSeconds)) continue;
                    propCooldown[pig] = now + HouseDays.WetPigCooldown;
                    if (noise != null) noise.Emit(pig.Position, tuning.fallLoudness, NoiseKind.Fall, pig);
                    break;
                }
                if (prop.Kind != HousePropKind.Mousetrap || prop.Sprung || !Near(prop, pig.Position, HouseDays.MousetrapReach)) continue;
                if (pig.CrouchAmount > 0.5f)
                {
                    Push(i, prop, pig);
                    propCooldown[pig] = now + HouseDays.MousetrapPushCooldown;
                    break;
                }
                if (!footing.TryFall(heading * 0.2f, HouseDays.MousetrapPigSeconds)) continue;
                Snap(i, prop);
                propCooldown[pig] = now + HouseDays.MousetrapPigSeconds + 1f;
                if (noise != null) noise.Emit(prop.Position, HouseDays.MousetrapLoudness, NoiseKind.Other, pig);
                break;
            }
        }
    }

    private void Push(int index, HouseProp prop, PlayerAvatar pig)
    {
        Vector3 away = prop.Position - pig.Position;
        away.y = 0f;
        if (away.sqrMagnitude < 0.0001f) away = pig.transform.forward;
        away.y = 0f;
        if (away.sqrMagnitude < 0.0001f) return;
        away.Normalize();
        Vector3 wanted = prop.Position + away * HouseDays.MousetrapPush;
        if (!NavMesh.SamplePosition(wanted, out NavMeshHit hit, PushFloor, NavMesh.AllAreas) || Mathf.Abs(hit.position.y - prop.Position.y) > 0.4f) return;
        prop.Position = hit.position;
        prop.Yaw = Quaternion.LookRotation(away).eulerAngles.y;
        prop.Pushed = true;
        prop.Turn++;
        StoreProp(index, prop);
    }
}
