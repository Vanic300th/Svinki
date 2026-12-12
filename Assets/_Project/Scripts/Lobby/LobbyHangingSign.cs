using System.Collections.Generic;
using TMPro;
using UnityEngine;

public sealed class LobbyHangingSign : MonoBehaviour
{
    private const float Depth = 0.08f;
    private const float Rim = 0.06f;
    private const float BoardPadX = 0.4f, BoardPadY = 0.2f, BoardMinWidth = 3.2f;
    private const float TagPadX = 0.25f, TagPadY = 0.1f, TagMinWidth = 2f;
    private const float TagDrop = 0.14f;
    private const float WallGap = 0.35f;
    private const float FallbackRope = 1.2f;
    private const float MaxRope = 6f;
    private const float LinkStep = 0.07f;
    private const float WoodTile = 1.6f;
    private const float Roll = -1.4f;
    private static readonly Color Cream = new Color(1f, 0.945f, 0.84f);
    private static readonly Color Burnt = new Color(0.29f, 0.17f, 0.08f);
    private static readonly Color Chalk = new Color(0.96f, 0.94f, 0.89f);
    private static readonly Color SlateGreen = new Color(0.17f, 0.22f, 0.19f);
    private static readonly Color DarkWood = new Color(0.36f, 0.23f, 0.12f);
    private static readonly Color Steel = new Color(0.55f, 0.56f, 0.58f);
    private static readonly Color WoodTint = new Color(0.92f, 0.8f, 0.66f);

    private Transform swing, parts;
    private TextMeshPro title, line;
    private Material wood, rim, metal, slate;
    private readonly List<GameObject> built = new List<GameObject>();
    private float rope, phase;
    private string shownTitle, shownLine;

    public void Build(TMP_Text source, TMP_FontAsset font, Material woodSource, Material rimSource, Material chainSource)
    {
        Transform anchor = source.transform;
        Vector3 front = -anchor.forward;
        Vector3 centre = anchor.position + front * WallGap;
        rope = FallbackRope;
        if (Physics.Raycast(centre, Vector3.up, out RaycastHit hit, MaxRope, ~0, QueryTriggerInteraction.Ignore)) rope = hit.distance;

        gameObject.layer = source.gameObject.layer;
        transform.SetPositionAndRotation(centre + Vector3.up * rope, anchor.rotation);
        transform.SetParent(anchor.parent, true);
        swing = Child("Swing", transform);
        parts = Child("Parts", swing);
        phase = Random.value * 10f;

        wood = Paint(woodSource, WoodTint, true);
        rim = Paint(rimSource, DarkWood, true);
        metal = Paint(chainSource, Steel, false);
        metal.color = Steel;
        slate = Paint(null, SlateGreen, false);

        TMP_FontAsset face = font != null ? font : source.font;
        title = Label("Title", face, 3.4f, Cream, Burnt, 0.22f);
        line = Label("Line", face, 1.7f, Chalk, new Color(0.05f, 0.07f, 0.06f), 0.12f);
        source.gameObject.SetActive(false);
    }

    public void Show(string titleText, string lineText)
    {
        if (titleText == shownTitle && lineText == shownLine) return;
        bool resize = titleText != shownTitle || Width(line, lineText) != Width(line, shownLine);
        shownTitle = titleText;
        shownLine = lineText;
        title.text = titleText;
        line.text = lineText;
        if (resize) Layout();
    }

    private void Update()
    {
        if (swing == null) return;
        float time = Time.time + phase;
        swing.localRotation = Quaternion.Euler(Mathf.Sin(time * 0.9f) * 0.6f, 0f, Roll + Mathf.Sin(time * 0.55f) * 0.35f);
    }

