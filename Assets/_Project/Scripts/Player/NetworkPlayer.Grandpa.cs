using FishNet.Object;
using UnityEngine;
using FishNet.Object.Synchronizing;

public struct GrandpaPlayerProfile
{
    public GrandpaRole Role;
    public string PigClassId;
}

public struct GrandpaFoodState
{
    public int HeldIdPlusOne;
    public float Progress;
    public bool Eating;
}

public sealed partial class NetworkPlayer
{
    private readonly SyncVar<GrandpaPlayerProfile> grandpaProfile = new SyncVar<GrandpaPlayerProfile>();
    public GrandpaRole HouseRole => grandpaProfile.Value.Role;
    public string PigClassId => grandpaProfile.Value.PigClassId;

    internal void SetGrandpaRole(GrandpaRole role, string pigClassId)
    {
        grandpaProfile.Value = new GrandpaPlayerProfile
        {
            Role = role,
            PigClassId = role == GrandpaRole.Pig ? pigClassId : null
        };
        ApplyGrandpaProfile(grandpaProfile.Value);
    }

    private void OnGrandpaProfileChanged(GrandpaPlayerProfile previous, GrandpaPlayerProfile current, bool asServer) =>
        ApplyGrandpaProfile(current);

    private void ApplyGrandpaProfile(GrandpaPlayerProfile profile)
    {
        if (TryGetComponent<PlayerAvatar>(out var avatar))
            avatar.SetPigClass(profile.Role == GrandpaRole.Pig
                ? PigClassPreset.Find(profile.PigClassId) ?? PigClassPreset.Default
                : PigClassPreset.Default);
    }

    private readonly SyncVar<GrandpaFoodState> grandpaFood = new SyncVar<GrandpaFoodState>();
    private GrandpaFood heldGrandpaFood;
    private bool serverEating;
    private bool ownEating;

    internal GrandpaFood HeldGrandpaFood =>
        heldGrandpaFood != null && !heldGrandpaFood.IsEaten ? heldGrandpaFood : null;
    internal float GrandpaFoodProgress => grandpaFood.Value.Progress;
    internal bool EatingGrandpaFood =>
        HeldGrandpaFood != null && (IsOwner && !IsServerInitialized ? ownEating : grandpaFood.Value.Eating);

    private void OnGrandpaFoodChanged(GrandpaFoodState previous, GrandpaFoodState current, bool asServer)
    {
        if (asServer || IsServerInitialized || previous.HeldIdPlusOne == current.HeldIdPlusOne) return;
        ApplyHeldGrandpaFood(current.HeldIdPlusOne > 0
            ? GrandpaFood.Find(gameObject.scene, current.HeldIdPlusOne - 1) : null);
    }

    private void ApplyHeldGrandpaFood(GrandpaFood food)
    {
        ownEating = false;
        var avatar = GetComponent<PlayerAvatar>();
        if (heldGrandpaFood != null) heldGrandpaFood.Release(avatar);
        heldGrandpaFood = food;
        if (food != null) food.Take(avatar);
    }

    internal void RequestGrandpaFoodPickup(GrandpaFood food)
    {
        if (IsOwner && IsClientInitialized) PickUpGrandpaFoodServerRpc(food.Id);
    }

    [ServerRpc(RequireOwnership = true)]
    private void PickUpGrandpaFoodServerRpc(int foodId)
    {
        if (heldGrandpaFood != null || NetworkLobby.Instance?.CanEatGrandpaFood(this) != true ||
            !CarryRules.FreeHands(GetComponent<PlayerAvatar>())) return;

        var food = GrandpaFood.Find(gameObject.scene, foodId);
        if (food == null || !food.LiftableBy(GetComponent<PlayerAvatar>()) ||
            !food.CanPickUpFrom(new Ray(EyePosition, EyeRotation * Vector3.forward))) return;
        ApplyHeldGrandpaFood(food);
        if (!food.IsHeldBy(GetComponent<PlayerAvatar>()))
        {
            heldGrandpaFood = null;
            return;
        }
        grandpaFood.Value = new GrandpaFoodState { HeldIdPlusOne = food.Id + 1 };
    }

