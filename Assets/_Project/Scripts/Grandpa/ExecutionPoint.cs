using TMPro;
using UnityEngine;

public enum ExecutionKind : byte { Stove = 0, Spit = 1, Table = 2, Rack = 3 }

[DisallowMultipleComponent, DefaultExecutionOrder(170)]
public sealed class ExecutionPoint : MonoBehaviour
{
    private const float DoorSeconds = 0.35f;
    private const float DoorHoldSeconds = 1.1f;
    private const float GrandpaDoorDistance = 1.6f;
    private const float GrandpaSearchInterval = 1f;

    [SerializeField] private ExecutionKind kind;
    [Tooltip("Where Grandpa stands to put a pig in. He faces the way the point looks.")]
    [SerializeField] private Transform stand;
    [Tooltip("Where each captive is held. The pig's body takes the position, rotation and scale of its slot.")]
    [SerializeField] private Transform[] slots = new Transform[0];
    [Tooltip("Where a freed pig lands, one per slot.")]
    [SerializeField] private Transform[] exits = new Transform[0];
    [Tooltip("What a rescuer aims at, one per slot. Switched on only while a living pig is held there.")]
    [SerializeField] private Collider[] rescueZones = new Collider[0];
    [Tooltip("Timer above each slot.")]
    [SerializeField] private TMP_Text[] timers = new TMP_Text[0];
    [Tooltip("Shown while a pig is held here, such as the oven glow.")]
    [SerializeField] private GameObject[] shownWhileHeld = new GameObject[0];
    [Tooltip("A door that swings open for a moment whenever a pig is put in or taken out.")]
    [SerializeField] private Transform door;
    [SerializeField] private Vector3 doorOpenEuler = new Vector3(-95f, 0f, 0f);
    [SerializeField] private Color firstTimerColor = new Color(1f, 0.86f, 0.3f);
    [SerializeField] private Color secondTimerColor = new Color(1f, 0.36f, 0.3f);

    private PigCapture[] occupants = new PigCapture[0];
    private Quaternion doorClosed;
    private float doorShare, doorOpenUntil;
    private NetworkGrandpa grandpa;
    private float nextGrandpaSearch;
    private bool shown;

    public ExecutionKind Kind => kind;
    public int SlotCount => slots.Length;
    public Vector3 StandPosition => stand != null ? stand.position : transform.position;
    public Vector3 LookPosition => slots.Length > 0 && slots[0] != null ? slots[0].position : transform.position;
    public GrandpaAction PlaceAction => kind == ExecutionKind.Stove || kind == ExecutionKind.Spit
        ? GrandpaAction.ReleaseFire : GrandpaAction.ReleaseTable;

    public Transform Slot(int index) => index >= 0 && index < slots.Length ? slots[index] : null;

    public PigCapture Occupant(int index) => index >= 0 && index < occupants.Length ? occupants[index] : null;

    public Vector3 Exit(int index) => index >= 0 && index < exits.Length && exits[index] != null
        ? exits[index].position : StandPosition;

    public int FreeSlot()
    {
        for (int i = 0; i < occupants.Length; i++)
            if (occupants[i] == null && slots[i] != null) return i;
        return -1;
    }

    public int SlotOf(Collider zone)
    {
        if (zone == null) return -1;
        for (int i = 0; i < rescueZones.Length; i++)
            if (rescueZones[i] == zone) return i;
        return -1;
    }

    public int SlotAround(Vector3 point)
    {
        for (int i = 0; i < rescueZones.Length; i++)
            if (rescueZones[i] != null && rescueZones[i].enabled && rescueZones[i].bounds.Contains(point)) return i;
        return -1;
    }

    public Quaternion StandRotation => stand != null ? stand.rotation : transform.rotation;

    public void Hold(int index, PigCapture pig)
    {
        if (index < 0 || index >= occupants.Length) return;
        occupants[index] = pig;
        doorOpenUntil = Time.time + DoorHoldSeconds;
    }

    public void Leave(int index, PigCapture pig)
    {
        if (index < 0 || index >= occupants.Length || occupants[index] != pig) return;
        occupants[index] = null;
        doorOpenUntil = Time.time + DoorHoldSeconds;
    }

