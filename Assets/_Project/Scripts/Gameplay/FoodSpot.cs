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
    GardenBed = 1 << 9,
    Workshop = 1 << 10,
    Bathroom = 1 << 11,
    Greenhouse = 1 << 12,
    Hall = 1 << 13,
    Butcher = 1 << 14,
    Boiler = 1 << 15,
    Stash = 1 << 16,
    Yard = 1 << 17,
    Orchard = 1 << 18
}

[DisallowMultipleComponent]
public sealed class FoodSpot : MonoBehaviour
{
    [SerializeField] private FoodPlace place = FoodPlace.Kitchen;
    [Tooltip("How far a dish may spread from the point before it touches something or hangs over an edge.")]
    [SerializeField, Min(0f)] private float room = 0.3f;
    [Tooltip("Free height above the surface.")]
    [SerializeField, Min(0f)] private float headroom = 0.5f;
    [Tooltip("Grandpa snacks here: his half-eaten dishes are left on such spots when a level starts.")]
    [SerializeField] private bool grandpas;
    [Tooltip("The room the spot belongs to. Every room gets at least one dish when one fits there.")]
    [SerializeField] private string area = "";
    [Tooltip("Height of the surface above the floor a pig reaches it from.")]
    [SerializeField, Min(0f)] private float height;

    public FoodPlace Place => place;
    public float Room => room;
    public float Headroom => headroom;
    public bool Grandpas => grandpas;
    public string Area => string.IsNullOrEmpty(area) ? place.ToString() : area;
    public float Height => height;

    public bool Fits(float radius, float height) => radius <= room && height <= headroom;

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = place == FoodPlace.Fridge ? new Color(0.4f, 0.8f, 1f) : grandpas ? new Color(0.85f, 0.45f, 1f) : new Color(1f, 0.75f, 0.3f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.up * headroom * 0.5f, new Vector3(room * 2f, headroom, room * 2f));
        Gizmos.DrawLine(Vector3.zero, Vector3.back * room);
    }
}