    private void Layout()
    {
        foreach (GameObject part in built) Destroy(part);
        built.Clear();

        Vector2 titleSize = title.GetPreferredValues(shownTitle);
        Vector2 lineSize = line.GetPreferredValues(shownLine);
        float boardWidth = Mathf.Max(BoardMinWidth, titleSize.x + BoardPadX * 2f);
        float boardHeight = titleSize.y + BoardPadY * 2f;
        float tagWidth = Mathf.Max(TagMinWidth, Mathf.Ceil((lineSize.x + TagPadX * 2f) * 4f) / 4f);
        float tagHeight = lineSize.y + TagPadY * 2f;

        float boardY = -Mathf.Max(rope, boardHeight * 0.5f + Rim + 0.2f);
        float boardTop = boardY + boardHeight * 0.5f + Rim;
        float boardBottom = boardY - boardHeight * 0.5f - Rim;
        float tagY = boardBottom - TagDrop - Rim - tagHeight * 0.5f;
        float tagTop = tagY + tagHeight * 0.5f + Rim;

        Panel("Board", boardWidth, boardHeight, boardY, wood, rim);
        Panel("Tag", tagWidth, tagHeight, tagY, slate, rim);
        Place(title, titleSize, boardY);
        Place(line, lineSize, tagY);

        float hang = Mathf.Min(boardWidth * 0.33f, 1.4f);
        float drop = Mathf.Min(tagWidth * 0.33f, hang);
        foreach (float side in new[] { -1f, 1f })
        {
            Chain(new Vector3(side * hang, 0f, 0f), new Vector3(side * hang, boardTop, 0f));
            Bolt(new Vector3(side * hang, boardTop - 0.04f, -Depth * 0.7f));
            Chain(new Vector3(side * drop, boardBottom, 0f), new Vector3(side * drop, tagTop, 0f));
            Bolt(new Vector3(side * drop, tagTop - 0.04f, -Depth * 0.7f));
        }
    }

    private void Panel(string name, float width, float height, float y, Material face, Material edge)
    {
        GameObject back = Block(name + " rim", PrimitiveType.Cube, edge);
        back.transform.localPosition = new Vector3(0f, y, 0f);
        back.transform.localScale = new Vector3(width + Rim * 2f, height + Rim * 2f, Depth);
        GameObject front = Block(name, PrimitiveType.Cube, face);
        front.transform.localPosition = new Vector3(0f, y, -Depth * 0.15f);
        front.transform.localScale = new Vector3(width, height, Depth);
        if (face == wood) wood.mainTextureScale = new Vector2(width / WoodTile, height / WoodTile);
    }

    private void Place(TextMeshPro label, Vector2 size, float y)
    {
        label.rectTransform.sizeDelta = size + new Vector2(0.1f, 0.05f);
        label.transform.localPosition = new Vector3(0f, y, -Depth * 0.7f - 0.01f);
    }

    private void Chain(Vector3 top, Vector3 bottom)
    {
        float length = Vector3.Distance(top, bottom);
        int links = Mathf.Max(1, Mathf.RoundToInt(length / LinkStep));
        for (int i = 0; i < links; i++)
        {
            GameObject link = Block("Link", PrimitiveType.Capsule, metal);
            link.transform.localPosition = Vector3.Lerp(top, bottom, (i + 0.5f) / links);
            link.transform.localRotation = Quaternion.Euler(0f, i % 2 == 0 ? 0f : 90f, 0f);
            link.transform.localScale = new Vector3(0.035f, length / links * 0.62f, 0.014f);
        }
    }

    private void Bolt(Vector3 position)
    {
        GameObject bolt = Block("Bolt", PrimitiveType.Sphere, metal);
        bolt.transform.localPosition = position;
        bolt.transform.localScale = Vector3.one * 0.07f;
    }

    private GameObject Block(string name, PrimitiveType shape, Material material)
    {
        GameObject block = GameObject.CreatePrimitive(shape);
        block.name = name;
        block.layer = gameObject.layer;
        Destroy(block.GetComponent<Collider>());
        block.transform.SetParent(parts, false);
        Renderer renderer = block.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        built.Add(block);
        return block;
    }

    private TextMeshPro Label(string name, TMP_FontAsset font, float size, Color color, Color outline, float outlineWidth)
    {
        Transform holder = Child(name, swing);
        TextMeshPro label = holder.gameObject.AddComponent<TextMeshPro>();
        label.font = font;
        label.fontSize = size;
        label.color = color;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.richText = true;
        label.outlineWidth = outlineWidth;
        label.outlineColor = outline;
        return label;
    }

    private Transform Child(string name, Transform parent)
    {
        var child = new GameObject(name).transform;
        child.gameObject.layer = gameObject.layer;
        child.SetParent(parent, false);
        return child;
    }

    private static Material Paint(Material source, Color fallback, bool keepTexture)
    {
        if (source != null)
        {
            var copy = new Material(source);
            if (keepTexture) copy.color = copy.color * fallback * 1.15f;
            return copy;
        }
        var made = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = fallback };
        if (made.HasProperty("_Smoothness")) made.SetFloat("_Smoothness", 0.25f);
        return made;
    }

    private static float Width(TextMeshPro label, string text) =>
        string.IsNullOrEmpty(text) ? -1f : Mathf.Ceil((label.GetPreferredValues(text).x + TagPadX * 2f) * 4f) / 4f;
}