    internal void RequestGrandpaEating(GrandpaFood food, bool eating)
    {
        if (!IsOwner || !IsClientInitialized) return;
        ownEating = eating;
        SetGrandpaEatingServerRpc(food.Id, eating);
    }

    internal void RequestGrandpaFoodDrop(GrandpaFood food)
    {
        if (IsOwner && IsClientInitialized) DropGrandpaFoodServerRpc(food.Id);
    }

    [ServerRpc(RequireOwnership = true)]
    private void DropGrandpaFoodServerRpc(int foodId)
    {
        var food = HeldGrandpaFood;
        if (food == null || food.Id != foodId || NetworkLobby.Instance?.CanEatGrandpaFood(this) != true ||
            !food.TryDrop(GetComponent<PlayerAvatar>())) return;

        ReleaseGrandpaFood();
    }

    internal void RequestGrandpaFoodSpill(GrandpaFood food)
    {
        if (IsOwner && IsClientInitialized) SpillGrandpaFoodServerRpc(food.Id);
    }

    [ServerRpc(RequireOwnership = true)]
    private void SpillGrandpaFoodServerRpc(int foodId)
    {
        var food = HeldGrandpaFood;
        if (food == null || food.Id != foodId || NetworkLobby.Instance?.CanEatGrandpaFood(this) != true ||
            !food.TrySpill(GetComponent<PlayerAvatar>())) return;

        ReleaseGrandpaFood();
    }

    [ServerRpc(RequireOwnership = true)]
    private void SetGrandpaEatingServerRpc(int foodId, bool eating)
    {
        if (HeldGrandpaFood == null || HeldGrandpaFood.Id != foodId) return;
        serverEating = eating;
        grandpaFood.Value = new GrandpaFoodState
        {
            HeldIdPlusOne = foodId + 1,
            Progress = eating ? grandpaFood.Value.Progress : 0f,
            Eating = eating
        };
    }

    private void TickGrandpaEating()
    {
        if (heldGrandpaFood == null) return;
        var lobby = NetworkLobby.Instance;
        var avatar = GetComponent<PlayerAvatar>();
        if (!heldGrandpaFood.isActiveAndEnabled || heldGrandpaFood.IsEaten || !heldGrandpaFood.IsHeldBy(avatar) ||
            heldGrandpaFood.Lost(avatar) || lobby == null || !lobby.CanEatGrandpaFood(this) ||
            knockdown?.IsDown == true || ball?.IsBall == true || IsHeldByGrandpa)
        {
            ReleaseGrandpaFood();
            return;
        }
        if (!serverEating) return;

        bool crouching = IsOwner ? motor.IsCrouching : pose.Value.IsCrouching;
        heldGrandpaFood.Chew(avatar, crouching);
        var state = grandpaFood.Value;
        state.Progress = heldGrandpaFood.Advance(state.Progress, Time.deltaTime, crouching, PigClassPreset.For(avatar).EatingSpeed);
        if (state.Progress < 1f)
        {
            grandpaFood.Value = state;
            return;
        }

        if (!heldGrandpaFood.EatStage(avatar))
        {
            grandpaFood.Value = new GrandpaFoodState { HeldIdPlusOne = state.HeldIdPlusOne, Eating = true };
            return;
        }
        heldGrandpaFood.TryDrop(avatar);
        ReleaseGrandpaFood();
    }

    private void DropGrandpaFoodWhenCaught()
    {
        var food = HeldGrandpaFood;
        if (food == null) return;
        food.TryDrop(GetComponent<PlayerAvatar>());
        ReleaseGrandpaFood();
    }

    private void ReleaseGrandpaFood()
    {
        serverEating = false;
        ApplyHeldGrandpaFood(null);
        grandpaFood.Value = default;
    }
}
