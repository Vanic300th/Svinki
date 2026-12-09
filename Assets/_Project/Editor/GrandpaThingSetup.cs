using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

public static class GrandpaThingSetup
{
    private const string AttachedMark = " (attached)";

    public static string Prepare(Transform building)
    {
        int bodies = 0, shapes = 0;
        foreach (HouseThing thing in building.GetComponentsInChildren<HouseThing>(true))
        {
            Body(thing);
            bodies++;
            if (thing.Piece) shapes += Stand(thing);
        }
        return bodies + " thing bodies, " + shapes + " attached piece shapes";
    }

    private static void Body(HouseThing thing)
    {
        if (!thing.TryGetComponent(out Rigidbody body)) body = thing.gameObject.AddComponent<Rigidbody>();
        body.mass = thing.Mass;
        body.isKinematic = true;
        body.useGravity = true;
        body.interpolation = RigidbodyInterpolation.None;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
    }

    private static int Stand(HouseThing piece)
    {
        Transform core = piece.transform.parent;
        if (core == null || core.GetComponentInParent<HouseThing>(true) == null) return 0;
        string label = piece.name + AttachedMark;
        for (int i = core.childCount - 1; i >= 0; i--)
            if (core.GetChild(i).name == label) Object.DestroyImmediate(core.GetChild(i).gameObject);

        Collider[] own = piece.GetComponentsInChildren<Collider>(true)
            .Where(shape => !shape.isTrigger && shape.GetComponentInParent<HouseThing>(true) == piece).ToArray();
        var made = new List<Collider>();
        if (!piece.Shard && own.Length > 0)
        {
            var holder = new GameObject(label).transform;
            holder.SetParent(core, false);
            holder.SetLocalPositionAndRotation(piece.transform.localPosition, piece.transform.localRotation);
            holder.localScale = piece.transform.localScale;
            holder.gameObject.layer = piece.gameObject.layer;
            var mirrors = new Dictionary<Transform, Transform> { [piece.transform] = holder };
            foreach (Collider shape in own)
            {
                Transform target = Mirror(shape.transform, mirrors);
                if (!ComponentUtility.CopyComponent(shape) || !ComponentUtility.PasteComponentAsNew(target.gameObject))
                    throw new InvalidOperationException("Could not copy the collider of " + piece.name + ".");
                Collider copy = target.GetComponents<Collider>().Last();
                copy.enabled = true;
                made.Add(copy);
                shape.enabled = false;
            }
        }
        var data = new SerializedObject(piece);
        SerializedProperty list = data.FindProperty("attachedShapes");
        list.arraySize = made.Count;
        for (int i = 0; i < made.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = made[i];
        data.ApplyModifiedPropertiesWithoutUndo();
        return made.Count;
    }

    private static Transform Mirror(Transform source, Dictionary<Transform, Transform> mirrors)
    {
        if (mirrors.TryGetValue(source, out Transform made)) return made;
        Transform parent = Mirror(source.parent, mirrors);
        made = new GameObject(source.name).transform;
        made.SetParent(parent, false);
        made.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
        made.localScale = source.localScale;
        made.gameObject.layer = source.gameObject.layer;
        mirrors[source] = made;
        return made;
    }
}
