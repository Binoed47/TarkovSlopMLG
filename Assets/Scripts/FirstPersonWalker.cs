using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class FirstPersonWalker : MonoBehaviour
{
    private const int CurrentTuningVersion = 11;

    [SerializeField, HideInInspector] private int tuningVersion;

    [Header("Movement & Inertia")]
    [SerializeField] private float walkSpeed = 2.95f;
    [SerializeField] private float sprintSpeed = 4.85f;
    [SerializeField] private float crouchSpeed = 1.55f;
    [SerializeField] private float strafeSpeedMultiplier = 0.85f;
    [SerializeField] private float backwardSpeedMultiplier = 0.72f;
    [SerializeField] private float leanSpeedMultiplier = 0.78f;
    [SerializeField] private float acceleration = 17f;
    [SerializeField] private float sprintAcceleration = 11.5f;
    [SerializeField] private float deceleration = 40f;
    [SerializeField] private float sprintDeceleration = 24f;
    [SerializeField] private float counterStrafeDeceleration = 52f;
    [SerializeField] private float overwalkDistance = 0.085f;
    [SerializeField] private float overwalkSpringFreq = 9.5f;
    [SerializeField] private float overwalkDamping = 0.56f;
    [SerializeField] private float gravity = -11.8f;

    [Header("Jump & Landing")]
    [SerializeField] private float jumpHeight = 1.32f;
    [SerializeField] private float landingSlowdownMultiplier = 0.55f;
    [SerializeField] private float landingPenaltyRecovery = 1.2f;
    [SerializeField] private float landingOmega = 8.0f;
    [SerializeField] private float landingZeta = 0.82f;
    [SerializeField] private float landingDipImpulse = 2.0f;

    [Header("Crouch (Squat)")]
    [SerializeField] private float standingHeight = 1.8f;
    [SerializeField] private float crouchHeight = 1.1f;
    [SerializeField] private float standingCameraY = 1.6f;
    [SerializeField] private float crouchCameraY = 0.95f;
    [SerializeField] private float crouchSmoothTime = 0.24f;

    [Header("Health")]
    [SerializeField] private float maxHealth = 440f;

    [Header("Stamina")]
    [SerializeField] private float maxStamina = 100f;
    [SerializeField] private float jumpStaminaCost = 22f;
    [SerializeField] private float sprintStaminaDrain = 14f;
    [SerializeField] private float staminaRegenRate = 18f;
    [SerializeField] private float lowStaminaThreshold = 0.15f;
    [SerializeField] private float staminaRegenDelay = 1.5f;
    [SerializeField] private float exhaustedRegenDelay = 2.0f;

    [Header("Look & Lean")]
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private float mouseSensitivity = 0.12f;
    [SerializeField] private float sprintSensitivityMultiplier = 0.65f;
    [SerializeField] private float lookSmoothness = 45f;
    [SerializeField] private float sprintLookSmoothness = 24f;
    [SerializeField] private float defaultFov = 75f;
    [SerializeField] private float sprintFovOffset = 2.5f;
    [SerializeField] private float maxPitch = 85f;
    [SerializeField] private float leanAngle = 7f;
    [SerializeField] private float leanYawAngle = 3.5f;
    [SerializeField] private float leanOffset = 0.65f;
    [SerializeField] private float leanForwardOffset = 0.1f;
    [SerializeField] private float leanDropOffset = 0.065f;
    [SerializeField] private float leanSmoothTime = 0.30f;

    [Header("Viewbob, Sway & Spring Rig")]
    [SerializeField] private float walkBobFrequency = 5.1f;
    [SerializeField] private float crouchBobFrequency = 3.7f;
    [SerializeField] private float runBobFrequency = 7.3f;
    [SerializeField] private float walkBobHorizontal = 0.048f;
    [SerializeField] private float walkBobVertical = 0.068f;
    [SerializeField] private float crouchBobHorizontal = 0.04f;
    [SerializeField] private float crouchBobVertical = 0.048f;
    [SerializeField] private float runBobHorizontal = 0.082f;
    [SerializeField] private float runBobVertical = 0.108f;
    [SerializeField] private float runBobForward = 0.026f;
    [SerializeField] private float walkBobRoll = 0.2f;
    [SerializeField] private float runBobRoll = 0.55f;
    [SerializeField] private float walkBobPitch = 0.35f;
    [SerializeField] private float runBobPitch = 0.75f;
    [SerializeField] private float runForwardLeanPitch = 0.35f;
    [SerializeField] private float walkBobYaw = 0.15f;
    [SerializeField] private float runBobYaw = 0.55f;
    [SerializeField] private float posSpringFreq = 11.5f;
    [SerializeField] private float posDampingRatio = 0.88f;
    [SerializeField] private float rotSpringFreq = 10.5f;
    [SerializeField] private float rotDampingRatio = 0.88f;

    private readonly RaycastHit[] rayHits = new RaycastHit[4];

    private CharacterController controller;
    private Camera cameraComponent;
    private float baseFov = 60f;

    private Vector3 currentHorizontalVelocity;
    private Vector3 prevHorizontalVelocity;
    private Vector3 smoothedLocalAccel;

    private Vector3 springPos;
    private Vector3 springPosVel;
    private Vector3 springRot;
    private Vector3 springRotVel;

    private float verticalVelocity;
    private float preLandVerticalVelocity;
    private float airTime;
    private bool wasAirborne;
    private bool isCrouching;
    private bool wasCrouching;
    private bool isSprinting;
    private float landingPenaltyFactor = 1f;
    private float landingStepSign = 1f;

    private float targetYaw;
    private float currentYaw;
    private float prevYaw;
    private float currentTurnRateDeg;
    private float targetPitch;
    private float currentPitch;

    private float bobTimer;
    private float takeoffBobPhase;
    private float jumpTakeoffSpeed = 5.58f;
    private float breathTimer;
    private float smoothedExhaustion;
    private float moveBlend;
    private float moveBlendVelocity;
    private float sprintBlend;
    private float sprintBlendVelocity;
    private float crouchBlend;
    private float crouchBlendVelocity;
    private float groundedBlend = 1f;
    private float groundedBlendVelocity;

    private float currentLean;
    private float leanVelocity;

    private float landingOffsetY;
    private float landingVelocityY;

    private float currentHealth;
    private float currentStamina;
    private float staminaRegenCooldown;
    private bool sprintExhaustedLock;
    private bool wasMovingHorizontally;
    private bool hadMoveInput;
    private Vector3 overwalkOffset;
    private Vector3 overwalkVel;
    private Vector2 lastLookDelta;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public float HealthNormalized => maxHealth > 0f ? currentHealth / maxHealth : 0f;
    public bool IsDead => currentHealth <= 0f;
    public float StaminaNormalized => maxStamina > 0f ? currentStamina / maxStamina : 0f;
    public float StanceHeightNormalized => 1f - Mathf.Clamp01(crouchBlend);
    public bool IsLowStamina => StaminaNormalized < lowStaminaThreshold;

    public float MoveBlend => moveBlend;
    public float SprintBlend => sprintBlend;
    public float CrouchBlend => crouchBlend;
    public float BobTimer => bobTimer;
    public float LandingOffsetY => landingOffsetY;
    public float CurrentLean => currentLean;
    public bool IsSprinting => isSprinting;
    public Vector2 LastLookDelta => lastLookDelta;
    public float ExternalSensitivityScale { get; set; } = 1f;
    public float ExternalFovOffset { get; set; } = 0f;
    public Vector3 ExternalCameraAngles { get; set; }

    public void AddCameraRecoil(float pitchUpDeg, float yawDeg, float rollImpulse)
    {
        targetPitch = Mathf.Clamp(targetPitch - pitchUpDeg, -maxPitch, maxPitch);
        targetYaw += yawDeg;
        springRotVel.x -= pitchUpDeg * 7f;
        springRotVel.z += rollImpulse;
    }

    private void OnValidate()
    {
        if (tuningVersion < CurrentTuningVersion)
            ApplyTarkovDefaults();
    }

    [ContextMenu("Reset to Tarkov Defaults")]
    public void ApplyTarkovDefaults()
    {
        walkSpeed = 2.95f;
        sprintSpeed = 4.85f;
        crouchSpeed = 1.55f;
        strafeSpeedMultiplier = 0.85f;
        backwardSpeedMultiplier = 0.72f;
        leanSpeedMultiplier = 0.78f;
        acceleration = 17f;
        sprintAcceleration = 11.5f;
        deceleration = 40f;
        sprintDeceleration = 24f;
        counterStrafeDeceleration = 52f;
        overwalkDistance = 0.085f;
        overwalkSpringFreq = 9.5f;
        overwalkDamping = 0.56f;
        gravity = -11.8f;

        jumpHeight = 1.32f;
        landingSlowdownMultiplier = 0.55f;
        landingPenaltyRecovery = 1.2f;
        landingOmega = 8.0f;
        landingZeta = 0.82f;
        landingDipImpulse = 2.0f;

        standingHeight = 1.8f;
        crouchHeight = 1.1f;
        standingCameraY = 1.6f;
        crouchCameraY = 0.95f;
        crouchSmoothTime = 0.24f;

        maxHealth = 440f;

        maxStamina = 100f;
        jumpStaminaCost = 22f;
        sprintStaminaDrain = 14f;
        staminaRegenRate = 18f;
        lowStaminaThreshold = 0.15f;
        staminaRegenDelay = 1.5f;
        exhaustedRegenDelay = 2.0f;

        mouseSensitivity = 0.12f;
        sprintSensitivityMultiplier = 0.65f;
        lookSmoothness = 45f;
        sprintLookSmoothness = 24f;
        defaultFov = 75f;
        sprintFovOffset = 2.5f;
        maxPitch = 85f;
        leanAngle = 7f;
        leanYawAngle = 3.5f;
        leanOffset = 0.65f;
        leanForwardOffset = 0.1f;
        leanDropOffset = 0.065f;
        leanSmoothTime = 0.30f;

        walkBobFrequency = 5.1f;
        crouchBobFrequency = 3.7f;
        runBobFrequency = 7.3f;
        walkBobHorizontal = 0.048f;
        walkBobVertical = 0.068f;
        crouchBobHorizontal = 0.04f;
        crouchBobVertical = 0.048f;
        runBobHorizontal = 0.082f;
        runBobVertical = 0.108f;
        runBobForward = 0.026f;
        walkBobRoll = 0.2f;
        runBobRoll = 0.55f;
        walkBobPitch = 0.35f;
        runBobPitch = 0.75f;
        runForwardLeanPitch = 0.35f;
        walkBobYaw = 0.15f;
        runBobYaw = 0.55f;
        posSpringFreq = 11.5f;
        posDampingRatio = 0.88f;
        rotSpringFreq = 10.5f;
        rotDampingRatio = 0.88f;

        tuningVersion = CurrentTuningVersion;
    }

    private void Awake()
    {
        if (tuningVersion < CurrentTuningVersion)
            ApplyTarkovDefaults();

        controller = GetComponent<CharacterController>();
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
        if (cameraTransform != null)
        {
            cameraComponent = cameraTransform.GetComponent<Camera>();
            if (cameraComponent != null)
            {
                if (cameraComponent.nearClipPlane > 0.05f)
                    cameraComponent.nearClipPlane = 0.03f;
                cameraComponent.fieldOfView = defaultFov;
            }
            baseFov = defaultFov;
        }

        targetYaw = transform.eulerAngles.y;
        currentYaw = targetYaw;
        prevYaw = currentYaw;
        jumpTakeoffSpeed = Mathf.Sqrt(2f * -gravity * jumpHeight);
        currentHealth = maxHealth;
        currentStamina = maxStamina;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void TakeDamage(float amount)
    {
        if (IsDead)
            return;

        currentHealth = Mathf.Max(0f, currentHealth - amount);
        springRotVel.x -= 14f;
        springRotVel.z += Random.Range(-14f, 14f);
        if (IsDead)
        {
            Debug.Log("Player died");
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void Update()
    {
        if (IsDead)
            return;

        float dt = Time.deltaTime;
        HandleLook(dt);
        bool effectivelyGrounded = HandleMove(dt);
        HandleCameraMotion(dt, effectivelyGrounded);
    }

    private void HandleLook(float dt)
    {
        if (Mouse.current != null && cameraTransform != null)
        {
            float activeSens = mouseSensitivity * Mathf.Lerp(1f, sprintSensitivityMultiplier, sprintBlend) * ExternalSensitivityScale;
            Vector2 delta = Mouse.current.delta.ReadValue() * activeSens;
            lastLookDelta = delta;
            targetYaw += delta.x;
            targetPitch = Mathf.Clamp(targetPitch - delta.y, -maxPitch, maxPitch);
        }
        else
        {
            lastLookDelta = Vector2.zero;
        }

        prevYaw = currentYaw;
        float activeLookSmooth = Mathf.Lerp(lookSmoothness, sprintLookSmoothness, sprintBlend);
        float lookLerp = 1f - Mathf.Exp(-activeLookSmooth * dt);
        currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, lookLerp);
        currentPitch = Mathf.Lerp(currentPitch, targetPitch, lookLerp);
        currentTurnRateDeg = Mathf.Abs(Mathf.DeltaAngle(prevYaw, currentYaw)) / Mathf.Max(dt, 0.0001f);
        transform.rotation = Quaternion.Euler(0f, currentYaw, 0f);
    }

    private bool HandleMove(float dt)
    {
        bool grounded = controller.isGrounded;
        if (grounded)
        {
            if (wasAirborne)
            {
                float impact01 = Mathf.Clamp01(-preLandVerticalVelocity / 8.5f);
                landingPenaltyFactor = Mathf.Min(
                    landingPenaltyFactor,
                    Mathf.Lerp(1f, landingSlowdownMultiplier, impact01));
                landingVelocityY -= landingDipImpulse * Mathf.Max(0.4f, impact01);
                springRotVel.x += 16f * Mathf.Max(0.35f, impact01);
                landingStepSign *= -1f;
                springRotVel.z += landingStepSign * 4.5f * impact01;
                wasAirborne = false;
            }
            airTime = 0f;
            preLandVerticalVelocity = 0f;
        }
        else
        {
            airTime += dt;
            if (verticalVelocity < preLandVerticalVelocity)
                preLandVerticalVelocity = verticalVelocity;
            if (airTime >= 0.08f)
                wasAirborne = true;
        }

        bool effectivelyGrounded = grounded || (airTime < 0.08f && verticalVelocity <= 0f);
        landingPenaltyFactor = Mathf.MoveTowards(landingPenaltyFactor, 1f, landingPenaltyRecovery * dt);

        Vector2 rawInput = Vector2.zero;
        if (Keyboard.current != null)
        {
            if (Keyboard.current.wKey.isPressed) rawInput.y += 1f;
            if (Keyboard.current.sKey.isPressed) rawInput.y -= 1f;
            if (Keyboard.current.dKey.isPressed) rawInput.x += 1f;
            if (Keyboard.current.aKey.isPressed) rawInput.x -= 1f;
        }

        bool wantCrouch = Keyboard.current != null &&
                          (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.cKey.isPressed);
        bool keepCrouchedForCeiling = !wantCrouch && (isCrouching || crouchBlend > 0.05f) && HasCeilingObstacle();
        isCrouching = effectivelyGrounded && (wantCrouch || keepCrouchedForCeiling);

        if (isCrouching != wasCrouching)
        {
            springPosVel.y -= isCrouching ? 0.28f : 0.15f;
            springRotVel.x += 10f;
            wasCrouching = isCrouching;
        }

        bool wantSprint = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
        if (!wantSprint)
            sprintExhaustedLock = false;

        bool movingForward = rawInput.y > 0.1f;
        bool canSprint = isSprinting ? currentStamina > 0f : (!IsLowStamina && !sprintExhaustedLock);
        isSprinting = effectivelyGrounded && !isCrouching && wantSprint && movingForward && canSprint;

        bool isMovingHorizontally = rawInput.sqrMagnitude > 0.01f || currentHorizontalVelocity.sqrMagnitude > 0.05f;
        if (isMovingHorizontally && !wasMovingHorizontally && currentStamina < maxStamina)
            staminaRegenCooldown = Mathf.Max(staminaRegenCooldown, staminaRegenDelay);
        wasMovingHorizontally = isMovingHorizontally;

        if (isSprinting)
        {
            currentStamina = Mathf.Max(0f, currentStamina - sprintStaminaDrain * dt);
            staminaRegenCooldown = Mathf.Max(
                staminaRegenCooldown,
                currentStamina <= 0f ? exhaustedRegenDelay : staminaRegenDelay);
            if (currentStamina <= 0f)
            {
                isSprinting = false;
                sprintExhaustedLock = true;
            }
        }
        else if (effectivelyGrounded)
        {
            if (staminaRegenCooldown > 0f)
                staminaRegenCooldown = Mathf.Max(0f, staminaRegenCooldown - dt);
            else
                currentStamina = Mathf.Min(maxStamina, currentStamina + staminaRegenRate * dt);
        }

        crouchBlend = Mathf.SmoothDamp(crouchBlend, isCrouching ? 1f : 0f, ref crouchBlendVelocity, crouchSmoothTime);
        controller.height = Mathf.Lerp(standingHeight, crouchHeight, crouchBlend);
        controller.center = new Vector3(0f, controller.height * 0.5f, 0f);

        prevHorizontalVelocity = currentHorizontalVelocity;

        if (effectivelyGrounded)
        {
            bool hasGroundNormal = TryGetGroundNormal(out Vector3 groundNormal, out float slopeAngle);
            bool onSteepSlope = hasGroundNormal && slopeAngle > controller.slopeLimit;

            Vector2 input = rawInput;
            if (isSprinting)
                input.x *= 0.55f;
            input = Vector2.ClampMagnitude(input, 1f);

            float fbScale = input.y >= 0f ? 1f : Mathf.Lerp(1f, backwardSpeedMultiplier, -input.y);
            float lateralRatio = input.sqrMagnitude > 0.0001f ? Mathf.Abs(input.x) / input.magnitude : 0f;
            float dirMultiplier = isSprinting ? 1f : Mathf.Lerp(fbScale, strafeSpeedMultiplier * fbScale, lateralRatio);
            float leanSpeedFactor = Mathf.Lerp(1f, leanSpeedMultiplier, Mathf.Abs(currentLean));
            float fatigueFactor = Mathf.Lerp(0.88f, 1f, Mathf.Clamp01(StaminaNormalized / Mathf.Max(lowStaminaThreshold, 0.01f)));

            float baseSpeed = isCrouching ? crouchSpeed : (isSprinting ? sprintSpeed : walkSpeed);
            float speed = baseSpeed * dirMultiplier * leanSpeedFactor * fatigueFactor * landingPenaltyFactor;
            Vector3 targetVelocity = (transform.right * input.x + transform.forward * input.y) * speed;

            if (hasGroundNormal && slopeAngle > 0.5f && !onSteepSlope && targetVelocity.sqrMagnitude > 0.001f)
                targetVelocity = Vector3.ProjectOnPlane(targetVelocity, groundNormal).normalized * targetVelocity.magnitude;

            float rate;
            if (targetVelocity.sqrMagnitude <= 0.01f)
                rate = Mathf.Lerp(deceleration, sprintDeceleration, sprintBlend);
            else if (currentHorizontalVelocity.sqrMagnitude > 0.01f &&
                     Vector3.Dot(currentHorizontalVelocity.normalized, targetVelocity.normalized) < 0.5f)
                rate = counterStrafeDeceleration;
            else
                rate = isSprinting ? sprintAcceleration : acceleration;
            currentHorizontalVelocity = Vector3.MoveTowards(currentHorizontalVelocity, targetVelocity, rate * dt);

            if (onSteepSlope)
            {
                Vector3 slideDir = Vector3.ProjectOnPlane(Vector3.down, groundNormal).normalized;
                currentHorizontalVelocity += slideDir * (8f * dt);
            }

            if (sprintBlend > 0.1f && currentTurnRateDeg > 140f)
            {
                float bleed = Mathf.Clamp01((currentTurnRateDeg - 140f) / 360f) * 2.4f * sprintBlend * dt;
                currentHorizontalVelocity *= Mathf.Max(0.5f, 1f - bleed);
            }

            if (verticalVelocity < 0f)
                verticalVelocity = -4.5f;

            bool jumpPressed = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
            if (jumpPressed && !isCrouching && !onSteepSlope && !IsLowStamina)
            {
                verticalVelocity = Mathf.Sqrt(2f * -gravity * jumpHeight);
                jumpTakeoffSpeed = verticalVelocity;
                takeoffBobPhase = bobTimer;
                currentStamina = Mathf.Max(0f, currentStamina - jumpStaminaCost);
                staminaRegenCooldown = Mathf.Max(
                    staminaRegenCooldown,
                    currentStamina <= 0f ? exhaustedRegenDelay : staminaRegenDelay);
                if (currentStamina <= 0f)
                {
                    isSprinting = false;
                    sprintExhaustedLock = true;
                }
                wasAirborne = true;
                airTime = 0.08f;
            }
        }

        verticalVelocity += gravity * dt;

        Vector3 localAccel = effectivelyGrounded
            ? Vector3.ClampMagnitude(
                transform.InverseTransformDirection(
                    (currentHorizontalVelocity - prevHorizontalVelocity) / Mathf.Max(dt, 0.0001f)),
                35f)
            : Vector3.zero;
        float accelLerp = 1f - Mathf.Exp(-12f * dt);
        smoothedLocalAccel = Vector3.Lerp(smoothedLocalAccel, localAccel, accelLerp);

        Vector3 overwalkDelta = Vector3.zero;
        if (effectivelyGrounded)
        {
            bool hasMoveInput = rawInput.sqrMagnitude > 0.01f;
            if (!hasMoveInput && hadMoveInput && currentHorizontalVelocity.magnitude > 0.6f)
            {
                float speed01 = Mathf.Clamp01(currentHorizontalVelocity.magnitude / Mathf.Max(walkSpeed, 0.01f));
                Vector3 stopDir = currentHorizontalVelocity.normalized;
                overwalkVel += stopDir * (overwalkDistance * overwalkSpringFreq * 1.9f * speed01);
                springPosVel.z += 0.11f * speed01;
                springRotVel.x += 1.8f * speed01;
            }
            hadMoveInput = hasMoveInput;

            if (hasMoveInput)
            {
                overwalkOffset = Vector3.zero;
                overwalkVel = Vector3.zero;
            }
            else if (overwalkOffset.sqrMagnitude > 0.000001f || overwalkVel.sqrMagnitude > 0.00001f)
            {
                float stepDt = Mathf.Min(dt, 0.033f);
                Vector3 prevOverwalk = overwalkOffset;
                float owOmega2 = overwalkSpringFreq * overwalkSpringFreq;
                float owDamp = 2f * overwalkDamping * overwalkSpringFreq;
                Vector3 owAccel = -owOmega2 * overwalkOffset - owDamp * overwalkVel;
                overwalkVel += owAccel * stepDt;
                overwalkOffset += overwalkVel * stepDt;
                overwalkDelta = overwalkOffset - prevOverwalk;
            }
        }
        else
        {
            hadMoveInput = false;
            overwalkOffset = Vector3.zero;
            overwalkVel = Vector3.zero;
        }

        Vector3 move = currentHorizontalVelocity;
        move.y = verticalVelocity;
        controller.Move(move * dt + overwalkDelta);

        return effectivelyGrounded;
    }

    private void HandleCameraMotion(float dt, bool effectivelyGrounded)
    {
        if (cameraTransform == null)
            return;

        float springDt = Mathf.Min(dt, 0.033f);

        float activeSpeed = isCrouching ? crouchSpeed : (isSprinting ? sprintSpeed : walkSpeed);
        float targetMoveBlend = (effectivelyGrounded && activeSpeed > 0.01f)
            ? Mathf.Clamp01(currentHorizontalVelocity.magnitude / activeSpeed)
            : 0f;
        float moveSmooth = effectivelyGrounded ? 0.16f : 0.42f;
        float sprintSmooth = effectivelyGrounded ? 0.26f : 0.50f;
        moveBlend = Mathf.SmoothDamp(moveBlend, targetMoveBlend, ref moveBlendVelocity, moveSmooth);
        sprintBlend = Mathf.SmoothDamp(
            sprintBlend,
            (effectivelyGrounded && isSprinting) ? 1f : 0f,
            ref sprintBlendVelocity,
            sprintSmooth);
        groundedBlend = Mathf.SmoothDamp(
            groundedBlend,
            effectivelyGrounded ? 1f : 0f,
            ref groundedBlendVelocity,
            0.18f);

        Vector3 targetPos = Vector3.zero;
        Vector3 targetRot = Vector3.zero;

        if (moveBlend > 0.005f)
        {
            float baseFreq = Mathf.Lerp(walkBobFrequency, crouchBobFrequency, crouchBlend);
            float freq = Mathf.Lerp(baseFreq, runBobFrequency, sprintBlend);
            bobTimer += dt * freq * Mathf.Lerp(0.55f, 1f, moveBlend) * Mathf.Lerp(0.30f, 1f, groundedBlend);

            float hAmp = Mathf.Lerp(Mathf.Lerp(walkBobHorizontal, crouchBobHorizontal, crouchBlend), runBobHorizontal, sprintBlend) * moveBlend;
            float vAmp = Mathf.Lerp(Mathf.Lerp(walkBobVertical, crouchBobVertical, crouchBlend), runBobVertical, sprintBlend) * moveBlend;
            float zAmp = runBobForward * sprintBlend * moveBlend;
            float rollAmp = Mathf.Lerp(walkBobRoll, runBobRoll, sprintBlend) * moveBlend;
            float pitchAmp = Mathf.Lerp(walkBobPitch, runBobPitch, sprintBlend) * moveBlend;
            float yawAmp = Mathf.Lerp(walkBobYaw, runBobYaw, sprintBlend) * moveBlend;

            float s = Mathf.Sin(bobTimer);
            float upArc = s * s;
            float s2 = Mathf.Sin(bobTimer * 2f);

            float gaitY = upArc - 0.18f * (1f - upArc) + 0.12f * s2;
            float gaitX = s + 0.12f * s * s * s;
            float delayedNod = Mathf.Cos(bobTimer * 2f - 0.45f);

            targetPos = new Vector3(gaitX * hAmp, gaitY * vAmp, s2 * zAmp);
            targetRot = new Vector3(
                -0.5f * delayedNod * pitchAmp + runForwardLeanPitch * sprintBlend * moveBlend,
                Mathf.Cos(bobTimer) * yawAmp,
                -gaitX * rollAmp);
        }

        float fwdAccel = smoothedLocalAccel.z;
        targetPos.z -= fwdAccel * 0.001f;
        targetPos.y -= Mathf.Max(0f, -fwdAccel) * 0.0006f;
        targetRot.x -= fwdAccel * 0.035f;

        float airFactor = 1f - groundedBlend;
        float vNorm = Mathf.Clamp(verticalVelocity / Mathf.Max(jumpTakeoffSpeed, 0.01f), -1.35f, 1f);
        float airSpeed01 = sprintSpeed > 0.01f ? Mathf.Clamp01(currentHorizontalVelocity.magnitude / sprintSpeed) : 0f;
        targetPos.y += vNorm * 0.045f * airFactor;
        targetPos.z += airSpeed01 * 0.024f * airFactor;
        targetPos.x += Mathf.Sin(bobTimer) * 0.018f * airSpeed01 * airFactor;
        targetRot.x += -vNorm * 1.5f * airFactor;
        targetRot.z += -Mathf.Sin(takeoffBobPhase) * 0.4f * Mathf.Max(0f, vNorm) * airSpeed01 * airFactor;

        float targetExhaustion = 1f - StaminaNormalized;
        smoothedExhaustion = Mathf.Lerp(smoothedExhaustion, targetExhaustion, 1f - Mathf.Exp(-3f * dt));
        breathTimer += dt * Mathf.Lerp(1.4f, 4.2f, smoothedExhaustion) * (Mathf.PI * 2f * 0.16f);
        float breathWave = Mathf.Sin(breathTimer);
        float breathCos = Mathf.Cos(breathTimer * 0.5f);
        targetPos.y += breathWave * Mathf.Lerp(0.005f, 0.022f, smoothedExhaustion);
        targetRot.x += breathWave * Mathf.Lerp(0.16f, 0.75f, smoothedExhaustion);
        targetRot.z += breathCos * 0.35f * smoothedExhaustion;

        float posOmega2 = posSpringFreq * posSpringFreq;
        float posDamp = 2f * posDampingRatio * posSpringFreq;
        Vector3 posAccel = -posOmega2 * (springPos - targetPos) - posDamp * springPosVel;
        springPosVel += posAccel * springDt;
        springPos += springPosVel * springDt;

        float rotOmega2 = rotSpringFreq * rotSpringFreq;
        float rotDamp = 2f * rotDampingRatio * rotSpringFreq;
        Vector3 rotAccel = -rotOmega2 * (springRot - targetRot) - rotDamp * springRotVel;
        springRotVel += rotAccel * springDt;
        springRot += springRotVel * springDt;

        float landAccel = -landingOmega * landingOmega * landingOffsetY - 2f * landingZeta * landingOmega * landingVelocityY;
        landingVelocityY += landAccel * springDt;
        landingOffsetY += landingVelocityY * springDt;

        float leanInput = 0f;
        if (!isSprinting && Keyboard.current != null)
        {
            if (Keyboard.current.qKey.isPressed) leanInput += 1f;
            if (Keyboard.current.eKey.isPressed) leanInput -= 1f;
        }
        currentLean = Mathf.SmoothDamp(currentLean, leanInput, ref leanVelocity, leanSmoothTime);

        float baseCamY = Mathf.Lerp(standingCameraY, crouchCameraY, crouchBlend);
        Vector3 headPivotLocal = new Vector3(0f, baseCamY + landingOffsetY, 0f) + springPos;
        Vector3 leanLocalOffset = new Vector3(
            -currentLean * leanOffset,
            -Mathf.Abs(currentLean) * leanDropOffset,
            Mathf.Abs(currentLean) * leanForwardOffset);

        float leanClearance = 1f;
        if (Mathf.Abs(currentLean) > 0.005f)
            leanClearance = ComputeLeanClearance(headPivotLocal, leanLocalOffset);

        leanLocalOffset *= leanClearance;
        float effectiveLean = currentLean * leanClearance;

        cameraTransform.localPosition = headPivotLocal + leanLocalOffset;
        cameraTransform.localRotation = Quaternion.Euler(
            currentPitch + springRot.x - landingOffsetY * 10f + ExternalCameraAngles.x,
            springRot.y - effectiveLean * leanYawAngle + ExternalCameraAngles.y,
            springRot.z + effectiveLean * leanAngle + ExternalCameraAngles.z);

        if (cameraComponent != null)
            cameraComponent.fieldOfView = baseFov + sprintFovOffset * sprintBlend * moveBlend + ExternalFovOffset;
    }

    private bool TryGetGroundNormal(out Vector3 normal, out float slopeAngle)
    {
        float radius = controller.radius * 0.9f;
        Vector3 origin = transform.position + Vector3.up * (controller.radius + 0.1f);
        int hitCount = Physics.SphereCastNonAlloc(origin, radius, Vector3.down, rayHits, 0.35f, ~0, QueryTriggerInteraction.Ignore);

        float closestDist = float.MaxValue;
        bool found = false;
        normal = Vector3.up;
        slopeAngle = 0f;

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = rayHits[i].collider;
            if (col == null || col.transform == transform || col.transform.IsChildOf(transform))
                continue;
            if (rayHits[i].distance < closestDist)
            {
                closestDist = rayHits[i].distance;
                normal = rayHits[i].normal;
                slopeAngle = Vector3.Angle(normal, Vector3.up);
                found = true;
            }
        }
        return found;
    }

    private bool HasCeilingObstacle()
    {
        float radius = controller.radius * 0.85f;
        Vector3 bottom = transform.position + controller.center - Vector3.up * (controller.height * 0.5f);
        Vector3 origin = bottom + Vector3.up * (radius + 0.05f);
        float castDist = Mathf.Max(0.01f, standingHeight - (radius * 2f + 0.05f));
        int hitCount = Physics.SphereCastNonAlloc(origin, radius, Vector3.up, rayHits, castDist, ~0, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = rayHits[i].collider;
            if (col != null && col.transform != transform && !col.transform.IsChildOf(transform))
                return true;
        }
        return false;
    }

    private float ComputeLeanClearance(Vector3 headPivotLocal, Vector3 leanLocalOffset)
    {
        Vector3 start = transform.TransformPoint(headPivotLocal);
        Vector3 end = transform.TransformPoint(headPivotLocal + leanLocalOffset);
        Vector3 delta = end - start;
        float dist = delta.magnitude;
        if (dist <= 0.001f)
            return 1f;

        int hitCount = Physics.SphereCastNonAlloc(start, 0.15f, delta / dist, rayHits, dist, ~0, QueryTriggerInteraction.Ignore);
        float minHitDist = dist;
        for (int i = 0; i < hitCount; i++)
        {
            Collider col = rayHits[i].collider;
            if (col == null || col.transform == transform || col.transform.IsChildOf(transform))
                continue;
            if (rayHits[i].distance < minHitDist)
                minHitDist = rayHits[i].distance;
        }
        return Mathf.Clamp01((minHitDist - 0.03f) / dist);
    }
}
