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
        if (motor == null) return;
        motor.PigClassSpeedMultiplier = profile.Role == GrandpaRole.Pig
            ? PigClassPreset.Find(profile.PigClassId)?.MovementMultiplier ?? 1f
            : 1f;
    }

    private readonly SyncVar<GrandpaFoodState> grandpaFood = new SyncVar<GrandpaFoodState>();
    private GrandpaFood heldGrandpaFood;
    private bool serverEating;

    internal GrandpaFood HeldGrandpaFood =>
        heldGrandpaFood != null && !heldGrandpaFood.IsEaten ? heldGrandpaFood : null;
    internal float GrandpaFoodProgress => grandpaFood.Value.Progress;

    private void OnGrandpaFoodChanged(GrandpaFoodState previous, GrandpaFoodState current, bool asServer)
    {
        if (asServer || IsServerInitialized || previous.HeldIdPlusOne == current.HeldIdPlusOne) return;
        ApplyHeldGrandpaFood(current.HeldIdPlusOne > 0
            ? GrandpaFood.Find(gameObject.scene, current.HeldIdPlusOne - 1) : null);
    }

    private void ApplyHeldGrandpaFood(GrandpaFood food)
    {
        var avatar = GetComponent<PlayerAvatar>();
        if (heldGrandpaFood != null) heldGrandpaFood.Release(avatar);
        heldGrandpaFood = food;
        if (food != null) food.SetHolder(avatar);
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
        grandpaFood.Value = new GrandpaFoodState { HeldIdPlusOne = food.Id + 1 };
    }

    internal void RequestGrandpaEating(GrandpaFood food, bool eating)
    {
        if (IsOwner && IsClientInitialized) SetGrandpaEatingServerRpc(food.Id, eating);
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

    [ServerRpc(RequireOwnership = true)]
    private void SetGrandpaEatingServerRpc(int foodId, bool eating)
    {
        if (HeldGrandpaFood == null || HeldGrandpaFood.Id != foodId) return;
        serverEating = eating;
        if (!eating) grandpaFood.Value = new GrandpaFoodState { HeldIdPlusOne = foodId + 1 };
    }

    private void TickGrandpaEating()
    {
        if (heldGrandpaFood == null) return;
        var lobby = NetworkLobby.Instance;
        if (!heldGrandpaFood.isActiveAndEnabled || heldGrandpaFood.IsEaten || lobby == null || !lobby.CanEatGrandpaFood(this) ||
            knockdown?.IsDown == true || ball?.IsBall == true || IsHeldByGrandpa)
        {
            ReleaseGrandpaFood();
            return;
        }
        if (!serverEating) return;

        bool crouching = IsOwner ? motor.IsCrouching : pose.Value.IsCrouching;
        var state = grandpaFood.Value;
        state.Progress = heldGrandpaFood.Advance(state.Progress, Time.deltaTime, crouching, PigClassPreset.For(GetComponent<PlayerAvatar>()).EatingSpeed);
        if (state.Progress < 1f)
        {
            grandpaFood.Value = state;
            return;
        }

        if (!heldGrandpaFood.EatStage(GetComponent<PlayerAvatar>()))
        {
            grandpaFood.Value = new GrandpaFoodState { HeldIdPlusOne = state.HeldIdPlusOne };
            return;
        }
        heldGrandpaFood.TryDrop(GetComponent<PlayerAvatar>());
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
