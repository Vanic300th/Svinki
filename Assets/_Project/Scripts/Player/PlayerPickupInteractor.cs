using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Camera))]
public class PlayerPickupInteractor : MonoBehaviour
{
    [SerializeField, Min(0.5f)] private float pickupDistance = 3.5f;

    private Camera playerCamera;
    private PickupItem target;
    [SerializeField] private GameHud hud;
    private NetworkPlayer localPlayer;
    private Vector3 targetPoint;
    private ThrowableMannequin mannequinTarget;
    private RoundFinishStation finishTarget;
    private LobbyInteractable lobbyTarget;
    private const float PlayingVideoReach = 1.1f;
    private ShoppingCart cartTarget;
    private MonkeyToy monkeyTarget;
    private PlayerBodyCarry bodyTarget;
    private PlayerBallForm ballTarget;
    private LockerPhotoSlot lockerPhotoTarget;
    private HouseDoor doorTarget;
    private ExecutionPoint captiveTarget;
    private int captiveSlot = -1;
    private ExecutionPoint rescuePlace;
    private int rescueSlot = -1;
    private float nextRescueRequest;
    private HousePepper pepperTarget;
    private const float RescueRequestInterval = 0.5f;
    private GrandpaFood foodTarget;
    private HouseThing thingTarget;
    private GrandpaFood offlineHeldFood;
    private GrandpaFood eatingFood;
    private GrayboxPlayerController loadMotor;
    private readonly RaycastHit[] lookHits = new RaycastHit[16];
    private int loadDropFrame = -1;
    private float offlineEatingProgress;
    private GrandpaFood spillChecked;
    private bool spillRoom;
    private float nextSpillCheck;
    private const float SpillCheckInterval = .2f;
    private const float BigDishSpeed = .75f;
    private const float EatFoodSpeed = .45f;
    private GrandpaFood HeldFood => localPlayer != null ? localPlayer.HeldGrandpaFood : offlineHeldFood;
    private HouseThing HeldThing => HouseThings.HeldBy(LocalAvatar);
    internal bool LoadUsesF => SpringGrip.Of(LocalAvatar) != null || loadDropFrame == Time.frameCount;

    private bool InputBlocked => EmoteWheel.BlocksInput || PlayerChat.BlocksInput ||
        NetworkLobby.Instance != null && !NetworkLobby.Instance.InputAllowed;

    private static bool UsePressed => Keyboard.current?.eKey.wasPressedThisFrame == true;
    private static bool PrimaryPressed => Mouse.current?.leftButton.wasPressedThisFrame == true;
    private static bool ReleasePressed => Mouse.current?.rightButton.wasPressedThisFrame == true || UsePressed;
    private static bool StoragePressed => Keyboard.current?.gKey.wasPressedThisFrame == true;

    private PlayerMonkeyCarry MonkeyHands => LocalAvatar != null ? LocalAvatar.GetComponent<PlayerMonkeyCarry>() : null;
    private PlayerPhotoCamera PhotoCamera => LocalAvatar?.GetComponent<PlayerPhotoCamera>();
    private PlayerAvatar LocalAvatar => localPlayer != null ? localPlayer.GetComponent<PlayerAvatar>() : Hands?.GetComponent<PlayerAvatar>();

    private PlayerMannequinCarry Hands
    {
        get
        {
            if (localPlayer != null) return localPlayer.GetComponent<PlayerMannequinCarry>();
            foreach (PlayerAvatar player in PlayerRegistry.Players)
                if (player != null && player.IsLocal) return player.GetComponent<PlayerMannequinCarry>();
            return null;
        }
    }

    public void SetLocalPlayer(NetworkPlayer player)
    {
        ResetFoodInteraction();
        localPlayer = player;
    }

    private void Awake() => playerCamera = GetComponent<Camera>();

    private void Update()
    {
        foodTarget = null;
        thingTarget = null;
        var avatar = LocalAvatar;
        bool canCarry = CarryRules.CanCarry(avatar);
        if (offlineHeldFood != null && (!offlineHeldFood.isActiveAndEnabled || !canCarry || !offlineHeldFood.IsHeldBy(avatar) ||
                offlineHeldFood.Lost(avatar)))
            ReleaseOfflineFood();

        UpdateTargets();
        HoldRescue(avatar);
        if (HeldThing != null) CarryThing(avatar, canCarry);
        else UseHeldFood(avatar, canCarry);
    }

    private void CarryThing(PlayerAvatar avatar, bool canCarry)
    {
        SetEatingFood(null);
        if (!InputBlocked && Keyboard.current?.fKey.wasPressedThisFrame == true)
        {
            loadDropFrame = Time.frameCount;
            if (localPlayer != null) localPlayer.RequestThingRelease();
            else HouseThings.ForScene(avatar.gameObject.scene)?.LetGo(avatar);
        }
        SpringGrip grip = SpringGrip.Of(avatar);
        SetLoadMovement(grip != null && canCarry ? avatar.GetComponent<GrayboxPlayerController>() : null, grip?.Speed ?? 1f, grip?.Effort ?? 1f);
    }

