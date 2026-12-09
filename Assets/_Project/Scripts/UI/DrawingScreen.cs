using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class DrawingScreen : MonoBehaviour
{
    [Header("Board")]
    [SerializeField, Tooltip("Picture of the board. Strokes are drawn inside it.")] private RawImage canvas;

    [Header("Tools")]
    [SerializeField] private Button pen;
    [SerializeField, Tooltip("Lit look of the pen while it is the chosen tool.")] private ProjectSvinChoice penLook;
    [SerializeField] private Button eraser;
    [SerializeField, Tooltip("Lit look of the eraser while it is the chosen tool.")] private ProjectSvinChoice eraserLook;
    [SerializeField, Tooltip("Clears the whole board for everyone.")] private Button clear;
    [SerializeField, Tooltip("Tells guests that only the host clears the board.")] private GameObject hostOnly;
    [SerializeField, Tooltip("How many strokes are on the board.")] private TMP_Text strokes;

    [Header("Footer")]
    [SerializeField] private Button back;

    public event Action Back;
    public event Action Pen;
    public event Action Eraser;
    public event Action Clear;

    private bool wired;
    private int shownStrokes = -1;

    public RectTransform Area => canvas.rectTransform;

    private void Wire()
    {
        if (wired) return;
        wired = true;
        pen.onClick.AddListener(() => Pen?.Invoke());
        eraser.onClick.AddListener(() => Eraser?.Invoke());
        clear.onClick.AddListener(() => Clear?.Invoke());
        back.onClick.AddListener(() => Back?.Invoke());
    }

    public void Open(Texture board, bool canClear)
    {
        Wire();
        canvas.texture = board;
        ScreenView.Enable(clear, canClear);
        ScreenView.Show(hostOnly, !canClear);
        shownStrokes = -1;
        ShowTool(false);
    }

    public void ShowTool(bool erasing)
    {
        if (penLook.Selected == erasing) penLook.Select(!erasing);
        if (eraserLook.Selected != erasing) eraserLook.Select(erasing);
    }

    public void ShowStrokes(int count)
    {
        if (count == shownStrokes) return;
        shownStrokes = count;
        GameLanguage.Set(strokes, "Strokes on the board: " + count);
    }
}
