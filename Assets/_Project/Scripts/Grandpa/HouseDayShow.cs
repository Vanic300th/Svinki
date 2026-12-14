using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class HouseDayShow : MonoBehaviour
{
    private const float LookupSeconds = 0.25f;
    private const int ReelCards = 30;
    private const int ReelTarget = 25;
    private const float CardWidth = 180f;
    private const float CardHeight = 214f;
    private const float CardGap = 18f;
    private const float SpinSeconds = 3.8f;
    private const float SettleSeconds = 0.3f;
    private const float PunchSeconds = 0.35f;
    private const float FadeSeconds = 0.3f;
    private const float HoldSeconds = 3.8f;
    private const float FlySeconds = 0.55f;
    private const float ReelHeight = 150f;
    private const int SortingOrder = 40;
    private static readonly Vector2 ReelSize = new Vector2(1000f, 300f);
    private static readonly Vector2 DetailSize = new Vector2(640f, 330f);
    private static readonly Vector2 BadgeSize = new Vector2(330f, 74f);
    private static readonly Vector2 BadgeSpot = new Vector2(44f, -324f);
    private static readonly Color BoxColor = new Color(0.62f, 0.45f, 0.28f);
    private static readonly Color TapeColor = new Color(0.86f, 0.76f, 0.55f);

    private sealed class ReelCard
    {
        public RectTransform Rect;
        public CanvasGroup Group;
    }

    private sealed class PropLook
    {
        public HousePropKind Kind;
        public Transform Root;
        public Transform Bar;
        public bool Sprung;
    }

    private const float TrapScale = 1.6f;
    private const float PropFollow = 8f;
    private static readonly Color WoodColor = new Color(0.72f, 0.52f, 0.3f);
    private static readonly Color MetalColor = new Color(0.62f, 0.64f, 0.66f);
    private static readonly Color CheeseColor = new Color(1f, 0.82f, 0.25f);
    private static readonly Color WaterColor = new Color(0.45f, 0.62f, 0.75f);
    private static readonly Color SignColor = new Color(1f, 0.85f, 0.1f);

    private const string ArtFolder = "GrandpaDays/HouseDay_";
    private const string TitleFontName = "Lobster";
    private const string HeaderFontName = "Rubik-Black";
    private const string BodyFontName = "Rubik-Bold";

    private readonly Dictionary<HouseDay, Texture2D> arts = new Dictionary<HouseDay, Texture2D>();
    private readonly List<PropLook> looks = new List<PropLook>();
    private Material wood, metal, cheese, water, signPaint;
    private Shader lit;
    private AudioClip snap;
    private readonly List<ReelCard> cards = new List<ReelCard>();
    private readonly List<Object> made = new List<Object>();
    private HouseRound round;
    private bool cleaned, revealed, signed;
    private float nextLookup;
    private RectTransform screen;
    private readonly List<GameObject> badges = new List<GameObject>();
    private AudioSource speaker;
    private AudioClip tick, ding;
    private enum Face { Header, Title, Body }

    private TMP_FontAsset font, titleFont, headerFont, bodyFont;
    private Material titleLook;
    private Color panel = new Color(0.24f, 0.15f, 0.2f);
    private Color backdrop = new Color(0.14f, 0.1f, 0.13f);
    private Color heading = Color.white;
    private Color muted = new Color(0.79f, 0.62f, 0.68f);
    private Color gold = new Color(1f, 0.82f, 0.35f);

    private void Update()
    {
        if (round == null)
        {
            if (Time.unscaledTime < nextLookup) return;
            nextLookup = Time.unscaledTime + LookupSeconds;
            round = HouseRound.ForScene(gameObject.scene);
            if (round == null) return;
        }
        HouseDay day = round.Day;
        if (day == HouseDay.None) return;
        if (!signed)
        {
            signed = true;
            HouseDaysSign.Show(round.DaysPassed);
        }
        if (!cleaned && round.Has(HouseDay.Cleaning))
        {
            cleaned = true;
            Clean(round.DaySeed);
        }
        ShowProps();
        if (!revealed && round.Running && LocalPig() != null)
        {
            revealed = true;
            var days = new List<HouseDay> { day };
            if (round.Day2 != HouseDay.None) days.Add(round.Day2);
            StartCoroutine(Reveal(days, round.DayRoom));
        }
        bool on = !GrandpaRoundHud.ResultsShown;
        foreach (GameObject shown in badges)
            if (shown != null && shown.activeSelf != on) shown.SetActive(on);
    }

    private void OnDestroy()
    {
        foreach (Object thing in made)
            if (thing != null) Destroy(thing);
        made.Clear();
    }

    private void Clean(int seed)
    {
        var open = new List<HidingSpot>();
        foreach (HidingSpot spot in HidingSpot.All)
            if (spot != null && spot.gameObject.scene == gameObject.scene && Closable(spot)) open.Add(spot);
        open.Sort(Order);
        var random = new System.Random(seed);
        for (int i = open.Count - 1; i > 0; i--)
        {
            int other = random.Next(i + 1);
            (open[i], open[other]) = (open[other], open[i]);
        }
        int count = Mathf.RoundToInt(open.Count * HouseDays.CleaningShare);
        if (count <= 0) return;
        Material box = Paint(BoxColor, 0.1f);
        Material tape = Paint(TapeColor, 0.35f);
        var root = new GameObject("Cleaning boxes");
        root.transform.SetParent(transform, false);
        for (int i = 0; i < count; i++)
        {
            Stack(open[i], root.transform, box, tape);
            open[i].gameObject.SetActive(false);
        }
    }

    private bool Closable(HidingSpot spot)
    {
        Vector3 size = spot.Size;
        if (size.x < HouseDays.CleaningSmallest || size.y < HouseDays.CleaningSmallest || size.z < HouseDays.CleaningSmallest) return false;
        if (size.x > HouseDays.CleaningLargest || size.y > HouseDays.CleaningLargest || size.z > HouseDays.CleaningLargest) return false;
        int spawns = HouseLayout.PigSpawnCount(gameObject.scene);
        for (int slot = 0; slot < spawns; slot++)
        {
            Vector3 spawn = HouseLayout.PigSpawn(gameObject.scene, slot);
            if ((spawn - spot.Center).sqrMagnitude < HouseDays.CleaningSpawnClearance * HouseDays.CleaningSpawnClearance) return false;
        }
        return true;
    }

    private static int Order(HidingSpot a, HidingSpot b)
    {
        Vector3 first = a.Center, second = b.Center;
        int compare = Mathf.RoundToInt(first.x * 100f).CompareTo(Mathf.RoundToInt(second.x * 100f));
        if (compare != 0) return compare;
        compare = Mathf.RoundToInt(first.z * 100f).CompareTo(Mathf.RoundToInt(second.z * 100f));
        if (compare != 0) return compare;
        return Mathf.RoundToInt(first.y * 100f).CompareTo(Mathf.RoundToInt(second.y * 100f));
    }

    private void Stack(HidingSpot spot, Transform parent, Material box, Material tape)
    {
        Vector3 size = spot.Size;
        Quaternion turn = spot.transform.rotation;
        Vector3 up = turn * Vector3.up;
        var inner = new Vector3(size.x * 0.9f, Mathf.Max(0.2f, size.y * 0.88f), size.z * 0.9f);
        Vector3 bottom = spot.Center - up * (size.y * 0.5f);
        GameObject crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        crate.name = "Box " + spot.name;
        crate.transform.SetParent(parent, false);
        crate.transform.SetPositionAndRotation(bottom + up * (inner.y * 0.5f), turn);
        crate.transform.localScale = inner;
        crate.GetComponent<Renderer>().sharedMaterial = box;
        GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
        strip.name = "Tape";
        Destroy(strip.GetComponent<Collider>());
        strip.transform.SetParent(parent, false);
        strip.transform.SetPositionAndRotation(bottom + up * (inner.y + 0.005f), turn);
        strip.transform.localScale = new Vector3(inner.x * 1.02f, 0.02f, Mathf.Min(0.14f, inner.z * 0.3f));
        strip.GetComponent<Renderer>().sharedMaterial = tape;
    }

    private Material Paint(Color color, float smoothness)
    {
        if (lit == null)
        {
            foreach (MeshRenderer look in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                Material material = look != null && look.gameObject.scene == gameObject.scene ? look.sharedMaterial : null;
                if (material == null || material.shader == null || !material.HasProperty("_BaseColor")) continue;
                if (material.shader.name.EndsWith("/Lit")) { lit = material.shader; break; }
            }
            if (lit == null) lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
        }
        var paint = new Material(lit) { name = "Grandpa's day " + color };
        if (paint.HasProperty("_BaseColor")) paint.SetColor("_BaseColor", color);
        if (paint.HasProperty("_Color")) paint.SetColor("_Color", color);
        if (paint.HasProperty("_Smoothness")) paint.SetFloat("_Smoothness", smoothness);
        made.Add(paint);
        return paint;
    }

    private void ShowProps()
    {
        int count = round.PropCount;
        for (int i = 0; i < count; i++)
        {
            HouseProp prop = round.Prop(i);
            while (looks.Count <= i) looks.Add(null);
            PropLook look = looks[i];
            if (prop.Kind == HousePropKind.None)
            {
                Drop(i);
                continue;
            }
            if (look == null || look.Kind != prop.Kind)
            {
                Drop(i);
                look = looks[i] = prop.Kind == HousePropKind.Wet ? Puddle(prop) : Mousetrap(prop);
                look.Root.position = prop.Position;
            }
            Quaternion facing = Quaternion.Euler(0f, prop.Yaw, 0f);
            look.Root.position = Vector3.MoveTowards(look.Root.position, prop.Position, PropFollow * Time.deltaTime);
            look.Root.rotation = Quaternion.RotateTowards(look.Root.rotation, facing, 720f * Time.deltaTime);
            if (prop.Kind != HousePropKind.Mousetrap || prop.Sprung == look.Sprung) continue;
            look.Sprung = prop.Sprung;
            if (prop.Sprung) AudioSource.PlayClipAtPoint(Snap(), prop.Position, 1f);
            look.Bar.localPosition = new Vector3((prop.Sprung ? 0.09f : -0.09f) * TrapScale, 0.025f * TrapScale, 0f);
        }
        for (int i = count; i < looks.Count; i++) Drop(i);
    }

    private void Drop(int index)
    {
        if (index >= looks.Count || looks[index] == null) return;
        if (looks[index].Root != null) Destroy(looks[index].Root.gameObject);
        looks[index] = null;
    }

    private PropLook Puddle(HouseProp prop)
    {
        if (water == null) water = Paint(WaterColor, 0.95f);
        var root = new GameObject("Wet floor").transform;
        root.SetParent(transform, false);
        float width = HouseDays.WetRadius * prop.Size * 2f;
        Piece(PrimitiveType.Cylinder, root, new Vector3(0f, 0.006f, 0f), Quaternion.identity, new Vector3(width, 0.004f, width), water);
        if (prop.Turn == 0)
        {
            if (signPaint == null) signPaint = Paint(SignColor, 0.3f);
            var sign = new GameObject("Wet floor sign").transform;
            sign.SetParent(root, false);
            sign.localPosition = new Vector3(width * 0.5f + 0.4f, 0f, 0f);
            Piece(PrimitiveType.Cube, sign, new Vector3(0f, 0.29f, 0.07f), Quaternion.Euler(-14f, 0f, 0f), new Vector3(0.42f, 0.6f, 0.02f), signPaint);
            Piece(PrimitiveType.Cube, sign, new Vector3(0f, 0.29f, -0.07f), Quaternion.Euler(14f, 0f, 0f), new Vector3(0.42f, 0.6f, 0.02f), signPaint);
        }
        return new PropLook { Kind = HousePropKind.Wet, Root = root };
    }

    private PropLook Mousetrap(HouseProp prop)
    {
        if (wood == null) wood = Paint(WoodColor, 0.2f);
        if (metal == null) metal = Paint(MetalColor, 0.8f);
        if (cheese == null) cheese = Paint(CheeseColor, 0.3f);
        var root = new GameObject("Mousetrap").transform;
        root.SetParent(transform, false);
        Piece(PrimitiveType.Cube, root, new Vector3(0f, 0.01f, 0f) * TrapScale, Quaternion.identity, new Vector3(0.22f, 0.02f, 0.11f) * TrapScale, wood);
        Piece(PrimitiveType.Cube, root, new Vector3(0.06f, 0.035f, 0f) * TrapScale, Quaternion.identity, new Vector3(0.04f, 0.03f, 0.04f) * TrapScale, cheese);
        Transform bar = Piece(PrimitiveType.Cube, root, new Vector3(-0.09f, 0.025f, 0f) * TrapScale, Quaternion.identity,
            new Vector3(0.015f, 0.015f, 0.1f) * TrapScale, metal);
        return new PropLook { Kind = HousePropKind.Mousetrap, Root = root, Bar = bar };
    }

    private static Transform Piece(PrimitiveType shape, Transform parent, Vector3 position, Quaternion turn, Vector3 scale, Material paint)
    {
        GameObject piece = GameObject.CreatePrimitive(shape);
        Destroy(piece.GetComponent<Collider>());
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = position;
        piece.transform.localRotation = turn;
        piece.transform.localScale = scale;
        piece.GetComponent<Renderer>().sharedMaterial = paint;
        return piece.transform;
    }

    private AudioClip Snap()
    {
        if (snap != null) return snap;
        int rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
        int length = Mathf.RoundToInt(rate * 0.25f);
        var samples = new float[length];
        var noise = new System.Random(7);
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)rate;
            float crack = ((float)noise.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 60f);
            float thump = Mathf.Sin(2f * Mathf.PI * 180f * t) * Mathf.Exp(-t * 25f);
            samples[i] = (crack * 0.8f + thump * 0.5f) * 0.8f;
        }
        snap = AudioClip.Create("Mousetrap snap", length, 1, rate, false);
        snap.SetData(samples, 0);
        made.Add(snap);
        return snap;
    }

    private IEnumerator Reveal(List<HouseDay> days, string room)
    {
        bool russian = GameLanguage.Code == "ru";
        Prepare();
        var random = new System.Random(round != null ? round.DaySeed : 1);
        for (int k = 0; k < days.Count; k++)
        {
            string header = russian ? "ОСОБЕННОСТЬ ДНЯ" : "TODAY AT GRANDPA'S";
            if (days.Count > 1) header = (russian ? "ДВОЙНОЙ ДЕНЬ  " : "DOUBLE DAY  ") + (k + 1) + "/" + days.Count;
            yield return Spin(days[k], k > 0 ? days[k - 1] : HouseDay.None, header, random, k > 0 ? SpinSeconds * 0.7f : SpinSeconds);
        }

        var details = new List<RectTransform>();
        var groups = new List<CanvasGroup>();
        float gap = 40f;
        float scale = days.Count > 1 ? 0.9f : 1f;
        float width = DetailSize.x * scale;
        for (int k = 0; k < days.Count; k++)
        {
            RectTransform detail = Card(screen, days[k], DetailSize, HouseDays.Hint(days[k], room, russian), russian);
            float x = (k - (days.Count - 1) * 0.5f) * (width + gap);
            detail.anchoredPosition = new Vector2(x, ReelHeight);
            details.Add(detail);
            groups.Add(detail.gameObject.AddComponent<CanvasGroup>());
        }
        TextMeshProUGUI caption = Label(screen, days.Count > 1 ? (russian ? "СЕГОДНЯ У ДЕДА ДВОЙНОЙ ДЕНЬ" : "A DOUBLE DAY AT GRANDPA'S")
                : (russian ? "СЕГОДНЯ У ДЕДА" : "TODAY AT GRANDPA'S"),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, 18f, 28f, gold, Face.Header);
        caption.rectTransform.sizeDelta = new Vector2(1200f, 44f);
        caption.rectTransform.anchoredPosition = new Vector2(0f, ReelHeight + DetailSize.y * scale * 0.5f + 30f);
        var captionGroup = caption.gameObject.AddComponent<CanvasGroup>();
        float time = 0f;
        while (time < FadeSeconds)
        {
            time += Time.unscaledDeltaTime;
            float share = Mathf.Clamp01(time / FadeSeconds);
            for (int k = 0; k < details.Count; k++)
            {
                groups[k].alpha = share;
                details[k].localScale = Vector3.one * scale * Mathf.LerpUnclamped(0.6f, 1f, BackOut(share));
            }
            captionGroup.alpha = share;
            yield return null;
        }

        yield return Wait(HoldSeconds + (days.Count > 1 ? 1.5f : 0f));

        var smalls = new List<CanvasGroup>();
        var starts = new List<Vector3>();
        var ends = new List<Vector3>();
        for (int k = 0; k < days.Count; k++)
        {
            RectTransform small = Badge(days[k], russian, k);
            var badgeGroup = small.gameObject.AddComponent<CanvasGroup>();
            badgeGroup.alpha = 0f;
            smalls.Add(badgeGroup);
            starts.Add(details[k].position);
            ends.Add(small.TransformPoint(small.rect.center));
        }
        float shrink = BadgeSize.x / DetailSize.x;
        time = 0f;
        while (time < FlySeconds)
        {
            time += Time.unscaledDeltaTime;
            float share = Mathf.SmoothStep(0f, 1f, time / FlySeconds);
            for (int k = 0; k < details.Count; k++)
            {
                details[k].position = Vector3.Lerp(starts[k], ends[k], share);
                details[k].localScale = Vector3.one * Mathf.Lerp(scale, shrink, share);
                groups[k].alpha = 1f - Mathf.Clamp01((share - 0.6f) / 0.4f);
                smalls[k].alpha = Mathf.Clamp01((share - 0.5f) / 0.5f);
            }
            captionGroup.alpha = 1f - share;
            yield return null;
        }
        foreach (CanvasGroup small in smalls) small.alpha = 1f;
        foreach (RectTransform detail in details) Destroy(detail.gameObject);
        Destroy(caption.gameObject);
    }

    private IEnumerator Spin(HouseDay day, HouseDay avoid, string header, System.Random random, float seconds)
    {
        bool russian = GameLanguage.Code == "ru";
        RectTransform reel = Rect("Reel", screen, ReelSize);
        reel.anchoredPosition = new Vector2(0f, ReelHeight);
        var reelGroup = reel.gameObject.AddComponent<CanvasGroup>();
        Fill(reel, new Color(backdrop.r, backdrop.g, backdrop.b, 0.9f));
        Border(reel, gold, 4f);
        Label(reel, header, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -46f), new Vector2(0f, -6f), 18f, 26f, gold, Face.Header);

        RectTransform window = Rect("Window", reel, Vector2.zero);
        window.anchorMin = Vector2.zero;
        window.anchorMax = Vector2.one;
        window.offsetMin = new Vector2(14f, 18f);
        window.offsetMax = new Vector2(-14f, -52f);
        window.gameObject.AddComponent<RectMask2D>();

        RectTransform strip = Rect("Strip", window, Vector2.zero);
        float step = CardWidth + CardGap;
        cards.Clear();
        HouseDay previous = HouseDay.None;
        for (int i = 0; i < ReelCards; i++)
        {
            HouseDay shown = i == ReelTarget ? day : Other(random, previous, i == ReelTarget - 1 || i == ReelTarget + 1 ? day : avoid);
            previous = shown;
            RectTransform card = Card(strip, shown, new Vector2(CardWidth, CardHeight), null, russian);
            card.anchoredPosition = new Vector2(i * step, 0f);
            cards.Add(new ReelCard { Rect = card, Group = card.gameObject.AddComponent<CanvasGroup>() });
        }

        RectTransform upper = Pointer(reel, true);
        RectTransform lower = Pointer(reel, false);

        float from = step * 2.5f;
        float to = -ReelTarget * step + (float)(random.NextDouble() - 0.5) * CardWidth * 0.6f;
        float rest = -ReelTarget * step;
        int passed = int.MinValue;
        float time = 0f;
        while (time < seconds)
        {
            time += Time.unscaledDeltaTime;
            float share = Mathf.Clamp01(time / seconds);
            float x = Mathf.Lerp(from, to, 1f - Mathf.Pow(1f - share, 4f));
            Slide(strip, x, step);
            int index = Mathf.RoundToInt(-x / step);
            if (index != passed)
            {
                if (passed != int.MinValue) Play(Tick(), 0.9f + 0.2f * share);
                passed = index;
                upper.localScale = lower.localScale = Vector3.one * 1.35f;
            }
            upper.localScale = lower.localScale = Vector3.Lerp(upper.localScale, Vector3.one, Time.unscaledDeltaTime * 14f);
            yield return null;
        }
        time = 0f;
        while (time < SettleSeconds)
        {
            time += Time.unscaledDeltaTime;
            Slide(strip, Mathf.Lerp(to, rest, Mathf.SmoothStep(0f, 1f, time / SettleSeconds)), step);
            yield return null;
        }
        Slide(strip, rest, step);
        Play(Ding(), 1f);

        ReelCard chosen = cards[ReelTarget];
        time = 0f;
        while (time < PunchSeconds)
        {
            time += Time.unscaledDeltaTime;
            float share = Mathf.Clamp01(time / PunchSeconds);
            chosen.Rect.localScale = Vector3.one * (1.08f + Mathf.Sin(share * Mathf.PI) * 0.16f);
            for (int i = 0; i < cards.Count; i++)
                if (i != ReelTarget) cards[i].Group.alpha = Mathf.Lerp(1f, 0.25f, share);
            yield return null;
        }
        yield return Wait(0.35f);
        time = 0f;
        while (time < FadeSeconds)
        {
            time += Time.unscaledDeltaTime;
            reelGroup.alpha = 1f - Mathf.Clamp01(time / FadeSeconds);
            yield return null;
        }
        Destroy(reel.gameObject);
        cards.Clear();
    }

    private static float BackOut(float share)
    {
        const float overshoot = 1.7f;
        float t = share - 1f;
        return 1f + t * t * ((overshoot + 1f) * t + overshoot);
    }

    private static IEnumerator Wait(float seconds)
    {
        float until = Time.unscaledTime + seconds;
        while (Time.unscaledTime < until) yield return null;
    }

    private void Slide(RectTransform strip, float x, float step)
    {
        strip.anchoredPosition = new Vector2(x, 0f);
        foreach (ReelCard card in cards)
        {
            float away = Mathf.Abs(card.Rect.anchoredPosition.x + x) / step;
            card.Rect.localScale = Vector3.one * (1f + 0.08f * Mathf.Clamp01(1f - away));
        }
    }

    private static HouseDay Other(System.Random random, HouseDay previous, HouseDay avoid)
    {
        HouseDay[] all = HouseDays.All;
        for (int tries = 0; tries < 8; tries++)
        {
            HouseDay pick = all[random.Next(all.Length)];
            if (pick != previous && pick != avoid) return pick;
        }
        return all[random.Next(all.Length)];
    }

    private void Prepare()
    {
        if (screen != null) return;
        ProjectSvinTheme theme = ProjectSvinTheme.Current;
        if (theme != null)
        {
            panel = theme.panel;
            backdrop = theme.background;
            heading = theme.heading;
            muted = theme.muted;
            gold = theme.gold;
        }
        font = GameLanguage.Font;
        if (font == null && theme != null) font = theme.FontFor(ProjectSvinFontRole.Heading);
        foreach (TMP_Text sample in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            TMP_FontAsset type = sample != null ? sample.font : null;
            if (type == null) continue;
            if (titleFont == null && type.name.StartsWith(TitleFontName))
            {
                titleFont = type;
                titleLook = sample.fontSharedMaterial;
            }
            if (headerFont == null && type.name.StartsWith(HeaderFontName)) headerFont = type;
            if (bodyFont == null && type.name.StartsWith(BodyFontName)) bodyFont = type;
        }

        var holder = new GameObject("Grandpa's day UI", typeof(RectTransform));
        holder.transform.SetParent(transform, false);
        var canvas = holder.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        var scaler = holder.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        screen = (RectTransform)holder.transform;

        speaker = holder.AddComponent<AudioSource>();
        speaker.playOnAwake = false;
        speaker.spatialBlend = 0f;
        speaker.volume = 0.35f;
    }

    private RectTransform Card(RectTransform parent, HouseDay day, Vector2 size, string hint, bool russian)
    {
        Color tone = HouseDays.Tone(day);
        RectTransform card = Rect("Card " + day, parent, size);
        Fill(card, tone);
        RectTransform inner = Rect("Inner", card, Vector2.zero);
        inner.anchorMin = Vector2.zero;
        inner.anchorMax = Vector2.one;
        inner.offsetMin = new Vector2(8f, 8f);
        inner.offsetMax = new Vector2(-8f, -8f);
        Fill(inner, new Color(panel.r, panel.g, panel.b, 1f));
        if (hint == null)
        {
            Picture(inner, day, new Vector2(0f, 0.3f), Vector2.one, Vector2.zero, Vector2.zero);
            Label(inner, HouseDays.Title(day, russian), Vector2.zero, new Vector2(1f, 0.3f), new Vector2(8f, 4f), new Vector2(-8f, -2f),
                16f, 30f, heading, Face.Title);
            return card;
        }
        float side = size.y - 16f;
        Picture(inner, day, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(side, 0f));
        Label(inner, HouseDays.Title(day, russian), new Vector2(0f, 0.62f), Vector2.one, new Vector2(side + 20f, 0f), new Vector2(-20f, -12f),
            28f, 52f, tone, Face.Title);
        Label(inner, hint, Vector2.zero, new Vector2(1f, 0.62f), new Vector2(side + 20f, 16f), new Vector2(-20f, 0f), 18f, 28f, heading, Face.Body);
        return card;
    }

    private RectTransform Badge(HouseDay day, bool russian, int row)
    {
        Color tone = HouseDays.Tone(day);
        RectTransform plate = Rect("Day badge", screen, BadgeSize);
        plate.anchorMin = plate.anchorMax = new Vector2(0f, 1f);
        plate.pivot = new Vector2(0f, 1f);
        plate.anchoredPosition = BadgeSpot + new Vector2(0f, -row * (BadgeSize.y + 10f));
        Fill(plate, new Color(panel.r, panel.g, panel.b, 0.92f));
        Border(plate, tone, 3f);
        RectTransform tile = Rect("Tile", plate, new Vector2(BadgeSize.y, BadgeSize.y));
        tile.anchorMin = tile.anchorMax = new Vector2(0f, 0.5f);
        tile.pivot = new Vector2(0f, 0.5f);
        tile.anchoredPosition = Vector2.zero;
        Fill(tile, tone);
        Picture(tile, day, Vector2.zero, Vector2.one, new Vector2(3f, 3f), new Vector2(-3f, -3f));
        Label(plate, russian ? "ОСОБЕННОСТЬ ДНЯ" : "TODAY", new Vector2(0f, 0.55f), Vector2.one, new Vector2(BadgeSize.y + 12f, 0f), new Vector2(-10f, -6f),
            11f, 16f, muted, Face.Header).alignment = TextAlignmentOptions.BottomLeft;
        Label(plate, HouseDays.Title(day, russian), Vector2.zero, new Vector2(1f, 0.58f), new Vector2(BadgeSize.y + 12f, 6f), new Vector2(-10f, 0f),
            16f, 30f, heading, Face.Title).alignment = TextAlignmentOptions.TopLeft;
        badges.Add(plate.gameObject);
        return plate;
    }

    private void Picture(RectTransform parent, HouseDay day, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
    {
        Texture2D art = Art(day);
        if (art == null) return;
        RectTransform frame = Rect("Picture", parent, Vector2.zero);
        frame.anchorMin = min;
        frame.anchorMax = max;
        frame.offsetMin = offsetMin;
        frame.offsetMax = offsetMax;
        frame.gameObject.AddComponent<RectMask2D>();
        RectTransform holder = Rect("Art", frame, Vector2.zero);
        var picture = holder.gameObject.AddComponent<RawImage>();
        picture.texture = art;
        picture.raycastTarget = false;
        var fitter = holder.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = art.width / (float)art.height;
    }

    private Texture2D Art(HouseDay day)
    {
        if (arts.TryGetValue(day, out Texture2D art)) return art;
        art = Resources.Load<Texture2D>(ArtFolder + day);
        arts[day] = art;
        return art;
    }

    private RectTransform Pointer(RectTransform reel, bool top)
    {
        RectTransform mark = Rect(top ? "Pointer top" : "Pointer bottom", reel, new Vector2(26f, 26f));
        mark.anchorMin = mark.anchorMax = new Vector2(0.5f, top ? 1f : 0f);
        mark.anchoredPosition = new Vector2(0f, top ? -52f : 18f);
        RectTransform diamond = Rect("Diamond", mark, new Vector2(26f, 26f));
        diamond.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Fill(diamond, gold);
        return mark;
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 size)
    {
        var holder = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)holder.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        return rect;
    }

    private static Image Fill(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void Border(RectTransform rect, Color color, float width)
    {
        Edge(rect, "Edge top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -width), Vector2.zero, color);
        Edge(rect, "Edge bottom", Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, width), color);
        Edge(rect, "Edge left", Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(width, 0f), color);
        Edge(rect, "Edge right", new Vector2(1f, 0f), Vector2.one, new Vector2(-width, 0f), Vector2.zero, color);
    }

    private static void Edge(RectTransform parent, string name, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax, Color color)
    {
        RectTransform edge = Rect(name, parent, Vector2.zero);
        edge.anchorMin = min;
        edge.anchorMax = max;
        edge.offsetMin = offsetMin;
        edge.offsetMax = offsetMax;
        Fill(edge, color);
    }

    private TextMeshProUGUI Label(RectTransform parent, string text, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax,
        float smallest, float largest, Color color, Face face)
    {
        RectTransform rect = Rect("Label", parent, Vector2.zero);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset type = face == Face.Title ? titleFont : face == Face.Header ? headerFont : bodyFont;
        if (type == null) type = font;
        if (type != null) label.font = type;
        if (face == Face.Title && titleLook != null && type == titleFont) label.fontSharedMaterial = titleLook;
        label.text = text;
        label.enableAutoSizing = true;
        label.fontSizeMin = smallest;
        label.fontSizeMax = largest;
        label.fontStyle = type == font && face != Face.Body ? FontStyles.Bold : FontStyles.Normal;
        label.color = color;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.raycastTarget = false;
        return label;
    }

    private void Play(AudioClip clip, float pitch)
    {
        if (speaker == null || clip == null) return;
        speaker.pitch = pitch;
        speaker.PlayOneShot(clip);
    }

    private AudioClip Tick() => tick != null ? tick : tick = Tone("Day tick", 0.05f, 1700f, 0f, 110f, 0.5f);

    private AudioClip Ding() => ding != null ? ding : ding = Tone("Day ding", 0.9f, 880f, 1320f, 5f, 0.45f);

    private AudioClip Tone(string name, float seconds, float first, float second, float decay, float loudness)
    {
        int rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
        int length = Mathf.Max(1, Mathf.RoundToInt(rate * seconds));
        var samples = new float[length];
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)rate;
            float wave = Mathf.Sin(2f * Mathf.PI * first * t);
            if (second > 0f) wave += 0.6f * Mathf.Sin(2f * Mathf.PI * second * t);
            samples[i] = wave * Mathf.Exp(-t * decay) * loudness;
        }
        AudioClip clip = AudioClip.Create(name, length, 1, rate, false);
        clip.SetData(samples, 0);
        made.Add(clip);
        return clip;
    }

    private static PlayerAvatar LocalPig()
    {
        foreach (PlayerAvatar pig in PlayerRegistry.Players)
            if (pig != null && pig.IsLocal && pig.IsAlive) return pig;
        return null;
    }
}