    private void UseHeldFood(PlayerAvatar avatar, bool canCarry)
    {
        var held = HeldFood;
        var motor = held != null && canCarry ? avatar.GetComponent<GrayboxPlayerController>() : null;
        bool canUseFood = held != null && canCarry && !InputBlocked;
        bool dropping = canUseFood && Keyboard.current?.fKey.wasPressedThisFrame == true;
        bool spilling = canUseFood && !dropping && held.CanSpill && Mouse.current?.rightButton.wasPressedThisFrame == true;
        bool eating = canUseFood && !dropping && !spilling && motor?.LoadExhausted != true && Mouse.current?.leftButton.isPressed == true;
        SetEatingFood(eating ? held : null);
        if (dropping && DropFood(held, avatar)) motor = null;
        if (spilling && SpillFood(held, avatar)) motor = null;
        if (eating && localPlayer == null && EatOffline(held, avatar, motor)) motor = null;
        SpringGrip grip = held != null ? held.Carry.Grip : null;
        SetLoadMovement(motor, grip == null ? 1f : CarrySpeed(held, grip, eating), grip?.Effort ?? 1f);
    }

    private static float CarrySpeed(GrandpaFood held, SpringGrip grip, bool eating) =>
        grip.Speed * (eating ? EatFoodSpeed : held.Big ? BigDishSpeed : 1f);

    private bool DropFood(GrandpaFood held, PlayerAvatar avatar)
    {
        loadDropFrame = Time.frameCount;
        if (localPlayer != null) localPlayer.RequestGrandpaFoodDrop(held);
        else if (held.TryDrop(avatar)) offlineHeldFood = null;
        return HeldFood == null;
    }

    private bool SpillFood(GrandpaFood held, PlayerAvatar avatar)
    {
        if (localPlayer != null) localPlayer.RequestGrandpaFoodSpill(held);
        else if (held.TrySpill(avatar)) offlineHeldFood = null;
        return HeldFood == null;
    }

    private bool EatOffline(GrandpaFood held, PlayerAvatar avatar, GrayboxPlayerController motor)
    {
        held.Chew(avatar, motor?.IsCrouching == true);
        offlineEatingProgress = held.Advance(offlineEatingProgress, Time.deltaTime, motor?.IsCrouching == true, PigClassPreset.For(avatar).EatingSpeed);
        if (offlineEatingProgress >= 1f)
        {
            offlineEatingProgress = 0f;
            if (held.EatStage(avatar))
            {
                held.TryDrop(avatar);
                offlineHeldFood = null;
                SetEatingFood(null);
                return true;
            }
        }
        return false;
    }

    private string SpillHint(GrandpaFood food, bool russian)
    {
        if (!food.CanSpill) return "";
        if (spillChecked != food || Time.unscaledTime >= nextSpillCheck)
        {
            spillChecked = food;
            nextSpillCheck = Time.unscaledTime + SpillCheckInterval;
            spillRoom = food.SpillFits(LocalAvatar);
        }
        bool peas = food.Spill == FoodSpill.Peas;
        if (!spillRoom)
            return " · " + (peas ? russian ? "здесь не рассыпать" : "no room to scatter" : russian ? "здесь не вылить" : "no room to pour");
        return " · " + (peas ? russian ? "ПКМ — рассыпать" : "RMB — scatter" : russian ? "ПКМ — вылить" : "RMB — pour");
    }

    private void SetEatingFood(GrandpaFood food)
    {
        if (ReferenceEquals(food, eatingFood)) return;
        if (eatingFood != null) localPlayer?.RequestGrandpaEating(eatingFood, false);
        eatingFood = food;
        offlineEatingProgress = 0f;
        if (food != null) localPlayer?.RequestGrandpaEating(food, true);
    }

    private void ReleaseOfflineFood()
    {
        if (offlineHeldFood != null) offlineHeldFood.ReleaseAll();
        offlineHeldFood = null;
    }

    private void SetLoadMovement(GrayboxPlayerController motor, float multiplier, float effort)
    {
        if (loadMotor != null && loadMotor != motor)
        {
            loadMotor.LoadSpeedMultiplier = 1f;
            loadMotor.LoadEffort = 1f;
        }
        loadMotor = motor;
        if (motor == null) return;
        motor.LoadSpeedMultiplier = multiplier;
        motor.LoadEffort = effort;
    }

    private void ResetFoodInteraction()
    {
        SetEatingFood(null);
        ReleaseOfflineFood();
        SetLoadMovement(null, 1f, 1f);
    }

