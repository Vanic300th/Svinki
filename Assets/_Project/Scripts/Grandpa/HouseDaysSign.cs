using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class HouseDaysSign : MonoBehaviour
{
    public const string TensName = "Sign_Days_Digit_Tens";
    public const string OnesName = "Sign_Days_Digit_Ones";

    private const int Columns = 4;
    private const int BlankCell = 10;
    private const int TensCell = 10;
    private const int OnesCell = 0;
    private const float CellSize = 0.25f;
    private const int Largest = 99;

    private static readonly int BaseMapTiling = Shader.PropertyToID("_BaseMap_ST");
    private static readonly List<HouseDaysSign> signs = new List<HouseDaysSign>();
    private static int days;

    [Tooltip("The flip card that shows tens. It stays blank below ten.")]
    [SerializeField] private Renderer tens;
    [Tooltip("The flip card that shows ones.")]
    [SerializeField] private Renderer ones;

    private MaterialPropertyBlock block;

    public static int Days => days;

    public static void Show(int value)
    {
        days = Mathf.Clamp(value, 0, Largest);
        foreach (HouseDaysSign sign in signs)
            if (sign != null) sign.Refresh();
    }

    private void OnEnable()
    {
        if (!signs.Contains(this)) signs.Add(this);
        Refresh();
    }

    private void OnDisable() => signs.Remove(this);

    private void Refresh()
    {
        if (block == null) block = new MaterialPropertyBlock();
        Paint(tens, days >= 10 ? days / 10 : BlankCell, TensCell);
        Paint(ones, days % 10, OnesCell);
    }

    private void Paint(Renderer face, int cell, int authored)
    {
        if (face == null) return;
        var shift = new Vector4(1f, 1f, (cell % Columns - authored % Columns) * CellSize, -(cell / Columns - authored / Columns) * CellSize);
        face.GetPropertyBlock(block);
        block.SetVector(BaseMapTiling, shift);
        face.SetPropertyBlock(block);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        signs.Clear();
        days = 0;
    }
}
