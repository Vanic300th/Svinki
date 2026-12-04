using UnityEngine;

[DisallowMultipleComponent]
public sealed class HousePepper : MonoBehaviour
{
    [Tooltip("The tin itself. Hidden once a pig has taken it.")]
    [SerializeField] private GameObject model;
    [SerializeField] private Collider shape;

    private HouseExecutions registry;
    private bool shown = true;

    public int Index { get; private set; } = -1;
    public bool Available => registry != null && Index >= 0 && !registry.PepperTaken(Index);

    public void Bind(HouseExecutions owner, int index)
    {
        registry = owner;
        Index = index;
    }

    public static string Prompt(bool alreadyCarrying, bool russian)
    {
        if (alreadyCarrying) return russian ? "Перец уже в кармане" : "You already carry pepper";
        return russian ? "E — взять перец" : "E — take the pepper";
    }

    private void Update()
    {
        bool available = Available;
        if (shown == available) return;
        shown = available;
        if (model != null) model.SetActive(available);
        if (shape != null) shape.enabled = available;
    }
}