    private void UpdateTargets()
    {
        ForgetAimedTargets();
        if (InputBlocked)
        {
            ClearPickup();
            return;
        }
        if (UseCaptureOrFood()) return;
        var hands = Hands;
        if (UseHeldThing(hands)) return;
        AimAndUse(hands);
    }

    private void ForgetAimedTargets()
    {
        monkeyTarget = null;
        lobbyTarget = null;
        bodyTarget = null;
        ballTarget = null;
        lockerPhotoTarget = null;
        doorTarget = null;
        captiveTarget = null;
        captiveSlot = -1;
        pepperTarget = null;
    }

    private bool UseCaptureOrFood()
    {
        var capture = LocalAvatar != null ? LocalAvatar.GetComponent<PigCapture>() : null;
        if (capture != null && capture.IsHeld)
        {
            ClearPickup();
            ThrowPepper(capture);
            return true;
        }
        if (HeldFood == null && HeldThing == null) return false;
        ClearPickup();
        UseDoorsWithLoad();
        return true;
    }

    private bool UseHeldThing(PlayerMannequinCarry hands)
    {
        if (LocalAvatar?.GetComponent<PlayerBallForm>()?.IsBall == true || hands != null && hands.GetComponent<PlayerKnockdown>()?.IsDown == true)
        {
            ClearPickup();
            return true;
        }
        var cart = ShoppingCart.For(LocalAvatar);
        if (UseCarriedPlayerOrProp()) return true;
        if (cart != null)
        {
            UseOwnCart(cart);
            return true;
        }
        return UseHeldTool(hands);
    }

    private bool UseCarriedPlayerOrProp()
    {
        var carriedBall = PlayerBallForm.ForHolder(LocalAvatar);
        if (carriedBall != null)
        {
            ClearPickup();
            ReleaseCarriedBall(carriedBall);
            return true;
        }
        var carriedBody = PlayerBodyCarry.ForHolder(LocalAvatar);
        if (carriedBody != null)
        {
            ClearPickup();
            UseCarriedBody(carriedBody);
            return true;
        }
        var lobbyHands = LocalAvatar?.GetComponent<PlayerLobbyHands>();
        if (lobbyHands?.Held == null) return false;
        ClearPickup();
        if (PrimaryPressed) lobbyHands.Release(true);
        else if (ReleasePressed) lobbyHands.Release(false);
        return true;
    }

    private bool UseHeldTool(PlayerMannequinCarry hands)
    {
        if (PhotoCamera?.Equipped == true)
        {
            ClearPickup();
            if (PrimaryPressed) PhotoCamera.Shoot();
            else if (ReleasePressed) PhotoCamera.Stow();
            return true;
        }
        if (MonkeyHands?.Held != null)
        {
            ClearPickup();
            if (PrimaryPressed) MonkeyHands.Swing();
            else if (ReleasePressed) MonkeyHands.Release();
            return true;
        }
        if (hands == null || hands.Held == null) return false;
        ClearPickup();
        if (PrimaryPressed) hands.Release(true);
        else if (ReleasePressed) hands.Release(false);
        return true;
    }

    private void ReleaseCarriedBall(PlayerBallForm ball)
    {
        bool thrown = PrimaryPressed;
        if (!thrown && !ReleasePressed) return;
        if (localPlayer != null) localPlayer.RequestBallRelease(ball, thrown);
        else ball.Release(LocalAvatar, thrown);
    }

