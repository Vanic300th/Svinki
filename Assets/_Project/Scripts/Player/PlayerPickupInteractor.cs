using UnityEngine;
using UnityEngine.InputSystem;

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
    private GrandpaFood offlineHeldFood;
    private GrandpaFood eatingFood;
    private GrayboxPlayerController foodMotor;
    private readonly RaycastHit[] lookHits = new RaycastHit[16];
    private int foodDropFrame = -1;
    private float offlineEatingProgress;
    private GrandpaFood spillChecked;
    private bool spillRoom;
    private float nextSpillCheck;
    private const float SpillCheckInterval = .2f;
    private const float CarryFoodSpeed = .75f;
    private const float EatFoodSpeed = .45f;
    private GrandpaFood HeldFood => localPlayer != null ? localPlayer.HeldGrandpaFood : offlineHeldFood;
    internal bool FoodUsesF => HeldFood != null || foodDropFrame == Time.frameCount;

    private bool InputBlocked => EmoteWheel.BlocksInput || PlayerChat.BlocksInput ||
        NetworkLobby.Instance != null && !NetworkLobby.Instance.InputAllowed;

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
        var avatar = LocalAvatar;
        bool canCarry = CanCarryFood(avatar);
        if (offlineHeldFood != null && (!offlineHeldFood.isActiveAndEnabled || !canCarry || !offlineHeldFood.IsHeldBy(avatar) ||
                offlineHeldFood.Lost(avatar)))
            ReleaseOfflineFood();

        UpdateTargets();
        HoldRescue(avatar);
        var held = HeldFood;
        var motor = held != null && canCarry ? avatar.GetComponent<GrayboxPlayerController>() : null;
        bool canUseFood = held != null && canCarry && !InputBlocked;
        bool dropping = canUseFood && Keyboard.current?.fKey.wasPressedThisFrame == true;
        bool spilling = canUseFood && !dropping && held.CanSpill && Mouse.current?.rightButton.wasPressedThisFrame == true;
        bool eating = canUseFood && !dropping && !spilling && motor?.FoodExhausted != true && Mouse.current?.leftButton.isPressed == true;
        SetEatingFood(eating ? held : null);
        if (dropping)
        {
            foodDropFrame = Time.frameCount;
            if (localPlayer != null) localPlayer.RequestGrandpaFoodDrop(held);
            else if (held.TryDrop(avatar)) offlineHeldFood = null;
            if (HeldFood == null) motor = null;
        }
        if (spilling)
        {
            if (localPlayer != null) localPlayer.RequestGrandpaFoodSpill(held);
            else if (held.TrySpill(avatar)) offlineHeldFood = null;
            if (HeldFood == null) motor = null;
        }
        if (eating && localPlayer == null)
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
                    motor = null;
                }
            }
        }
        SetFoodMovement(motor, (eating ? EatFoodSpeed : CarryFoodSpeed) * (held != null ? held.CarrySpeed(avatar) : 1f),
            held != null ? held.Effort : 1f);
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

    private static bool CanCarryFood(PlayerAvatar avatar) => avatar != null && avatar.isActiveAndEnabled && avatar.IsAlive &&
        avatar.GetComponent<PlayerKnockdown>()?.IsDown != true && avatar.GetComponent<PlayerBallForm>()?.IsBall != true &&
        avatar.GetComponent<PigCapture>()?.IsHeld != true;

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

    private void SetFoodMovement(GrayboxPlayerController motor, float multiplier, float effort)
    {
        if (foodMotor != null && foodMotor != motor)
        {
            foodMotor.FoodSpeedMultiplier = 1f;
            foodMotor.FoodEffort = 1f;
        }
        foodMotor = motor;
        if (motor == null) return;
        motor.FoodSpeedMultiplier = multiplier;
        motor.FoodEffort = effort;
    }

    private void ResetFoodInteraction()
    {
        SetEatingFood(null);
        ReleaseOfflineFood();
        SetFoodMovement(null, 1f, 1f);
    }

    private void UpdateTargets()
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
        if (InputBlocked)
        {
            ClearPickup();
            return;
        }
        var capture = LocalAvatar != null ? LocalAvatar.GetComponent<PigCapture>() : null;
        if (capture != null && capture.IsHeld)
        {
            ClearPickup();
            ThrowPepper(capture);
            return;
        }
        if (HeldFood != null)
        {
            ClearPickup();
            UseDoorsWithFood();
            return;
        }
        var hands = Hands;
        if (LocalAvatar?.GetComponent<PlayerBallForm>()?.IsBall == true)
        {
            ClearPickup();
            return;
        }
        if (hands != null && hands.GetComponent<PlayerKnockdown>()?.IsDown == true)
        {
            if (target != null) target.SetTargeted(false);
            target = null;
            mannequinTarget = null;
            finishTarget = null;
            cartTarget = null;
            return;
        }
        var cart = ShoppingCart.For(LocalAvatar);
        var carriedBall = PlayerBallForm.ForHolder(LocalAvatar);
        if (carriedBall != null)
        {
            ClearPickup();
            bool thrown = Mouse.current?.leftButton.wasPressedThisFrame == true;
            if (thrown || Mouse.current?.rightButton.wasPressedThisFrame == true || Keyboard.current?.eKey.wasPressedThisFrame == true)
            {
                if (localPlayer != null) localPlayer.RequestBallRelease(carriedBall, thrown);
                else carriedBall.Release(LocalAvatar, thrown);
            }
            return;
        }
        var carriedBody = PlayerBodyCarry.ForHolder(LocalAvatar);
        if (carriedBody != null)
        {
            ClearPickup();
            Ray carryRay = playerCamera.ViewportPointToRay(new Vector3(.5f, .5f, 0));
            var physics = LocalAvatar.gameObject.scene.GetPhysicsScene();
            if (physics.Raycast(carryRay.origin, carryRay.direction, out var carryHit, pickupDistance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                cartTarget = carryHit.collider.GetComponentInParent<ShoppingCart>();
            else cartTarget = null;
            if (Keyboard.current?.eKey.wasPressedThisFrame == true || Mouse.current?.rightButton.wasPressedThisFrame == true)
            {
                if (localPlayer != null) localPlayer.RequestBody(carriedBody, cartTarget);
                else carriedBody.Use(LocalAvatar, cartTarget);
            }
            return;
        }
        var lobbyHands = LocalAvatar?.GetComponent<PlayerLobbyHands>();
        if (lobbyHands?.Held != null)
        {
            if (target != null) target.SetTargeted(false);
            target = null;
            mannequinTarget = null;
            finishTarget = null;
            cartTarget = null;
            if (Mouse.current?.leftButton.wasPressedThisFrame == true) lobbyHands.Release(true);
            else if (Mouse.current?.rightButton.wasPressedThisFrame == true || Keyboard.current?.eKey.wasPressedThisFrame == true)
                lobbyHands.Release(false);
            return;
        }
        if (cart != null && Keyboard.current?.gKey.wasPressedThisFrame == true)
        {
            CartCargoView.Instance?.Open(cart.GetComponent<CartCargo>());
            return;
        }
        if (cart != null)
        {
            if (target != null) target.SetTargeted(false);
            target = null;
            mannequinTarget = null;
            finishTarget = null;
            cartTarget = null;
            if (Keyboard.current?.eKey.wasPressedThisFrame == true || cart.Rider == LocalAvatar && Keyboard.current?.spaceKey.wasPressedThisFrame == true)
                UseCart(cart, false, false);
            else if (cart.Driver == LocalAvatar && Mouse.current?.leftButton.wasPressedThisFrame == true)
                UseCart(cart, false, true);
            if (localPlayer == null && cart.Driver == LocalAvatar)
                cart.SubmitInput(LocalAvatar, GrayboxPlayerController.ReadMoveInput(), Keyboard.current?.leftShiftKey.isPressed == true);
            return;
        }
        if (PhotoCamera?.Equipped == true)
        {
            if (target != null) target.SetTargeted(false);
            target = null;
            mannequinTarget = null;
            finishTarget = null;
            cartTarget = null;
            if (Mouse.current?.leftButton.wasPressedThisFrame == true) PhotoCamera.Shoot();
            else if (Mouse.current?.rightButton.wasPressedThisFrame == true || Keyboard.current?.eKey.wasPressedThisFrame == true)
                PhotoCamera.Stow();
            return;
        }
        if (MonkeyHands?.Held != null)
        {
            if (target != null) target.SetTargeted(false);
            target = null;
            mannequinTarget = null;
            finishTarget = null;
            cartTarget = null;
            if (Mouse.current?.leftButton.wasPressedThisFrame == true) MonkeyHands.Swing();
            else if (Mouse.current?.rightButton.wasPressedThisFrame == true || Keyboard.current?.eKey.wasPressedThisFrame == true)
                MonkeyHands.Release();
            return;
        }
        if (hands != null && hands.Held != null)
        {
            if (target != null) target.SetTargeted(false);
            target = null;
            mannequinTarget = null;
            finishTarget = null;
            cartTarget = null;
            if (Mouse.current?.leftButton.wasPressedThisFrame == true) hands.Release(true);
            else if (Mouse.current?.rightButton.wasPressedThisFrame == true || Keyboard.current?.eKey.wasPressedThisFrame == true)
                hands.Release(false);
            return;
        }
        PickupItem next = null;
        mannequinTarget = null;
        finishTarget = null;
        cartTarget = null;
        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        var avatar = LocalAvatar;
        var scene = avatar != null ? avatar.gameObject.scene : gameObject.scene;
        bool canPickUpFood = scene.name == SessionGameModes.GrandpaScene && avatar != null &&
            (localPlayer != null ? localPlayer.HouseRole == GrandpaRole.Pig : NetworkLobby.Instance?.Offline == true);

        var physicsScene = scene.GetPhysicsScene();
        if (StandingAtCaptive(ray.origin, avatar))
        {
            ClearPickup();
            return;
        }
        if (physicsScene.Raycast(ray.origin, ray.direction, out RaycastHit hit, pickupDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
        {
            if (AimAtCaptiveOrPepper(hit, avatar))
            {
                ClearPickup();
                return;
            }
            if (canPickUpFood)
            {
                var food = hit.collider.GetComponentInParent<GrandpaFood>();
                if (food != null && CarryRules.FreeHands(avatar) && food.CanPickUpFrom(ray))
                {
                    foodTarget = food;
                    ClearPickup();
                    if (Keyboard.current?.eKey.wasPressedThisFrame == true && food.LiftableBy(avatar))
                    {
                        if (localPlayer != null) localPlayer.RequestGrandpaFoodPickup(food);
                        else
                        {
                            offlineHeldFood = food;
                            food.Take(avatar);
                        }
                    }
                    return;
                }
            }
            next = hit.collider.GetComponentInParent<PickupItem>();
            mannequinTarget = hit.collider.GetComponentInParent<ThrowableMannequin>();
            finishTarget = hit.collider.GetComponentInParent<RoundFinishStation>();
            cartTarget = hit.collider.GetComponentInParent<ShoppingCart>();
            monkeyTarget = hit.collider.GetComponentInParent<MonkeyToy>();
            lobbyTarget = hit.collider.GetComponentInParent<LobbyInteractable>();
            if (lobbyTarget is AirHockeyTable hockey && !hockey.IsTopHit(LocalAvatar, hit)) lobbyTarget = null;
            var proxyOwner = hit.collider.GetComponentInParent<RagdollColliderOwner>();
            bodyTarget = hit.collider.GetComponentInParent<PlayerBodyCarry>();
            if (bodyTarget != null && (!bodyTarget.IsDead || bodyTarget.GetComponent<PigCapture>()?.IsHeld == true)) bodyTarget = null;
            ballTarget = hit.collider.GetComponent<PlayerBallCollision>()?.Owner;
            lockerPhotoTarget = hit.collider.GetComponentInParent<LockerPhotoSlot>();
            doorTarget = hit.collider.GetComponentInParent<HouseDoor>();
            if (monkeyTarget == null && proxyOwner?.Owner != null) monkeyTarget = proxyOwner.Owner.GetComponent<MonkeyToy>();
            targetPoint = hit.point;
        }

        if (lockerPhotoTarget?.Image != null && Keyboard.current?.eKey.wasPressedThisFrame == true)
        {
            LockerPhotoViewer.Open(lockerPhotoTarget.Image);
            return;
        }
        if (bodyTarget != null && Keyboard.current?.eKey.wasPressedThisFrame == true)
        {
            if (localPlayer != null) localPlayer.RequestBody(bodyTarget);
            else bodyTarget.Use(LocalAvatar);
            return;
        }
        if (ballTarget != null && Keyboard.current?.eKey.wasPressedThisFrame == true)
        {
            if (localPlayer != null) localPlayer.RequestBallGrab(ballTarget);
            else ballTarget.Grab(LocalAvatar);
            return;
        }
        if (cartTarget != null && Keyboard.current?.gKey.wasPressedThisFrame == true)
        {
            CartCargoView.Instance?.Open(cartTarget.GetComponent<CartCargo>());
            return;
        }
        if (cartTarget != null && (Keyboard.current?.eKey.wasPressedThisFrame == true || Keyboard.current?.rKey.wasPressedThisFrame == true))
        {
            if (target != null) target.SetTargeted(false);
            target = null;
            UseCart(cartTarget, Keyboard.current.rKey.wasPressedThisFrame, false);
            return;
        }
        if (finishTarget != null && Keyboard.current?.eKey.wasPressedThisFrame == true)
        {
            finishTarget.Press();
            return;
        }
        if (lobbyTarget != null && Keyboard.current?.eKey.wasPressedThisFrame == true)
        {
            lobbyTarget.Interact(LocalAvatar);
            return;
        }
        if (doorTarget != null && LocalAvatar != null && Keyboard.current?.eKey.wasPressedThisFrame == true)
        {
            HouseDoors.ForScene(LocalAvatar.gameObject.scene)?.Use(doorTarget, LocalAvatar);
            return;
        }

        if (monkeyTarget != null && !monkeyTarget.IsHeld && Keyboard.current?.eKey.wasPressedThisFrame == true)
        {
            if (localPlayer != null) localPlayer.RequestMonkeyGrab(monkeyTarget.GetComponent<NetworkMonkeyToy>());
            else monkeyTarget.TryGrab(LocalAvatar);
            return;
        }
        if (mannequinTarget != null && !mannequinTarget.IsHeld && Keyboard.current?.eKey.wasPressedThisFrame == true)
        {
            var network = mannequinTarget.GetComponent<NetworkThrowableMannequin>();
            if (localPlayer != null && network != null && network.isActiveAndEnabled)
                localPlayer.RequestMannequinGrab(network, targetPoint);
            else if (hands != null) mannequinTarget.TryGrab(hands.GetComponent<PlayerAvatar>());
            return;
        }

        if (next != target)
        {
            if (target != null) target.SetTargeted(false);
            target = next;
            if (target != null) target.SetTargeted(true);
        }

        if (target != null && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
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
    }

    private void ClearPickup()
    {
        if (target != null) target.SetTargeted(false);
        target = null;
        mannequinTarget = null;
        finishTarget = null;
        cartTarget = null;
    }

    private void UseDoorsWithFood()
    {
        var avatar = LocalAvatar;
        if (avatar == null) return;
        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (StandingAtCaptive(ray.origin, avatar)) return;
        if (!LookPast(avatar.gameObject.scene.GetPhysicsScene(), ray, HeldFood, out RaycastHit hit)) return;
        if (AimAtCaptiveOrPepper(hit, avatar)) return;
        doorTarget = hit.collider.GetComponentInParent<HouseDoor>();
        if (doorTarget != null && Keyboard.current?.eKey.wasPressedThisFrame == true)
            HouseDoors.ForScene(avatar.gameObject.scene)?.Use(doorTarget, avatar);
    }

    private bool LookPast(PhysicsScene physics, Ray ray, GrandpaFood held, out RaycastHit nearest)
    {
        nearest = default;
        int count = physics.Raycast(ray.origin, ray.direction, lookHits, pickupDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = lookHits[i];
            if (held != null && hit.collider.transform.IsChildOf(held.transform)) continue;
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
        if (Keyboard.current?.eKey.wasPressedThisFrame != true || avatar.GetComponent<PigCapture>()?.HasPepper == true) return true;
        if (localPlayer != null) localPlayer.RequestPepper(pepper.Index);
        else HouseExecutions.ForScene(avatar.gameObject.scene)?.TakePepper(avatar, pepper.Index);
        return true;
    }

    private void ThrowPepper(PigCapture capture)
    {
        if (!capture.InHands || !capture.HasPepper || Keyboard.current?.eKey.wasPressedThisFrame != true) return;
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
        if (Hands?.GetComponent<PlayerKnockdown>()?.IsDown == true)
        {
            hud.ShowPrompt("You got knocked down! Getting up…");
            return;
        }
        var cart = ShoppingCart.For(LocalAvatar);
        if (cart != null)
        {
            hud.ShowPrompt(cart.Driver == LocalAvatar
                ? "W/S — push • A/D — steer • Shift — sprint\nLMB — launch • E — release • G — storage"
                : "You're riding! E / Space — hop out • G — storage");
            return;
        }
        if (PhotoCamera?.Equipped == true)
        {
            hud.HidePrompt();
            return;
        }
        if (captiveTarget != null)
        {
            PigCapture captive = captiveTarget.Occupant(captiveSlot);
            string who = captive != null ? captive.GetComponent<NetworkPlayer>()?.ParticipantName : null;
            string rescue = captiveTarget.RescuePrompt(GameLanguage.Code == "ru");
            hud.ShowPrompt(string.IsNullOrWhiteSpace(who) ? rescue : who + "\n" + rescue,
                captive != null && captive.BeingRescued ? captive.RescueShare : (float?)null);
            return;
        }
        if (pepperTarget != null)
        {
            hud.ShowPrompt(HousePepper.Prompt(LocalAvatar != null && LocalAvatar.GetComponent<PigCapture>()?.HasPepper == true, GameLanguage.Code == "ru"));
            return;
        }
        var heldFood = HeldFood;
        if (heldFood != null)
        {
            bool russian = GameLanguage.Code == "ru";
            string drop = heldFood.OnSpring ? (russian ? "F — отпустить" : "F — let go") : (russian ? "F — выбросить" : "F — drop");
            string title = heldFood.Portions(russian) + "\n";
            if (foodMotor?.FoodExhausted == true)
                hud.ShowPrompt(title + (russian ? "Восстановление выносливости" : "Recovering stamina") + " · " + drop,
                    foodMotor.FoodRecoveryProgress);
            else if (eatingFood == heldFood)
            {
                float progress = localPlayer != null ? localPlayer.GrandpaFoodProgress : offlineEatingProgress;
                hud.ShowPrompt(title + drop, progress);
            }
            else if (doorTarget != null && LocalAvatar != null)
                hud.ShowPrompt(title + HouseDoors.ForScene(LocalAvatar.gameObject.scene)?.Prompt(doorTarget) + " · " + drop);
            else
            {
                string drag = heldFood.Dragged
                    ? (russian ? "Не поднять: тащите по полу или позовите помощь" : "Too heavy to lift: drag it or get help") + "\n" : "";
                hud.ShowPrompt(title + drag + (russian ? "Удерживайте ЛКМ — съесть" : "Hold LMB to eat") + SpillHint(heldFood, russian) + " · " + drop);
            }
            return;
        }
        if (foodTarget != null && !foodTarget.IsEaten)
        {
            bool ru = GameLanguage.Code == "ru";
            string action;
            if (!foodTarget.LiftableBy(LocalAvatar))
                action = (ru ? "Слишком тяжело: " : "Too heavy for: ") + PigClassPreset.For(LocalAvatar)?.DisplayName;
            else if (foodTarget.OnSpring && foodTarget.CarrierCount > 0) action = ru ? "E — помочь нести" : "E — help carry";
            else if (!foodTarget.LiftsAlone(LocalAvatar)) action = ru ? "E — тащить по полу" : "E — drag along the floor";
            else action = ru ? "E — подобрать" : "E — pick up";
            hud.ShowPrompt(foodTarget.Portions(ru) + "\n" + action);
            return;
        }
        string text = null;
        if (LocalAvatar?.GetComponent<PlayerBallForm>()?.IsBall == true) text = "Space / Ctrl — leave ball form";
        else if (PlayerBodyCarry.ForHolder(LocalAvatar) != null)
            text = cartTarget != null ? "E — place body in cart" : "E / RMB — put down body";
        else if (PlayerBallForm.ForHolder(LocalAvatar) != null) text = "LMB — throw player ball · E / RMB — put down";
        else if (lockerPhotoTarget?.Image != null) text = "E — enlarge photo";
        else if (bodyTarget != null) text = "E — carry body · put it in a loaded cart and bring it to the lift";
        else if (ballTarget != null) text = "E — pick up player ball";
        else if (LocalAvatar?.GetComponent<PlayerLobbyHands>()?.Held != null)
            text = "LMB — throw • RMB / E — put down";
        else if (lobbyTarget != null)
            text = lobbyTarget.Prompt(LocalAvatar);
        else if (MonkeyHands?.Held != null)
            text = "LMB — hit with monkey • RMB / E — release\nOne hit only · Stuns aggressive mannequins for 30 seconds";
        else if (monkeyTarget != null && !monkeyTarget.IsHeld)
            text = "E — grab monkey toy";
        else if (cartTarget != null)
            text = cartTarget.Speed > 3 ? "The cart is moving too fast" : "E — push cart • R — ride • G — storage";
        else if (Hands?.Held != null)
            text = "LMB — throw • RMB / E — release";
        else if (mannequinTarget != null && !mannequinTarget.IsHeld)
            text = "E — grab mannequin";
        else if (finishTarget != null)
            text = "Enter the freight lift together to finish the run";
        else if (doorTarget != null && LocalAvatar != null)
            text = HouseDoors.ForScene(LocalAvatar.gameObject.scene)?.Prompt(doorTarget);
        if (target != null)
        {
            ClothingPickup clothing = target.GetComponent<ClothingPickup>();
            if (target.GetComponent<PhotoCameraPickup>() != null)
                text = PhotoCamera?.Owned == true ? "You already have a camera" : "E — pick up camera · K — equip · P — album";
            else if (clothing != null && !clothing.CanCollect(gameObject))
                text = "This clothing slot is already occupied";
            else
                text = "E — pick up: " + ClothingDefinition.ReadableName(clothing?.Clothing?.DisplayName ?? target.ItemName);
        }
        hud.ShowPrompt(text);
    }

    private void OnDisable()
    {
        captiveTarget = null;
        captiveSlot = -1;
        pepperTarget = null;
        HoldRescue(LocalAvatar);
        foodTarget = null;
        ResetFoodInteraction();
        if (target != null) target.SetTargeted(false);
        target = null;
        mannequinTarget = null;
        finishTarget = null;
        cartTarget = null;
        if (hud != null)
        {
            hud.SetCrosshair(false);
            hud.HidePrompt();
        }
    }
}
