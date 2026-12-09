using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class SessionCodeTiles : MonoBehaviour
{
    [SerializeField, Tooltip("One label for each character of the code, left to right. The parent of a label is its tile; spare tiles hide when the code is shorter.")]
    private TMP_Text[] letters;

    [Header("Hop after copying")]
    [SerializeField, Tooltip("How high each tile jumps, in canvas pixels.")] private float hopHeight = 7;
    [SerializeField, Min(.05f), Tooltip("How long one tile jumps, in seconds.")] private float hopSeconds = .5f;
    [SerializeField, Min(0), Tooltip("Delay between neighbouring tiles, in seconds, so the jump runs along the code.")] private float hopStagger = .04f;
    [SerializeField, Tooltip("Jump height over the jump time, both from 0 to 1. A dip below 0 makes the tile settle with a little bounce.")]
    private AnimationCurve hopShape = new AnimationCurve(new Keyframe(0, 0, 0, 5), new Keyframe(.4f, 1), new Keyframe(.72f, -.16f), new Keyframe(1, 0));

    private string shown;
    private RectTransform[][] tileParts;
    private Vector2[][] restingPlaces;
    private float hopStart = -1;

    public void Show(string code)
    {
        code ??= "";
        if (shown == code) return;
        shown = code;
        for (int i = 0; i < letters.Length; i++)
        {
            bool used = i < code.Length;
            GameObject tile = letters[i].transform.parent.gameObject;
            if (tile.activeSelf != used) tile.SetActive(used);
            if (used) letters[i].text = code[i].ToString();
        }
    }

    public void Hop()
    {
        RememberRestingPlaces();
        hopStart = Time.unscaledTime;
    }

    private void Update()
    {
        if (hopStart < 0) return;
        float elapsed = Time.unscaledTime - hopStart;
        bool finished = elapsed >= hopSeconds + hopStagger * (letters.Length - 1);
        for (int i = 0; i < letters.Length; i++)
        {
            float progress = Mathf.Clamp01((elapsed - hopStagger * i) / hopSeconds);
            Lift(i, finished ? 0 : hopShape.Evaluate(progress) * hopHeight);
        }
        if (finished) hopStart = -1;
    }

    private void OnDisable()
    {
        if (hopStart < 0) return;
        hopStart = -1;
        for (int i = 0; i < letters.Length; i++) Lift(i, 0);
    }

    private void RememberRestingPlaces()
    {
        if (tileParts != null) return;
        tileParts = new RectTransform[letters.Length][];
        restingPlaces = new Vector2[letters.Length][];
        for (int i = 0; i < letters.Length; i++)
        {
            Transform tile = letters[i].transform.parent;
            tileParts[i] = new RectTransform[tile.childCount];
            restingPlaces[i] = new Vector2[tile.childCount];
            for (int part = 0; part < tile.childCount; part++)
            {
                tileParts[i][part] = tile.GetChild(part) as RectTransform;
                if (tileParts[i][part] != null) restingPlaces[i][part] = tileParts[i][part].anchoredPosition;
            }
        }
    }

    private void Lift(int tile, float height)
    {
        RectTransform[] parts = tileParts[tile];
        for (int part = 0; part < parts.Length; part++)
            if (parts[part] != null) parts[part].anchoredPosition = restingPlaces[tile][part] + Vector2.up * height;
    }
}
