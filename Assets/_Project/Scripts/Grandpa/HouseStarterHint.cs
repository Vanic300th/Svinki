using TMPro;
using UnityEngine;

// Знак «?» над первым блюдом у места появления. Подходишь ближе, и знак
// подсказывает, как взять и съесть. Исчезает, когда блюдо унесли или съели.
[DisallowMultipleComponent]
public sealed class HouseStarterHint : MonoBehaviour
{
    private const float LookupSeconds = 0.5f;
    private const float TriggerRadius = 3f;
    private const float Lift = 0.55f;
    private const float BobHeight = 0.08f;
    private const float BobSeconds = 1.4f;
    private static readonly Color MarkColor = new Color(1f, 0.82f, 0.2f);

    private GrandpaFood food;
    private TextMeshPro label;
    private float nextLookup;
    private bool spent, near;
    private string shownLanguage;

    private void Awake()
    {
        label = gameObject.AddComponent<TextMeshPro>();
        if (GameLanguage.Font != null) label.font = GameLanguage.Font;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.color = MarkColor;
        label.outlineWidth = 0.2f;
        label.outlineColor = new Color32(40, 24, 8, 255);
        label.rectTransform.sizeDelta = new Vector2(4f, 2f);
        label.enabled = false;
    }

    private void LateUpdate()
    {
        if (spent) return;
        if (food == null)
        {
            if (Time.unscaledTime < nextLookup) return;
            nextLookup = Time.unscaledTime + LookupSeconds;
            food = Pick();
            if (food == null) return;
        }
        if (food.IsEaten || food.Holder != null || food.Moved)
        {
            spent = true;
            label.enabled = false;
            return;
        }

        float bob = Mathf.Sin(Time.time * Mathf.PI * 2f / BobSeconds) * BobHeight;
        transform.position = food.transform.position + Vector3.up * (Lift + bob);
        Camera view = Camera.main;
        if (view != null) transform.rotation = Quaternion.LookRotation(transform.position - view.transform.position, Vector3.up);

        bool close = LocalNear(transform.position);
        if (!label.enabled || close != near || shownLanguage != GameLanguage.Code)
        {
            near = close;
            shownLanguage = GameLanguage.Code;
            label.text = near
                ? "<size=60%>" + GameLanguage.Text("E — grab") + "\n" + GameLanguage.Text("Hold LMB — eat") + "</size>"
                : "?";
            label.fontSize = near ? 3f : 6f;
            label.enabled = true;
        }
    }

    private GrandpaFood Pick()
    {
        HouseFood registry = HouseFood.ForScene(gameObject.scene);
        if (registry == null) return null;
        Vector3 spawn = HouseLayout.PigSpawn(gameObject.scene, 0);
        GrandpaFood best = null;
        float bestDistance = HouseFood.StarterReach * HouseFood.StarterReach;
        for (int i = 0; i < registry.Count; i++)
        {
            GrandpaFood item = registry.Item(i);
            if (!HouseFood.StarterCandidate(item) || registry.State(i).Spot == 0 || item.IsEaten || item.Moved || !item.gameObject.activeInHierarchy) continue;
            float distance = (item.transform.position - spawn).sqrMagnitude;
            if (HouseFood.LooksLikeApple(item)) distance *= 0.5f;
            if (distance < bestDistance) { bestDistance = distance; best = item; }
        }
        return best;
    }

    private static bool LocalNear(Vector3 point)
    {
        foreach (PlayerAvatar pig in PlayerRegistry.Players)
            if (pig != null && pig.IsLocal && pig.IsAlive)
                return (pig.Position - point).sqrMagnitude <= TriggerRadius * TriggerRadius;
        return false;
    }
}
