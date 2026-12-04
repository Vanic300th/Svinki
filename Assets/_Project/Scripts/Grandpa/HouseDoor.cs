using UnityEngine;

[DisallowMultipleComponent]
public sealed class HouseDoor : MonoBehaviour
{
    [Tooltip("Leaves with the same number are one cupboard front: they open and shut together.")]
    [SerializeField, Min(0)] private int set;
    [Tooltip("How far the leaf turns on its hinge when it opens. The sign is the side it swings to.")]
    [SerializeField] private float openDegrees = 105f;
    [SerializeField] private Quaternion closedRotation = Quaternion.identity;
    [SerializeField] private bool startsOpen;
    [Tooltip("The hinge line in the leaf's own space. Cupboard doors turn on the upright axis, lids on a level one.")]
    [SerializeField] private Vector3 axis = Vector3.up;
    [Tooltip("Lifts like the lid of a chest and is named a lid in the prompt.")]
    [SerializeField] private bool lid;
    [Tooltip("A full-size house door: it swings on a spring, settles and is named a door in the prompt.")]
    [SerializeField] private bool heavy;

    public int Set => set;
    public bool StartsOpen => startsOpen;
    public bool Lid => lid;
    public bool Heavy => heavy;
    public Collider Shape { get; private set; }

    private void Awake() => Shape = GetComponent<Collider>();

    public void Turn(float share) => transform.localRotation = closedRotation * Quaternion.AngleAxis(openDegrees * share, axis);
}
