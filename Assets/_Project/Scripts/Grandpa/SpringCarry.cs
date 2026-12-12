using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(200)]
public sealed class SpringCarry : MonoBehaviour
{
    private const float LostBelow = -60f;

    [SerializeField] private Rigidbody body;
    [Tooltip("Solid shapes of the thing. Its carriers walk through them.")]
    [SerializeField] private Collider[] shapes = new Collider[0];
    [Tooltip("How the thing hangs on the beam and who can lift it.")]
    [SerializeField] private CarryKind kind = CarryKind.BigDish;
    [Tooltip("How loud its hits are compared with a hard thing of the same mass.")]
    [SerializeField, Range(0f, 2f)] private float loudness = 1f;

    private SpringGrip grip;
    private CarryFollower follower;
    private GrandpaTuning tuning;
    private PlayerAvatar lastHand;
    private bool awake;
    private float quietUntil;
    private Vector3 restPosition;
    private Quaternion restRotation = Quaternion.identity;

    public event Action Settled;
    public event Action Stopped;

    public static bool Authority
    {
        get
        {
            NetworkLobby lobby = NetworkLobby.Instance;
            return lobby == null || lobby.Offline || lobby.IsHost;
        }
    }

    public Rigidbody Body => body;
    public SpringGrip Grip => grip ??= new SpringGrip(transform, body, shapes, kind, true);
    public IReadOnlyList<PlayerAvatar> Carriers => Grip.Carriers;
    public PlayerAvatar Leader => Grip.Leader;
    public bool Full => Grip.Full;
    public bool Lifted => Grip.Lifted;
    public bool Driven => Authority ? body != null && !body.isKinematic : Follower.Following || Carriers.Count > 0;
    public bool Moving => Authority ? body != null && !body.isKinematic && !body.IsSleeping() : Follower.Following && !Follower.Settling;

    private CarryFollower Follower => follower ??= new CarryFollower(transform, body, shapes, Grip);

    public bool Carries(PlayerAvatar pig) => Grip.Carries(pig);

    public bool Lost(PlayerAvatar pig) => Grip.Lost(pig);

    private void Awake()
    {
        if (body == null) body = GetComponent<Rigidbody>();
        tuning = GrandpaTuning.Current;
    }

    public bool Join(PlayerAvatar pig)
    {
        if (Authority && Full || !Grip.Join(pig, body.mass, transform.position)) return false;
        lastHand = pig;
        if (Authority) Loosen();
        return true;
    }

    public void Leave(PlayerAvatar pig) => Grip.Leave(pig);

    public void LeaveAll() => Grip.LeaveAll();

    public void Loosen()
    {
        if (body == null || !body.isKinematic) return;
        restPosition = body.position;
        restRotation = body.rotation;
        body.isKinematic = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.WakeUp();
        awake = true;
    }

    public void Freeze()
    {
        LeaveAll();
        awake = false;
        if (body == null || body.isKinematic) return;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.interpolation = RigidbodyInterpolation.None;
        body.isKinematic = true;
    }

    public void Hear(Vector3 position, float yaw, Vector3 velocity, bool rest, float roundTrip) =>
        Follower.Hear(position, Quaternion.Euler(0f, yaw, 0f), velocity, rest, roundTrip);

    private void FixedUpdate()
    {
        Grip.Prune();
        if (!Authority || body == null || body.isKinematic) return;
        if (body.position.y < LostBelow)
        {
            Recover();
            return;
        }
        Grip.Pull(Time.fixedDeltaTime);
        if (!body.IsSleeping())
        {
            awake = true;
            return;
        }
        if (!awake || Carriers.Count > 0) return;
        awake = false;
        restPosition = body.position;
        restRotation = body.rotation;
        Settled?.Invoke();
    }

    private void Update()
    {
        if (Authority || !Follower.Following) return;
        if (!Follower.Step(Time.deltaTime)) Stopped?.Invoke();
    }

    private void Recover()
    {
        LeaveAll();
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.position = restPosition;
        body.rotation = restRotation;
        transform.SetPositionAndRotation(restPosition, restRotation);
        body.Sleep();
        awake = false;
        Settled?.Invoke();
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!Authority || body == null || body.isKinematic || collision.contactCount == 0) return;
        Grip.Contact(collision);
        float speed = collision.relativeVelocity.magnitude;
        if (Time.time < quietUntil || speed < tuning.thingQuietSpeed) return;
        quietUntil = Time.time + tuning.thingNoiseCooldown;
        float heard = Mathf.Min(tuning.thingMaxLoudness,
            speed * loudness * (tuning.thingLoudnessBase + tuning.thingLoudnessPerMassDecade * Mathf.Log10(1f + body.mass)));
        HouseNoise noise = HouseNoise.ForScene(gameObject.scene);
        if (noise != null) noise.Emit(collision.GetContact(0).point, heard, NoiseKind.Other, Leader != null ? Leader : lastHand);
    }

    private void OnCollisionStay(Collision collision)
    {
        if (Authority) Grip.Contact(collision);
    }
}