    public string HeldTitle(bool russian)
    {
        switch (kind)
        {
            case ExecutionKind.Stove: return russian ? "ТЫ В ПЕЧИ" : "YOU ARE IN THE OVEN";
            case ExecutionKind.Spit: return russian ? "ТЫ НА ВЕРТЕЛЕ" : "YOU ARE ON THE SPIT";
            case ExecutionKind.Table: return russian ? "ТЫ НА БЛЮДЕ" : "YOU ARE ON THE PLATTER";
            default: return russian ? "ТЫ НА ДЫБЕ" : "YOU ARE ON THE RACK";
        }
    }

    public string RescuePrompt(bool russian)
    {
        switch (kind)
        {
            case ExecutionKind.Stove: return russian ? "Держи E — открыть печь" : "Hold E — open the oven";
            case ExecutionKind.Spit: return russian ? "Держи E — снять с вертела" : "Hold E — take off the spit";
            case ExecutionKind.Table: return russian ? "Держи E — стащить с блюда" : "Hold E — pull off the platter";
            default: return russian ? "Держи E — развязать" : "Hold E — untie";
        }
    }

    private void Awake()
    {
        occupants = new PigCapture[slots.Length];
        if (door != null) doorClosed = door.localRotation;
        foreach (Collider zone in rescueZones)
            if (zone != null) zone.enabled = false;
        foreach (TMP_Text timer in timers)
            if (timer != null) timer.gameObject.SetActive(false);
        Show(false, true);
    }

    private void LateUpdate()
    {
        bool anyone = false;
        Camera view = Camera.main;
        for (int i = 0; i < occupants.Length; i++)
        {
            PigCapture pig = occupants[i];
            if (pig == null && !ReferenceEquals(pig, null)) occupants[i] = pig = null;
            bool captive = pig != null && pig.IsCaptive;
            anyone |= pig != null;
            if (i < rescueZones.Length && rescueZones[i] != null && rescueZones[i].enabled != captive)
                rescueZones[i].enabled = captive;
            if (i >= timers.Length || timers[i] == null) continue;
            TMP_Text timer = timers[i];
            bool shown = captive && !pig.Mine;
            if (timer.gameObject.activeSelf != shown) timer.gameObject.SetActive(shown);
            if (!shown) continue;
            int left = Mathf.CeilToInt(pig.Remaining);
            string text = left / 60 + ":" + (left % 60).ToString("00");
            if (timer.text != text) timer.text = text;
            timer.color = pig.Stage == CaptureStage.First ? firstTimerColor : secondTimerColor;
            if (view != null)
                timer.transform.rotation = Quaternion.LookRotation(timer.transform.position - view.transform.position, Vector3.up);
        }
        Show(anyone, false);
        SwingDoor();
    }

    private void Show(bool value, bool force)
    {
        if (shown == value && !force) return;
        shown = value;
        foreach (GameObject part in shownWhileHeld)
            if (part != null && part.activeSelf != value) part.SetActive(value);
    }

    private void SwingDoor()
    {
        if (door == null) return;
        if (grandpa == null && Time.unscaledTime >= nextGrandpaSearch)
        {
            nextGrandpaSearch = Time.unscaledTime + GrandpaSearchInterval;
            foreach (NetworkGrandpa candidate in FindObjectsByType<NetworkGrandpa>())
                if (candidate.gameObject.scene == gameObject.scene) { grandpa = candidate; break; }
        }
        if (grandpa != null && grandpa.State == GrandpaState.Release &&
            (grandpa.transform.position - StandPosition).sqrMagnitude < GrandpaDoorDistance * GrandpaDoorDistance)
            doorOpenUntil = Mathf.Max(doorOpenUntil, Time.time + 0.2f);
        float wanted = Time.time < doorOpenUntil ? 1f : 0f;
        if (Mathf.Approximately(doorShare, wanted)) return;
        doorShare = Mathf.MoveTowards(doorShare, wanted, Time.deltaTime / DoorSeconds);
        door.localRotation = doorClosed * Quaternion.Euler(doorOpenEuler * Mathf.SmoothStep(0f, 1f, doorShare));
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.4f, 0.3f, 1f);
        if (stand != null)
        {
            Gizmos.DrawWireSphere(stand.position, 0.3f);
            Gizmos.DrawLine(stand.position, stand.position + stand.forward * 0.8f);
        }
        foreach (Transform slot in slots)
            if (slot != null) Gizmos.DrawWireCube(slot.position, Vector3.one * 0.3f);
        Gizmos.color = new Color(0.3f, 0.9f, 0.5f, 1f);
        foreach (Transform exit in exits)
            if (exit != null) Gizmos.DrawWireSphere(exit.position, 0.2f);
    }
}
