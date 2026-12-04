using System;
using UnityEngine;

[Flags]
public enum FoodPlace
{
    None = 0,
    Fridge = 1 << 0,
    Kitchen = 1 << 1,
    Pantry = 1 << 2,
    Dining = 1 << 3,
    Living = 1 << 4,
    Cellar = 1 << 5,
    Bedroom = 1 << 6,
    Study = 1 << 7,
    Garden = 1 << 8,
    GardenBed = 1 << 9
}

[DisallowMultipleComponent]
public sealed class FoodSpot : MonoBehaviour
{
    [SerializeField] private FoodPlace place = FoodPlace.Kitchen;
    [Tooltip("How far a dish may spread from the point before it touches something or hangs over an edge.")]
    [SerializeField, Min(0f)] private float room = 0.3f;
    [Tooltip("Free height above the surface.")]
    [SerializeField, Min(0f)] private float headroom = 0.5f;

    public FoodPlace Place => place;
    public float Room => room;
    public float Headroom => headroom;

    public bool Fits(float radius, float height, float space) => radius <= Mathf.Min(room, space) && height <= headroom;

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = place == FoodPlace.Fridge ? new Color(0.4f, 0.8f, 1f) : new Color(1f, 0.75f, 0.3f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.up * headroom * 0.5f, new Vector3(room * 2f, headroom, room * 2f));
        Gizmos.DrawLine(Vector3.zero, Vector3.back * room);
    }
}
