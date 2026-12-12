using System;
using UnityEngine;

[DefaultExecutionOrder(280)]
public sealed class ArticulatedRagdoll : MonoBehaviour
{
    [Serializable]
    public struct Segment
    {
        public Transform bone, end;
        public int parent;
        public float radius, mass;
        public Vector3 boxSize, boxCenter;
    }

    [SerializeField] private Segment[] segments = Array.Empty<Segment>();
    [SerializeField, Tooltip("Holds the physics copy of the segments. It leaves the model when the game starts, so the model's own movement never drags it.")] private Transform physicsRoot;
    [SerializeField, Tooltip("One body for each segment, in the same order.")] private Rigidbody[] bodies = Array.Empty<Rigidbody>();
    [SerializeField, Tooltip("One collider for each segment, in the same order. They stay off until the ragdoll runs.")] private Collider[] colliders = Array.Empty<Collider>();
    private Pose[] targets, rest;
    private bool running, simulate, received;
    public int BodyCount => bodies.Length;
    public Vector3 Center => bodies.Length > 0 ? bodies[0].position : transform.position;

    public Vector3 BonePosition(string name)
    {
        for (int i = 0; i < segments.Length; i++)
            if (segments[i].bone.name == name) return running ? bodies[i].position : segments[i].bone.position;
        return transform.position;
    }

    private void Awake()
    {
        physicsRoot.name = name + " articulated physics";
        physicsRoot.SetParent(null, true);
        targets = new Pose[segments.Length];
        rest = new Pose[segments.Length];
        for (int i = 0; i < segments.Length; i++)
        {
            rest[i] = new Pose(segments[i].bone.localPosition, segments[i].bone.localRotation);
            bodies[i].solverIterations = 14;
            bodies[i].solverVelocityIterations = 8;
            bodies[i].maxDepenetrationVelocity = 2;
            bodies[i].maxAngularVelocity = 12;
        }
    }

    public void Begin(bool authority, bool worldCollisions, Vector3 impulse)
    {
        running = true;
        simulate = authority;
        received = false;
        for (int i = 0; i < bodies.Length; i++)
        {
            bodies[i].position = segments[i].bone.position;
            bodies[i].rotation = segments[i].bone.rotation;
            bodies[i].isKinematic = !authority;
            colliders[i].enabled = authority && worldCollisions;
            if (authority)
            {
                bodies[i].linearVelocity = impulse;
                bodies[i].angularVelocity = Vector3.zero;
                bodies[i].WakeUp();
            }
        }
        if (authority && worldCollisions)
        {
            for (int i = 0; i < colliders.Length; i++)
                for (int j = i + 1; j < colliders.Length; j++) Physics.IgnoreCollision(colliders[i], colliders[j], true);
            foreach (var c in GetComponentsInChildren<Collider>(true))
                foreach (var part in colliders) Physics.IgnoreCollision(c, part, true);
        }
    }

    public void SetDamping(float linear, float angular)
    {
        foreach (var body in bodies)
        {
            body.linearDamping = linear;
            body.angularDamping = angular;
        }
    }

    public void SetJointMotion(float twist, float swing1, float swing2, float angularSpeed)
    {
        foreach (var body in bodies)
        {
            body.maxAngularVelocity = angularSpeed;
            var joint = body.GetComponent<CharacterJoint>();
            if (joint == null) continue;
            joint.lowTwistLimit = new SoftJointLimit { limit = -twist };
            joint.highTwistLimit = new SoftJointLimit { limit = twist };
            joint.swing1Limit = new SoftJointLimit { limit = swing1 };
            joint.swing2Limit = new SoftJointLimit { limit = swing2 };
        }
    }

    public void Pin(string name, Vector3 point, Quaternion rotation, bool immediate)
    {
        if (!simulate) return;
        for (int i = 0; i < segments.Length; i++)
            if (segments[i].bone.name == name)
            {
                var body = bodies[i];
                body.isKinematic = true;
                if (immediate)
                {
                    body.position = point;
                    body.rotation = rotation;
                }
                else
                {
                    body.MovePosition(point);
                    body.MoveRotation(rotation);
                }
                return;
            }
    }

    public void End()
    {
        if (!running) return;
        running = false;
        for (int i = 0; i < bodies.Length; i++)
        {
            bodies[i].isKinematic = true;
            colliders[i].enabled = false;
            segments[i].bone.SetLocalPositionAndRotation(rest[i].position, rest[i].rotation);
        }
    }

    public RagdollFrame Capture(uint id = 0)
    {
        var frame = new RagdollFrame { FallId = id, Positions = new Vector3[bodies.Length], Rotations = new Quaternion[bodies.Length] };
        for (int i = 0; i < bodies.Length; i++)
        {
            frame.Positions[i] = bodies[i].position;
            frame.Rotations[i] = bodies[i].rotation;
        }
        return frame;
    }

    public void Receive(RagdollFrame frame)
    {
        if (!running || simulate
            || frame.Positions == null || frame.Rotations == null
            || frame.Positions.Length != bodies.Length || frame.Rotations.Length != bodies.Length)
            return;
        for (int i = 0; i < bodies.Length; i++)
        {
            targets[i] = new Pose(frame.Positions[i], frame.Rotations[i]);
            if (!received) bodies[i].transform.SetPositionAndRotation(targets[i].position, targets[i].rotation);
        }
        received = true;
    }

    private void LateUpdate()
    {
        if (!running) return;
        float blend = 1 - Mathf.Exp(-Time.deltaTime * 30);
        for (int i = 0; i < bodies.Length; i++)
        {
            var p = bodies[i].transform;
            if (!simulate && received)
                p.SetPositionAndRotation(Vector3.Lerp(p.position, targets[i].position, blend), Quaternion.Slerp(p.rotation, targets[i].rotation, blend));
            segments[i].bone.SetPositionAndRotation(p.position, p.rotation);
        }
    }

    private void OnDisable()
    {
        foreach (var b in bodies) if (b != null) b.isKinematic = true;
        foreach (var c in colliders) if (c != null) c.enabled = false;
    }

    private void OnDestroy() { if (physicsRoot != null) Destroy(physicsRoot.gameObject); }
}
