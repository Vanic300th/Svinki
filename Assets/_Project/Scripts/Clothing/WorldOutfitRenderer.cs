using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(PlayerOutfit))]
public sealed class WorldOutfitRenderer : MonoBehaviour
{
    [SerializeField] private Transform characterVisual;

    private readonly Dictionary<ClothingSlot, GameObject> equipped = new Dictionary<ClothingSlot, GameObject>();
    private PlayerOutfit outfit;
    private bool firstPersonHidden;

    private void Start()
    {
        outfit = GetComponent<PlayerOutfit>();
        outfit.Added += Equip;
        outfit.Removed += Unequip;
        foreach (ClothingDefinition clothing in outfit.Items) Equip(clothing);
        ApplyVisibility();
    }

    private void OnDestroy()
    {
        if (outfit == null) return;
        outfit.Added -= Equip;
        outfit.Removed -= Unequip;
    }

    public void SetFirstPersonHidden(bool hidden)
    {
        firstPersonHidden = hidden;
        ApplyVisibility();
    }

    private void ApplyVisibility()
    {
        int mirrorLayer = LayerMask.NameToLayer("LocalPlayerMirror");
        int bodyLayer = firstPersonHidden && mirrorLayer >= 0 ? mirrorLayer : 0;
        if (characterVisual != null) SetLayerRecursively(characterVisual, bodyLayer);
        foreach (var pair in equipped)
            if (pair.Value != null)
                SetLayerRecursively(pair.Value.transform,
                    firstPersonHidden && pair.Key == ClothingSlot.Head && mirrorLayer >= 0 ? mirrorLayer : 0);
    }

    private static void SetLayerRecursively(Transform root, int layer)
    {
        foreach (Transform part in root.GetComponentsInChildren<Transform>(true))
            part.gameObject.layer = layer;
    }

    private void Unequip(ClothingDefinition clothing, string reason)
    {
        if (clothing == null || !equipped.TryGetValue(clothing.Slot, out GameObject old)) return;
        equipped.Remove(clothing.Slot);
        if (old != null) { old.SetActive(false); Destroy(old); }
        if (clothing.Slot == ClothingSlot.Legs)
            characterVisual?.GetComponentInChildren<PigClothingMask>(true)?.Restore();
    }

    private void Equip(ClothingDefinition clothing)
    {
        if (clothing == null || clothing.Model == null) return;
        if (equipped.TryGetValue(clothing.Slot, out GameObject old) && old != null) Destroy(old);

        GameObject slot = new GameObject("Worn " + clothing.Slot + " - " + clothing.DisplayName);
        slot.transform.SetParent(transform, false);
        slot.layer = gameObject.layer;
        equipped[clothing.Slot] = slot;

        PigAppearance pig = characterVisual != null ? characterVisual.GetComponentInChildren<PigAppearance>(true) : null;
        if (pig != null && PigClothingBinding.TryAttach(clothing, pig.ModelRoot, slot.transform))
        {
            ApplyVisibility();
            return;
        }
        slot.transform.SetParent(transform, false);

        Animator animator = characterVisual != null ? characterVisual.GetComponentInChildren<Animator>(true) : null;
        Vector3 center = clothing.DisplayCenter;
        center.z = clothing.Slot == ClothingSlot.Head ? .03f : clothing.Slot == ClothingSlot.Torso ? .27f :
            clothing.Slot == ClothingSlot.Legs ? .19f : .09f;
        if (clothing is ShoesClothing shoes)
        {
            GameObject left = AddPiece(clothing, slot.transform,
                center + Vector3.left * shoes.PairSpacing * .5f, true);
            GameObject right = AddPiece(clothing, slot.transform,
                center + Vector3.right * shoes.PairSpacing * .5f, false);
            FollowBone(left, animator, HumanBodyBones.LeftFoot);
            FollowBone(right, animator, HumanBodyBones.RightFoot);
        }
        else
        {
            GameObject piece = AddPiece(clothing, slot.transform, center, false);
            HumanBodyBones bone = clothing.Slot == ClothingSlot.Head ? HumanBodyBones.Head :
                clothing.Slot == ClothingSlot.Torso ? HumanBodyBones.Chest : HumanBodyBones.Hips;
            FollowBone(piece, animator, bone);
        }
        ApplyVisibility();
    }

    private static void FollowBone(GameObject piece, Animator animator, HumanBodyBones bone)
    {
        Transform target = PlayerAnimation.FindBone(animator, bone);
        if (target != null) piece.AddComponent<WornGarmentFollower>().Bind(target);
    }

    private static GameObject AddPiece(ClothingDefinition clothing, Transform parent, Vector3 center, bool mirror)
    {
        GameObject holder = new GameObject(clothing.DisplayName);
        holder.transform.SetParent(parent, false);
        GameObject fabric = ClothingVisuals.Fabric(clothing, holder.transform);
        ClothingVisuals.Prepare(fabric, clothing.FabricMaterial, parent.gameObject.layer);
        ClothingVisuals.Fit(clothing, holder.transform, fabric, center, mirror);

        AddFlutter(clothing, holder);
        return holder;
    }

    private static void AddFlutter(ClothingDefinition clothing, GameObject holder)
    {
        if (clothing.Slot != ClothingSlot.Torso && clothing.Slot != ClothingSlot.Legs) return;
        if (clothing.FlutterStrength <= 0f) return;
        holder.AddComponent<WornClothFlutter>().Initialize(clothing.FlutterStrength, holder.transform.root);
    }
}
