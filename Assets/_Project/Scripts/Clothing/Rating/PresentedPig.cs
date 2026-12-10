using UnityEngine;

public static class PresentedPig
{
    public static GameObject Build(OutfitResultEntry entry, Transform parent, int layer, string name, string ghostName)
    {
        var prefab = Resources.Load<GameObject>("Pigs/PigAvatar");
        if (prefab == null) return null;
        GameObject pig = Object.Instantiate(prefab, parent);
        pig.name = name;
        var motion = pig.GetComponent<PigMotion>();
        if (motion != null) motion.enabled = false;
        var appearance = pig.GetComponent<PigAppearance>();
        appearance.Apply(entry.appearance);
        var rules = OutfitRatingCatalog.Load();
        foreach (string id in entry.clothing)
        {
            var definition = rules?.FindClothing(id);
            if (definition == null) continue;
            var holder = new GameObject(definition.DisplayName);
            if (!PigClothingBinding.TryAttach(definition, appearance.ModelRoot, holder.transform)) Object.Destroy(holder);
        }
        foreach (Transform part in pig.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = layer;
        if (entry.eliminated)
        {
            pig.name = ghostName;
            pig.AddComponent<RunwayGhost>().Apply();
        }
        return pig;
    }
}