    private void UseCarriedBody(PlayerBodyCarry body)
    {
        Ray carryRay = playerCamera.ViewportPointToRay(new Vector3(.5f, .5f, 0));
        var physics = LocalAvatar.gameObject.scene.GetPhysicsScene();
        if (physics.Raycast(carryRay.origin, carryRay.direction, out var carryHit, pickupDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            cartTarget = carryHit.collider.GetComponentInParent<ShoppingCart>();
        else cartTarget = null;
        if (!ReleasePressed) return;
        if (localPlayer != null) localPlayer.RequestBody(body, cartTarget);
        else body.Use(LocalAvatar, cartTarget);
    }

    private void UseOwnCart(ShoppingCart cart)
    {
        if (StoragePressed)
        {
            CartCargoView.Instance?.Open(cart.GetComponent<CartCargo>());
            return;
        }
        ClearPickup();
        if (UsePressed || cart.Rider == LocalAvatar && Keyboard.current?.spaceKey.wasPressedThisFrame == true)
            UseCart(cart, false, false);
        else if (cart.Driver == LocalAvatar && PrimaryPressed)
            UseCart(cart, false, true);
        if (localPlayer == null && cart.Driver == LocalAvatar)
            cart.SubmitInput(LocalAvatar, GrayboxPlayerController.ReadMoveInput(), Keyboard.current?.leftShiftKey.isPressed == true);
    }

    private void AimAndUse(PlayerMannequinCarry hands)
    {
        PickupItem next = null;
        mannequinTarget = null;
        finishTarget = null;
        cartTarget = null;
        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        var avatar = LocalAvatar;
        var scene = avatar != null ? avatar.gameObject.scene : gameObject.scene;
        if (StandingAtCaptive(ray.origin, avatar))
        {
            ClearPickup();
            return;
        }
        if (scene.GetPhysicsScene().Raycast(ray.origin, ray.direction, out RaycastHit hit, pickupDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
        {
            if (AimAtCaptiveOrPepper(hit, avatar))
            {
                ClearPickup();
                return;
            }
            if (FoodAllowed(scene, avatar) && AimAtFood(hit, ray, avatar)) return;
            next = ReadTargets(hit);
        }
        if (UseAimedTarget(hands)) return;
        if (next == null && !Aimed && FoodAllowed(scene, avatar) && AimAtThing(scene, ray, avatar)) return;
        SwitchTarget(next);
        if (target != null && UsePressed) PickUpTarget();
    }

    private bool FoodAllowed(Scene scene, PlayerAvatar avatar) => scene.name == SessionGameModes.GrandpaScene && avatar != null &&
        (localPlayer != null ? localPlayer.HouseRole == GrandpaRole.Pig : NetworkLobby.Instance?.Offline == true);

    private bool AimAtFood(RaycastHit hit, Ray ray, PlayerAvatar avatar)
    {
        var food = hit.collider.GetComponentInParent<GrandpaFood>();
        if (food == null || !CarryRules.FreeHands(avatar) || !food.CanPickUpFrom(ray)) return false;
        foodTarget = food;
        ClearPickup();
        if (!UsePressed || !food.LiftableBy(avatar)) return true;
        if (localPlayer != null) localPlayer.RequestGrandpaFoodPickup(food);
        else
        {
            offlineHeldFood = food;
            food.Take(avatar);
        }
        return true;
    }

    private bool Aimed => lockerPhotoTarget != null || bodyTarget != null || ballTarget != null || cartTarget != null || finishTarget != null ||
        lobbyTarget != null || doorTarget != null || monkeyTarget != null || mannequinTarget != null;

    private bool AimAtThing(Scene scene, Ray ray, PlayerAvatar avatar)
    {
        HouseThings things = HouseThings.ForScene(scene);
        if (things == null || !scene.GetPhysicsScene().Raycast(ray.origin, ray.direction, out RaycastHit hit, pickupDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
        var thing = hit.collider.GetComponentInParent<HouseThing>();
        if (thing != null && thing.Attached) thing = thing.Core;
        if (!things.CanGrab(avatar, thing, hit.point)) return false;
        thingTarget = thing;
        ClearPickup();
        if (!UsePressed) return true;
        if (localPlayer != null) localPlayer.RequestThingGrab(thing, hit.point);
        else things.Grab(avatar, thing.Index, hit.point);
        return true;
    }

    private PickupItem ReadTargets(RaycastHit hit)
    {
        var next = hit.collider.GetComponentInParent<PickupItem>();
        mannequinTarget = hit.collider.GetComponentInParent<ThrowableMannequin>();
        finishTarget = hit.collider.GetComponentInParent<RoundFinishStation>();
        cartTarget = hit.collider.GetComponentInParent<ShoppingCart>();
        monkeyTarget = hit.collider.GetComponentInParent<MonkeyToy>();
        lobbyTarget = hit.collider.GetComponentInParent<LobbyInteractable>();
        if (lobbyTarget is AirHockeyTable hockey && !hockey.IsTopHit(LocalAvatar, hit)) lobbyTarget = null;
        // Пока экран показывает видео, подсказка E не закрывает картинку: появляется только вплотную.
        if (lobbyTarget is LobbyMediaPlayer media && media.Kind == LobbyMediaKind.Video && media.State.Playing &&
            hit.distance > PlayingVideoReach) lobbyTarget = null;
        var proxyOwner = hit.collider.GetComponentInParent<RagdollColliderOwner>();
        bodyTarget = hit.collider.GetComponentInParent<PlayerBodyCarry>();
        if (bodyTarget != null && (!bodyTarget.IsDead || bodyTarget.GetComponent<PigCapture>()?.IsHeld == true)) bodyTarget = null;
        ballTarget = hit.collider.GetComponent<PlayerBallCollision>()?.Owner;
        lockerPhotoTarget = hit.collider.GetComponentInParent<LockerPhotoSlot>();
        doorTarget = hit.collider.GetComponentInParent<HouseDoor>();
        if (monkeyTarget == null && proxyOwner?.Owner != null) monkeyTarget = proxyOwner.Owner.GetComponent<MonkeyToy>();
        targetPoint = hit.point;
        return next;
    }

    private bool UseAimedTarget(PlayerMannequinCarry hands)
    {
        if (lockerPhotoTarget?.Image != null && UsePressed) LockerPhotoViewer.Open(lockerPhotoTarget.Image);
        else if (bodyTarget != null && UsePressed) GrabBody(bodyTarget);
        else if (ballTarget != null && UsePressed) GrabBall(ballTarget);
        else if (cartTarget != null && StoragePressed) CartCargoView.Instance?.Open(cartTarget.GetComponent<CartCargo>());
        else if (cartTarget != null && (UsePressed || Keyboard.current?.rKey.wasPressedThisFrame == true)) PushOrRideCart(cartTarget);
        else if (finishTarget != null && UsePressed) finishTarget.Press();
        else if (lobbyTarget != null && UsePressed) lobbyTarget.Interact(LocalAvatar);
        else if (doorTarget != null && LocalAvatar != null && UsePressed) HouseDoors.ForScene(LocalAvatar.gameObject.scene)?.Use(doorTarget, LocalAvatar);
        else if (monkeyTarget != null && !monkeyTarget.IsHeld && UsePressed) GrabMonkey(monkeyTarget);
        else if (mannequinTarget != null && !mannequinTarget.IsHeld && UsePressed) GrabMannequin(mannequinTarget, hands);
        else return false;
        return true;
    }

    private void GrabBody(PlayerBodyCarry body)
    {
        if (localPlayer != null) localPlayer.RequestBody(body);
        else body.Use(LocalAvatar);
    }

    private void GrabBall(PlayerBallForm ball)
    {
        if (localPlayer != null) localPlayer.RequestBallGrab(ball);
        else ball.Grab(LocalAvatar);
    }

    private void PushOrRideCart(ShoppingCart cart)
    {
        if (target != null) target.SetTargeted(false);
        target = null;
        UseCart(cart, Keyboard.current.rKey.wasPressedThisFrame, false);
    }

    private void GrabMonkey(MonkeyToy monkey)
    {
        if (localPlayer != null) localPlayer.RequestMonkeyGrab(monkey.GetComponent<NetworkMonkeyToy>());
        else monkey.TryGrab(LocalAvatar);
    }

    private void GrabMannequin(ThrowableMannequin mannequin, PlayerMannequinCarry hands)
    {
        var network = mannequin.GetComponent<NetworkThrowableMannequin>();
        if (localPlayer != null && network != null && network.isActiveAndEnabled)
            localPlayer.RequestMannequinGrab(network, targetPoint);
        else if (hands != null) mannequin.TryGrab(hands.GetComponent<PlayerAvatar>());
    }

    private void SwitchTarget(PickupItem next)
    {
        if (next == target) return;
        if (target != null) target.SetTargeted(false);
        target = next;
        if (target != null) target.SetTargeted(true);
    }

    private void PickUpTarget()
    {
        if (target.GetComponent<PhotoCameraPickup>() != null && PhotoCamera?.Owned == true) return;
        ClothingPickup clothing = target.GetComponent<ClothingPickup>();
        if (clothing != null && !clothing.CanCollect(gameObject)) return;
        PickupItem collected = target;
        collected.SetTargeted(false);
        target = null;
        NetworkPickup networkPickup = collected.GetComponent<NetworkPickup>();
        bool online = networkPickup != null && networkPickup.isActiveAndEnabled;
        if (localPlayer != null && online)
            localPlayer.RequestPickup(networkPickup, targetPoint);
        else if (!online)
            collected.PickUp(gameObject);
    }

    private void ClearPickup()
    {
        if (target != null) target.SetTargeted(false);
        target = null;
        mannequinTarget = null;
        finishTarget = null;
        cartTarget = null;
    }

    private void UseDoorsWithLoad()
    {
        var avatar = LocalAvatar;
        if (avatar == null) return;
        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (StandingAtCaptive(ray.origin, avatar)) return;
        if (!LookPast(avatar.gameObject.scene.GetPhysicsScene(), ray, SpringGrip.Of(avatar)?.Load, out RaycastHit hit)) return;
        if (AimAtCaptiveOrPepper(hit, avatar)) return;
        doorTarget = hit.collider.GetComponentInParent<HouseDoor>();
        if (doorTarget != null && UsePressed)
            HouseDoors.ForScene(avatar.gameObject.scene)?.Use(doorTarget, avatar);
    }

    private bool LookPast(PhysicsScene physics, Ray ray, Transform held, out RaycastHit nearest)
    {
        nearest = default;
        int count = physics.Raycast(ray.origin, ray.direction, lookHits, pickupDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = lookHits[i];
            if (held != null && hit.collider.transform.IsChildOf(held)) continue;
            if (found && hit.distance >= nearest.distance) continue;
            nearest = hit;
            found = true;
        }
        return found;
    }

    private bool StandingAtCaptive(Vector3 eye, PlayerAvatar avatar)
    {
        HouseExecutions executions = avatar != null ? HouseExecutions.ForScene(avatar.gameObject.scene) : null;
        if (executions == null) return false;
        for (int i = 0; i < executions.Count; i++)
        {
            ExecutionPoint place = executions.Point(i);
            int slot = place != null ? place.SlotAround(eye) : -1;
            if (slot < 0) continue;
            captiveTarget = place;
            captiveSlot = slot;
            return true;
        }
        return false;
    }

    private bool AimAtCaptiveOrPepper(RaycastHit hit, PlayerAvatar avatar)
    {
        if (avatar == null) return false;
        var place = hit.collider.GetComponentInParent<ExecutionPoint>();
        int slot = place != null ? place.SlotOf(hit.collider) : -1;
        if (slot >= 0)
        {
            captiveTarget = place;
            captiveSlot = slot;
            return true;
        }
        var pepper = hit.collider.GetComponentInParent<HousePepper>();
        if (pepper == null || !pepper.Available) return false;
        pepperTarget = pepper;
        if (!UsePressed || avatar.GetComponent<PigCapture>()?.HasPepper == true) return true;
        if (localPlayer != null) localPlayer.RequestPepper(pepper.Index);
        else HouseExecutions.ForScene(avatar.gameObject.scene)?.TakePepper(avatar, pepper.Index);
        return true;
    }

    private void ThrowPepper(PigCapture capture)
    {
        if (!capture.InHands || !capture.HasPepper || !UsePressed) return;
        if (localPlayer != null) localPlayer.RequestPepperThrow();
        else HouseExecutions.ForScene(capture.gameObject.scene)?.ThrowPepper(capture.GetComponent<PlayerAvatar>());
    }

    private void HoldRescue(PlayerAvatar avatar)
    {
        bool holding = captiveTarget != null && avatar != null && Keyboard.current?.eKey.isPressed == true;
        ExecutionPoint wanted = holding ? captiveTarget : null;
        int wantedSlot = holding ? captiveSlot : -1;
        if (wanted != rescuePlace || wantedSlot != rescueSlot)
        {
            if (rescuePlace != null) SendRescue(avatar, rescuePlace, rescueSlot, false);
            rescuePlace = wanted;
            rescueSlot = wantedSlot;
            nextRescueRequest = 0f;
        }
        if (rescuePlace == null || Time.unscaledTime < nextRescueRequest) return;
        PigCapture captive = rescuePlace.Occupant(rescueSlot);
        if (captive != null && captive.BeingRescued) return;
        nextRescueRequest = Time.unscaledTime + RescueRequestInterval;
        SendRescue(avatar, rescuePlace, rescueSlot, true);
    }

    private void SendRescue(PlayerAvatar avatar, ExecutionPoint place, int slot, bool holding)
    {
        if (avatar == null || place == null) return;
        HouseExecutions executions = HouseExecutions.ForScene(place.gameObject.scene);
        int index = executions != null ? executions.IndexOf(place) : -1;
        if (index < 0) return;
        if (localPlayer != null) localPlayer.RequestRescue(index, slot, holding);
        else executions.Rescue(avatar, index, slot, holding);
    }

    private void UseCart(ShoppingCart cart, bool sit, bool launch)
    {
        if (localPlayer != null) localPlayer.RequestCart(cart, sit, launch);
        else if (cart != null && LocalAvatar != null)
        {
            if (ShoppingCart.For(LocalAvatar) == cart) cart.Release(LocalAvatar, launch);
            else cart.TryUse(LocalAvatar, sit);
        }
    }

    private void LateUpdate()
    {
        if (hud == null) hud = GameHud.Find(this);
        if (hud == null) return;
        if (InputBlocked || LocalAvatar != null && LocalAvatar.GetComponent<PigCapture>()?.IsHeld == true)
        {
            hud.SetCrosshair(false);
            hud.HidePrompt();
            return;
        }
        hud.SetCrosshair(true);
        if (ShowBusyPrompt()) return;
        var heldFood = HeldFood;
        if (heldFood != null) ShowHeldFoodPrompt(heldFood);
        else if (HeldThing != null) ShowHeldThingPrompt(SpringGrip.Of(LocalAvatar));
        else if (thingTarget != null) hud.ShowPrompt(ThingTargetPrompt(thingTarget));
        else if (foodTarget != null && !foodTarget.IsEaten) hud.ShowPrompt(FoodTargetPrompt(foodTarget));
        else hud.ShowPrompt(target != null ? PickupPrompt(target) : AimPrompt());
    }

    private bool ShowBusyPrompt()
    {
        if (Hands?.GetComponent<PlayerKnockdown>()?.IsDown == true)
        {
            hud.ShowPrompt("You got knocked down! Getting up…");
            return true;
        }
        var cart = ShoppingCart.For(LocalAvatar);
        if (cart != null)
            hud.ShowPrompt(cart.Driver == LocalAvatar
                ? "W/S — push • A/D — steer • Shift — sprint\nLMB — launch • E — release • G — storage"
                : "You're riding! E / Space — hop out • G — storage");
        else if (PhotoCamera?.Equipped == true) hud.HidePrompt();
        else if (captiveTarget != null) ShowRescuePrompt();
        else if (pepperTarget != null)
            hud.ShowPrompt(HousePepper.Prompt(LocalAvatar != null && LocalAvatar.GetComponent<PigCapture>()?.HasPepper == true, GameLanguage.Code == "ru"));
        else return false;
        return true;
    }

    private void ShowRescuePrompt()
    {
        PigCapture captive = captiveTarget.Occupant(captiveSlot);
        string who = captive != null ? captive.GetComponent<NetworkPlayer>()?.ParticipantName : null;
        string rescue = captiveTarget.RescuePrompt(GameLanguage.Code == "ru");
        hud.ShowPrompt(string.IsNullOrWhiteSpace(who) ? rescue : who + "\n" + rescue,
            captive != null && captive.BeingRescued ? captive.RescueShare : (float?)null);
    }

    private void ShowHeldFoodPrompt(GrandpaFood heldFood)
    {
        bool russian = GameLanguage.Code == "ru";
        string drop = LetGoHint(russian);
        string title = heldFood.Portions(russian) + "\n";
        if (loadMotor?.LoadExhausted == true) ShowRecovery(title, russian);
        else if (eatingFood == heldFood)
        {
            // Во время укуса ключ на плашке остаётся ЛКМ (нажат), прогресс идёт под ним.
            float progress = localPlayer != null ? localPlayer.GrandpaFoodProgress : offlineEatingProgress;
            hud.ShowPrompt(title + EatHint(russian, true) + " · " + drop + NoiseHint(russian), progress);
        }
        else if (doorTarget != null && LocalAvatar != null)
            hud.ShowPrompt(HouseDoors.ForScene(LocalAvatar.gameObject.scene)?.Prompt(doorTarget) + " · " + drop);
        else
        {
            // Главное действие (есть) всегда первым в строке, чтобы ключ ЛКМ был на плашке.
            // Пояснение про вес уходит в нижнюю строку и не перекрывает его.
            string drag = heldFood.Dragged
                ? "\n" + (russian ? "Тяжело: не поднять, тащите по полу или зовите помощь" : "Heavy: drag it along the floor or get help") : "";
            hud.ShowPrompt(title + EatHint(russian, false) + SpillHint(heldFood, russian) + " · " + drop + drag + NoiseHint(russian));
        }
    }

    private static string EatHint(bool russian, bool eating) => eating
        ? russian ? "Зажать ЛКМ — едим…" : "Hold LMB — eating…"
        : russian ? "Зажать ЛКМ — есть" : "Hold LMB — eat";

    // Дед слышит чавканье: подсказываем, что сидя есть тише.
    private string NoiseHint(bool russian)
    {
        bool crouching = LocalAvatar?.GetComponent<GrayboxPlayerController>()?.IsCrouching == true;
        return "\n" + (crouching
            ? russian ? "Сидя едим тише, дед слышит хуже" : "Crouched: quieter, Grandpa hears less"
            : russian ? "Дед может услышать · Ctrl — присесть и есть тише" : "Grandpa may hear you · Ctrl — crouch to eat quieter");
    }

    private static string LetGoHint(bool russian) => russian ? "F — отпустить" : "F — let go";

    private void ShowRecovery(string title, bool russian) =>
        hud.ShowPrompt(title + (russian ? "Восстановление выносливости" : "Recovering stamina") + " · " + LetGoHint(russian),
            loadMotor.LoadRecoveryProgress);

    private void ShowHeldThingPrompt(SpringGrip grip)
    {
        bool russian = GameLanguage.Code == "ru";
        if (loadMotor?.LoadExhausted == true) ShowRecovery("", russian);
        else if (doorTarget != null && LocalAvatar != null)
            hud.ShowPrompt(HouseDoors.ForScene(LocalAvatar.gameObject.scene)?.Prompt(doorTarget) + " · " + LetGoHint(russian));
        else
        {
            string trouble = !grip.Budges ? russian ? "Не сдвинуть: позовите помощь" : "It won't budge: get help"
                : !grip.Lifted ? russian ? "Не поднять: тащите по полу или позовите помощь" : "Too heavy to lift: drag it or get help" : "";
            hud.ShowPrompt(trouble.Length > 0 ? trouble + "\n" + LetGoHint(russian) : LetGoHint(russian));
        }
    }

    private string ThingTargetPrompt(HouseThing thing)
    {
        bool russian = GameLanguage.Code == "ru";
        HouseThings things = HouseThings.ForScene(thing.gameObject.scene);
        if (things.GripOn(thing)?.Carriers.Count > 0) return russian ? "E — помочь нести" : "E — help carry";
        float strength = things.StrengthWith(LocalAvatar, thing);
        if (strength >= SpringGrip.LiftStrength) return russian ? "E — взять" : "E — grab";
        if (strength * GrandpaTuning.Current.carryDragShare >= SpringGrip.LiftStrength) return russian ? "E — тащить по полу" : "E — drag along the floor";
        return (russian ? "Слишком тяжело, нужна помощь" : "Too heavy, you need help") + "\n" + (russian ? "E — схватиться" : "E — grab hold");
    }

    private string FoodTargetPrompt(GrandpaFood food)
    {
        bool ru = GameLanguage.Code == "ru";
        string action;
        // E только берёт еду, есть нужно потом зажатой ЛКМ: говорим об этом сразу.
        string thenEat = ru ? " · потом зажать ЛКМ — есть" : " · then hold LMB to eat";
        if (!food.LiftableBy(LocalAvatar))
            action = (ru ? "Слишком тяжело для класса " : "Too heavy for ") + PigClassPreset.For(LocalAvatar)?.DisplayName
                + "\n" + (ru ? "Позовите на помощь свинку посильнее" : "Ask a stronger pig for help");
        else if (food.CarrierCount > 0) action = (ru ? "E — помочь нести" : "E — help carry") + thenEat;
        else if (!food.LiftsAlone(LocalAvatar)) action = (ru ? "E — тащить по полу" : "E — drag along the floor") + thenEat
                + "\n" + (ru ? "Тяжёлое: поднимите вместе с другом" : "Heavy: lift it together with a friend");
        else action = (ru ? "E — взять" : "E — grab") + thenEat;
        return food.Portions(ru) + "\n" + action;
    }

    private string AimPrompt()
    {
        if (LocalAvatar?.GetComponent<PlayerBallForm>()?.IsBall == true) return "Space / Ctrl — leave ball form";
        if (PlayerBodyCarry.ForHolder(LocalAvatar) != null) return cartTarget != null ? "E — place body in cart" : "E / RMB — put down body";
        if (PlayerBallForm.ForHolder(LocalAvatar) != null) return "LMB — throw player ball · E / RMB — put down";
        if (lockerPhotoTarget?.Image != null) return "E — enlarge photo";
        if (bodyTarget != null) return "E — carry body · put it in a loaded cart and bring it to the lift";
        if (ballTarget != null) return "E — pick up player ball";
        if (LocalAvatar?.GetComponent<PlayerLobbyHands>()?.Held != null) return "LMB — throw • RMB / E — put down";
        if (lobbyTarget != null) return lobbyTarget.Prompt(LocalAvatar);
        if (MonkeyHands?.Held != null)
            return "LMB — hit with monkey • RMB / E — release\nOne hit only · Stuns aggressive mannequins for 30 seconds";
        if (monkeyTarget != null && !monkeyTarget.IsHeld) return "E — grab monkey toy";
        if (cartTarget != null) return cartTarget.Speed > 3 ? "The cart is moving too fast" : "E — push cart • R — ride • G — storage";
        if (Hands?.Held != null) return "LMB — throw • RMB / E — release";
        if (mannequinTarget != null && !mannequinTarget.IsHeld) return "E — grab mannequin";
        if (finishTarget != null) return "Enter the freight lift together to finish the run";
        if (doorTarget != null && LocalAvatar != null) return HouseDoors.ForScene(LocalAvatar.gameObject.scene)?.Prompt(doorTarget);
        return null;
    }

    private string PickupPrompt(PickupItem item)
    {
        ClothingPickup clothing = item.GetComponent<ClothingPickup>();
        if (item.GetComponent<PhotoCameraPickup>() != null)
            return PhotoCamera?.Owned == true ? "You already have a camera" : "E — pick up camera · K — equip · P — album";
        if (clothing != null && !clothing.CanCollect(gameObject)) return "This clothing slot is already occupied";
        return "E — pick up: " + ClothingDefinition.ReadableName(clothing?.Clothing?.DisplayName ?? item.ItemName);
    }

    private void OnDisable()
    {
        captiveTarget = null;
        captiveSlot = -1;
        pepperTarget = null;
        HoldRescue(LocalAvatar);
        foodTarget = null;
        thingTarget = null;
        ResetFoodInteraction();
        ClearPickup();
        if (hud != null)
        {
            hud.SetCrosshair(false);
            hud.HidePrompt();
        }
    }
}
