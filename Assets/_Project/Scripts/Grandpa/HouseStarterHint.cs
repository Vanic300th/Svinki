using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Знаки «?» над первыми блюдами у мест появления (по одному на каждое место).
// Подходишь к знаку, и игровая плашка уведомлений подсказывает, как взять и съесть.
// Знак пропадает, когда блюдо унесли или съели. Цвета и шрифт берутся из темы игры.
[DisallowMultipleComponent]
public sealed class HouseStarterHint : MonoBehaviour
{
    private const float LookupSeconds = 0.5f;
    private const float TriggerRadius = 3f;
    private const float Lift = 0.55f;
    private const float BobHeight = 0.08f;
    private const float BobSeconds = 1.4f;
    private const float NoticeSeconds = 5f;

    private sealed class Mark
    {
        public GrandpaFood Food;
        public TextMeshPro Label;
    }

    private readonly List<Mark> marks = new List<Mark>();
    private float nextLookup;
    private bool placed, told;

    private void LateUpdate()
    {
        if (!placed)
        {
            if (Time.unscaledTime < nextLookup) return;
            nextLookup = Time.unscaledTime + LookupSeconds;
            Place();
            if (!placed) return;
        }

        Camera view = Camera.main;
        PlayerAvatar local = LocalPig();
        float bob = Mathf.Sin(Time.time * Mathf.PI * 2f / BobSeconds) * BobHeight;
        for (int i = marks.Count - 1; i >= 0; i--)
        {
            Mark mark = marks[i];
            if (mark.Food == null || mark.Food.IsEaten || mark.Food.Holder != null || mark.Food.Moved)
            {
                if (mark.Label != null) Destroy(mark.Label.gameObject);
                marks.RemoveAt(i);
                continue;
            }
            Transform at = mark.Label.transform;
            at.position = mark.Food.transform.position + Vector3.up * (Lift + bob);
            if (view != null) at.rotation = Quaternion.LookRotation(at.position - view.transform.position, Vector3.up);
            if (!told && local != null && (local.Position - at.position).sqrMagnitude <= TriggerRadius * TriggerRadius)
            {
                told = true;
                GameHud.Find(local)?.ShowNotification(GameLanguage.Code == "ru"
                    ? "E — взять, потом зажать ЛКМ — есть\nДед слышит чавканье: Ctrl — присесть и есть тише"
                    : "E — grab, then hold LMB — eat\nGrandpa hears chewing: Ctrl — crouch to eat quieter", NoticeSeconds);
            }
        }
    }

    // У каждого места появления ближайшее лёгкое блюдо, которое разложили рядом.
    private void Place()
    {
        HouseFood registry = HouseFood.ForScene(gameObject.scene);
        if (registry == null) return;
        bool anyLaid = false;
        for (int i = 0; i < registry.Count; i++) anyLaid |= registry.State(i).Spot > 0;
        if (!anyLaid) return;
        var claimed = new HashSet<GrandpaFood>();
        int slots = HouseLayout.PigSpawnCount(gameObject.scene);
        for (int slot = 0; slot < slots; slot++)
        {
            Vector3 spawn = HouseLayout.PigSpawn(gameObject.scene, slot);
            GrandpaFood best = null;
            float bestDistance = HouseFood.StarterReach * HouseFood.StarterReach;
            for (int i = 0; i < registry.Count; i++)
            {
                GrandpaFood item = registry.Item(i);
                if (!HouseFood.StarterCandidate(item) || claimed.Contains(item) || registry.State(i).Spot == 0 ||
                    item.IsEaten || item.Moved || !item.gameObject.activeInHierarchy) continue;
                float distance = (item.transform.position - spawn).sqrMagnitude;
                if (distance < bestDistance) { bestDistance = distance; best = item; }
            }
            if (best == null) continue;
            claimed.Add(best);
            marks.Add(new Mark { Food = best, Label = MakeLabel(best.name) });
        }
        placed = true;
    }

    private TextMeshPro MakeLabel(string over)
    {
        var holder = new GameObject("? " + over);
        holder.transform.SetParent(transform, false);
        var label = holder.AddComponent<TextMeshPro>();
        ProjectSvinTheme theme = ProjectSvinTheme.Current;
        TMP_FontAsset font = theme != null ? theme.FontFor(ProjectSvinFontRole.Display) : null;
        if (font == null) font = GameLanguage.Font;
        if (font != null) label.font = font;
        label.text = "?";
        label.fontSize = 6f;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.color = theme != null ? theme.primary : new Color(0.93f, 0.7f, 0.77f);
        label.outlineWidth = 0.25f;
        label.outlineColor = theme != null ? (Color32)theme.ink : new Color32(29, 25, 52, 255);
        label.rectTransform.sizeDelta = new Vector2(2f, 2f);
        return label;
    }

    private static PlayerAvatar LocalPig()
    {
        foreach (PlayerAvatar pig in PlayerRegistry.Players)
            if (pig != null && pig.IsLocal && pig.IsAlive) return pig;
        return null;
    }
}
