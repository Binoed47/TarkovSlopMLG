using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class WeaponController : MonoBehaviour
{
    private const int CurrentWeaponTuningVersion = 5;

    private enum WeaponState
    {
        Idle,
        Drawing,
        Holstering,
        Holstered,
        CheckingMag,
        Reloading
    }

    [SerializeField, HideInInspector] private int weaponTuningVersion;

    [Header("References")]
    [SerializeField] private FirstPersonWalker walker;
    [SerializeField] private PlayerHUD hud;
    [SerializeField] private Transform weaponModel;
    [SerializeField] private Transform magTransform;
    [SerializeField] private Transform boltTransform;
    [SerializeField] private Transform triggerTransform;
    [SerializeField] private Transform barrelTransform;
    [SerializeField] private Transform sightLensTransform;
    [SerializeField] private WeaponHandsIK handsIK;
    [SerializeField] private GameObject bulletPrefab;

    [Header("Poses")]
    [SerializeField] private Vector3 hipPosition = new Vector3(0.145f, -0.195f, 0.25f);
    [SerializeField] private Vector3 adsPosition = new Vector3(0f, -0.179f, 0.10f);
    [SerializeField] private Vector3 adsFineOffset = Vector3.zero;
    [SerializeField] private float adsEyeRelief = 0.17f;
    [SerializeField] private Vector3 sprintPosOffset = new Vector3(-0.06f, -0.045f, -0.03f);
    [SerializeField] private Vector3 sprintEulerOffset = new Vector3(10f, -32f, 18f);

    [Header("Fire & Ammo")]
    [SerializeField] private int magCapacity = 30;
    [SerializeField] private int currentAmmo = 30;
    [SerializeField] private float roundsPerMinute = 650f;
    [SerializeField] private bool fullAuto = true;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip gunshotClip;
    [SerializeField] private AudioClip magCheckClip;
    [SerializeField] private AudioClip magInsertClip;
    [SerializeField] private AudioClip reloadClip;
    [SerializeField] private AudioClip shellCasingClip;
    [SerializeField] private float gunshotVolume = 0.8f;
    [SerializeField] private float foleyVolume = 0.7f;
    [SerializeField] private float shellVolume = 0.45f;

    [Header("Weapon Sway")]
    [SerializeField] private float swayPositionAmount = 0.03f;
    [SerializeField] private Vector3 swayMaxPosition = new Vector3(0.20f, 0.16f, 0f);
    [SerializeField] private float swayRotationAmount = 10f;
    [SerializeField] private Vector3 swayMaxRotation = new Vector3(35f, 45f, 35f);
    [SerializeField] private float swaySmooth = 9f;
    [SerializeField] private float adsSwayMultiplier = 0.18f;

    [Header("Jiggle / Breathing")]
    [SerializeField] private bool jiggleEnabled = true;
    [SerializeField] private float jiggleFrequency = 1.6f;
    [SerializeField] private Vector3 jigglePosAmplitude = new Vector3(0.0018f, 0.0024f, 0.0008f);
    [SerializeField] private Vector3 jiggleRotAmplitude = new Vector3(0.28f, 0.22f, 0.35f);
    [SerializeField] private float jiggleAdsMultiplier = 0.25f;
    [SerializeField] private float jiggleMoveMultiplier = 1.8f;

    [Header("Recoil")]
    [SerializeField] private float recoilKickBack = 0.048f;
    [SerializeField] private float recoilPitchWeapon = 5.6f;
    [SerializeField] private float recoilCameraPitch = 0.85f;
    [SerializeField] private float recoilCameraYaw = 0.36f;
    [SerializeField] private float recoilSpringFreq = 26f;
    [SerializeField] private float recoilDamping = 0.42f;
    [SerializeField] private float shoulderSpringFreq = 9.5f;
    [SerializeField] private float shoulderDamping = 0.50f;
    [SerializeField] private float recoilBounceKick = 1.25f;
    [SerializeField] private float recoilBurstScale = 0.25f;
    [SerializeField] private float recoilSideBias = 0.22f;

    private WeaponState state = WeaponState.Idle;
    private float stateTimer;
    private bool magEstimateShown;
    private bool magCheckCanceling;
    private Vector3 cancelStartMagOffset;
    private Quaternion cancelStartMagRot;
    private bool actionBeatDone;
    private bool reloadSwappedAmmo;
    private bool reloadWasEmpty;

    private Vector3 magRestPos;
    private Quaternion magRestRot;
    private Vector3 boltRestPos;
    private Quaternion triggerRestRot;

    private GameObject topBulletVisual;
    private Light muzzleLight;
    private float muzzleFlashTimer;

    private float fireCooldown;
    private float boltCycleTimer;
    private bool boltLockedOpen;
    private bool dryFireShown;
    private float currentTriggerAngle;

    private float adsBlend;
    private float adsBlendVel;
    private Vector3 swayPos;
    private Vector3 swayRot;

    private Vector3 recoilPos;
    private Vector3 recoilPosVel;
    private Vector3 recoilRot;
    private Vector3 recoilRotVel;
    private Vector3 shoulderPos;
    private Vector3 shoulderPosVel;
    private Vector3 shoulderRot;
    private Vector3 shoulderRotVel;
    private int consecutiveShots;
    private float burstResetTimer;
    private float camRecoilRecoverPitch;

    private Vector3 animPosOffset;
    private Vector3 animRotOffset;
    private Vector3 camAnimRotOffset;
    private Vector3 smoothedAnimPos;
    private Vector3 smoothedAnimRot;
    private Vector3 smoothedCamAnimRot;

    private float targetMagHandWeight;
    private float targetBoltHandWeight;
    private float smoothedMagHandWeight;
    private float smoothedBoltHandWeight;

    private const float DrawDuration = 0.78f;
    private const float HolsterDuration = 0.36f;
    private const float MagCheckDuration = 1.98f;
    private const float TacticalReloadDuration = 1.85f;
    private const float EmptyReloadDuration = 2.28f;
    private const float BoltPullDistance = 0.055f;
    private const float BoltGrabStart = 1.22f;
    private const float BoltGrabDuration = 0.94f;
    private const int BoltGrabKeyframeCount = 120;

    private static readonly AnimationCurve DrawHoistCurve = new AnimationCurve(
        new Keyframe(0.00f, -0.05f, 0.0f, 0.4f),
        new Keyframe(0.08f, 0.00f, 1.2f, 2.8f),
        new Keyframe(0.28f, 1.09f, 0.9f, -0.35f),
        new Keyframe(0.42f, 0.97f, -0.3f, 0.15f),
        new Keyframe(0.56f, 1.01f, 0.08f, -0.05f),
        new Keyframe(0.72f, 1.00f, 0.0f, 0.0f));

    private static readonly AnimationCurve HolsterCurve = new AnimationCurve(
        new Keyframe(0.00f, 0.00f, 0.0f, -0.6f),
        new Keyframe(0.07f, -0.06f, -0.2f, 1.2f),
        new Keyframe(0.24f, 0.72f, 3.8f, 3.2f),
        new Keyframe(0.36f, 1.00f, 0.0f, 0.0f));

    private static readonly AnimationCurve MagCantCurve = new AnimationCurve(
        new Keyframe(0.00f, 0.00f, 0.0f, 0.0f),
        new Keyframe(0.06f, -0.08f, 0.0f, 2.4f),
        new Keyframe(0.22f, 1.08f, 0.6f, -0.2f),
        new Keyframe(0.38f, 0.98f, -0.1f, 0.0f),
        new Keyframe(0.78f, 1.03f, 0.05f, -0.05f),
        new Keyframe(1.28f, 0.96f, -0.1f, -0.35f),
        new Keyframe(1.56f, 1.05f, 0.5f, -0.8f),
        new Keyframe(1.70f, 0.88f, -2.4f, -1.6f),
        new Keyframe(1.82f, -0.04f, -0.4f, 0.2f),
        new Keyframe(1.98f, 0.00f, 0.0f, 0.0f));

    private static readonly AnimationCurve ReloadCantCurve = new AnimationCurve(
        new Keyframe(0.00f, 0.00f, 0.0f, 0.0f),
        new Keyframe(0.05f, -0.08f, 0.0f, 2.8f),
        new Keyframe(0.14f, 1.08f, 0.7f, -0.2f),
        new Keyframe(0.28f, 0.94f, -0.2f, 0.0f),
        new Keyframe(0.44f, 1.05f, 0.1f, -0.1f),
        new Keyframe(0.62f, 0.90f, -0.6f, 0.6f),
        new Keyframe(0.70f, 1.12f, 0.4f, -0.8f),
        new Keyframe(0.84f, 0.45f, -3.2f, -2.4f),
        new Keyframe(0.93f, -0.05f, -0.5f, 0.25f),
        new Keyframe(1.00f, 0.00f, 0.0f, 0.0f));

    private static readonly AnimationCurve BoltGrabWeightCurve;
    private static readonly AnimationCurve BoltPullCurve;
    private static readonly AnimationCurve BoltHandLiftCurve;
    private static readonly AnimationCurve BoltHandCurlCurve;
    private static readonly AnimationCurve BoltWeaponPitchCurve;
    private static readonly AnimationCurve BoltWeaponRollCurve;
    private static readonly AnimationCurve BoltWeaponZCurve;

    private float boltGrabPull;
    private float boltGrabLift;
    private float boltGrabCurl;
    private bool boltGrabPlayedRelease;

    static WeaponController()
    {
        Keyframe[] wKeys = new Keyframe[BoltGrabKeyframeCount];
        Keyframe[] pKeys = new Keyframe[BoltGrabKeyframeCount];
        Keyframe[] lKeys = new Keyframe[BoltGrabKeyframeCount];
        Keyframe[] cKeys = new Keyframe[BoltGrabKeyframeCount];
        Keyframe[] wpKeys = new Keyframe[BoltGrabKeyframeCount];
        Keyframe[] wrKeys = new Keyframe[BoltGrabKeyframeCount];
        Keyframe[] wzKeys = new Keyframe[BoltGrabKeyframeCount];

        for (int i = 0; i < BoltGrabKeyframeCount; i++)
        {
            float u = i / (float)(BoltGrabKeyframeCount - 1);

            float w;
            if (u < 0.06f) w = 0f;
            else if (u < 0.24f) w = EaseInOutCubic((u - 0.06f) / 0.18f);
            else if (u < 0.72f) w = 1f;
            else if (u < 0.80f) w = 1f - 0.28f * EaseInOutCubic((u - 0.72f) / 0.08f);
            else w = 0.72f * (1f - EaseInOutCubic((u - 0.80f) / 0.20f));

            float pull;
            if (u < 0.30f) pull = 0f;
            else if (u < 0.36f) pull = 0.06f * EaseInOutCubic((u - 0.30f) / 0.06f);
            else if (u < 0.56f) pull = 0.06f + 0.94f * EaseInOutCubic((u - 0.36f) / 0.20f);
            else if (u < 0.68f) pull = 1f + Mathf.Sin((u - 0.56f) / 0.12f * Mathf.PI) * 0.025f;
            else if (u < 0.75f) pull = 1f - EaseInOutCubic((u - 0.68f) / 0.07f);
            else if (u < 0.81f) pull = -0.05f * Mathf.Sin((u - 0.75f) / 0.06f * Mathf.PI);
            else pull = 0f;

            float lift;
            if (u < 0.24f) lift = Mathf.Sin((u / 0.24f) * Mathf.PI) * 0.032f;
            else if (u < 0.68f) lift = -0.004f * Mathf.Sin(((u - 0.24f) / 0.44f) * Mathf.PI);
            else if (u < 0.96f) lift = Mathf.Sin(((u - 0.68f) / 0.28f) * Mathf.PI) * 0.026f;
            else lift = 0f;

            float curl;
            if (u < 0.18f) curl = Mathf.Lerp(42f, 22f, EaseInOutCubic(u / 0.18f));
            else if (u < 0.30f) curl = Mathf.Lerp(22f, 68f, EaseOutBack((u - 0.18f) / 0.12f));
            else if (u < 0.64f) curl = 68f + Mathf.Sin(((u - 0.30f) / 0.34f) * Mathf.PI) * 8f;
            else if (u < 0.76f) curl = Mathf.Lerp(68f, 24f, EaseInOutCubic((u - 0.64f) / 0.12f));
            else curl = Mathf.Lerp(24f, 42f, EaseInOutCubic((u - 0.76f) / 0.24f));

            float wPitch = (u < 0.30f) ? -1.4f * Mathf.Sin((u / 0.30f) * Mathf.PI)
                         : (u < 0.68f) ? 3.8f * pull
                         : (u < 0.84f) ? -2.2f * Mathf.Sin(((u - 0.68f) / 0.16f) * Mathf.PI)
                         : 0f;
            float wRoll = (u < 0.24f) ? 4.5f * EaseInOutCubic(u / 0.24f)
                        : (u < 0.68f) ? 4.5f + 2.8f * pull
                        : 7.3f * (1f - EaseInOutCubic((u - 0.68f) / 0.32f));
            float wZ = (u < 0.68f) ? -0.016f * pull
                     : (u < 0.82f) ? 0.012f * Mathf.Sin(((u - 0.68f) / 0.14f) * Mathf.PI)
                     : 0f;

            wKeys[i] = new Keyframe(u, w);
            pKeys[i] = new Keyframe(u, pull);
            lKeys[i] = new Keyframe(u, lift);
            cKeys[i] = new Keyframe(u, curl);
            wpKeys[i] = new Keyframe(u, wPitch);
            wrKeys[i] = new Keyframe(u, wRoll);
            wzKeys[i] = new Keyframe(u, wZ);
        }

        BoltGrabWeightCurve = new AnimationCurve(wKeys);
        BoltPullCurve = new AnimationCurve(pKeys);
        BoltHandLiftCurve = new AnimationCurve(lKeys);
        BoltHandCurlCurve = new AnimationCurve(cKeys);
        BoltWeaponPitchCurve = new AnimationCurve(wpKeys);
        BoltWeaponRollCurve = new AnimationCurve(wrKeys);
        BoltWeaponZCurve = new AnimationCurve(wzKeys);
    }

    public int StateIndex => (int)state;
    public float StateTime => stateTimer;
    public float TriggerPull01 => Mathf.Clamp01(-currentTriggerAngle / 18f);
    public bool ReloadWasEmpty => reloadWasEmpty;
    public float LeftHandMagWeight => smoothedMagHandWeight;
    public float LeftHandBoltCatchWeight => smoothedBoltHandWeight;
    public float LeftHandBoltPull => boltGrabPull;
    public float LeftHandBoltLift => boltGrabLift;
    public float LeftHandBoltCurl => boltGrabCurl;

    private void OnValidate()
    {
        if (weaponTuningVersion < CurrentWeaponTuningVersion)
            ApplyWeaponDefaults();
    }

    private void ApplyWeaponDefaults()
    {
        hipPosition = new Vector3(0.145f, -0.195f, 0.25f);
        adsEyeRelief = 0.17f;
        swayPositionAmount = 0.03f;
        swayMaxPosition = new Vector3(0.20f, 0.16f, 0f);
        swayRotationAmount = 10f;
        swayMaxRotation = new Vector3(35f, 45f, 35f);
        swaySmooth = 9f;
        adsSwayMultiplier = 0.18f;
        recoilKickBack = 0.048f;
        recoilPitchWeapon = 5.6f;
        recoilCameraPitch = 0.85f;
        recoilCameraYaw = 0.36f;
        recoilSpringFreq = 26f;
        recoilDamping = 0.42f;
        shoulderSpringFreq = 9.5f;
        shoulderDamping = 0.50f;
        recoilBounceKick = 1.25f;
        recoilBurstScale = 0.25f;
        recoilSideBias = 0.22f;
        weaponTuningVersion = CurrentWeaponTuningVersion;
    }

    private void Awake()
    {
        if (weaponTuningVersion < CurrentWeaponTuningVersion)
            ApplyWeaponDefaults();

        if (walker == null)
            walker = GetComponentInParent<FirstPersonWalker>();
        if (hud == null)
            hud = FindAnyObjectByType<PlayerHUD>();
        if (handsIK == null)
            handsIK = GetComponent<WeaponHandsIK>();
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();
        }
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        if (weaponModel == null && transform.childCount > 0)
            weaponModel = transform.GetChild(0);

        if (weaponModel != null)
        {
            ResolveParts();
            EnsureUrpMaterials();
            CalibrateOpticAndReticle();
        }

        if (magTransform != null)
        {
            magRestPos = magTransform.localPosition;
            magRestRot = magTransform.localRotation;
        }
        if (boltTransform != null)
            boltRestPos = boltTransform.localPosition;
        if (triggerTransform != null)
            triggerRestRot = triggerTransform.localRotation;

        SetupTopBulletVisual();
        SetupMuzzleLight();

        boltLockedOpen = currentAmmo <= 0;
        StartDraw();
    }

    private void ResolveParts()
    {
        Transform[] children = weaponModel.GetComponentsInChildren<Transform>(true);
        bool hasOptic = false;
        for (int i = 0; i < children.Length; i++)
        {
            string n = children[i].name;
            if (n.IndexOf("Optic_", System.StringComparison.OrdinalIgnoreCase) >= 0)
                hasOptic = true;
            if (magTransform == null && n.IndexOf("Mag", System.StringComparison.OrdinalIgnoreCase) >= 0)
                magTransform = children[i];
            else if (boltTransform == null && n.IndexOf("Bolt", System.StringComparison.OrdinalIgnoreCase) >= 0)
                boltTransform = children[i];
            else if (triggerTransform == null && n.IndexOf("Trigger", System.StringComparison.OrdinalIgnoreCase) >= 0)
                triggerTransform = children[i];
            else if (barrelTransform == null && n.IndexOf("Barrel", System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                     n.IndexOf("Guard", System.StringComparison.OrdinalIgnoreCase) < 0)
                barrelTransform = children[i];
            else if (sightLensTransform == null && n.IndexOf("Optic", System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                     n.IndexOf("Lens", System.StringComparison.OrdinalIgnoreCase) >= 0)
                sightLensTransform = children[i];
        }

        if (hasOptic)
        {
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i].name == "AR_A_Sight")
                    children[i].gameObject.SetActive(false);
            }
        }
    }

    private void CalibrateOpticAndReticle()
    {
        if (sightLensTransform == null)
            return;

        Renderer lensRenderer = sightLensTransform.GetComponent<Renderer>();
        Shader opticShader = Shader.Find("Custom/PhotorealOpticLens");
        if (lensRenderer != null)
        {
            if (opticShader != null)
            {
                Material opticMat = new Material(opticShader);
                lensRenderer.sharedMaterial = opticMat;
                lensRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            else if (lensRenderer.sharedMaterial != null && lensRenderer.sharedMaterial.HasProperty("_BaseColor"))
            {
                lensRenderer.sharedMaterial.SetColor("_BaseColor", new Color(0.78f, 0.92f, 1f, 0.12f));
            }
        }

        Vector3 lensLocalCenter = Vector3.zero;
        MeshFilter mf = sightLensTransform.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
            lensLocalCenter = mf.sharedMesh.bounds.center;

        Transform existingDot = sightLensTransform.Find("ReticleDot");
        if (existingDot == null)
        {
            GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.name = "ReticleDot";
            dot.transform.SetParent(sightLensTransform, false);
            Collider col = dot.GetComponent<Collider>();
            if (col != null)
                Destroy(col);
            dot.transform.localScale = new Vector3(0.0015f, 0.0015f, 0.0004f);

            Renderer r = dot.GetComponent<Renderer>();
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (r != null && unlit != null)
            {
                Material dotMat = new Material(unlit);
                if (dotMat.HasProperty("_BaseColor"))
                    dotMat.SetColor("_BaseColor", new Color(1f, 0.15f, 0.08f, 1f));
                r.sharedMaterial = dotMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            existingDot = dot.transform;
        }

        existingDot.gameObject.SetActive(opticShader == null);

        Quaternion savedRot = transform.localRotation;
        transform.localRotation = Quaternion.identity;
        Vector3 lensWorld = sightLensTransform.TransformPoint(lensLocalCenter);
        Vector3 lensInWeapon = weaponModel != null ? weaponModel.InverseTransformPoint(lensWorld) : Vector3.zero;
        if (weaponModel != null)
        {
            Vector3 centeredInWeapon = new Vector3(0f, lensInWeapon.y, lensInWeapon.z);
            existingDot.position = weaponModel.TransformPoint(centeredInWeapon);
        }
        else
        {
            existingDot.localPosition = lensLocalCenter;
        }

        Vector3 dotInHolder = transform.InverseTransformPoint(existingDot.position);
        transform.localRotation = savedRot;

        adsPosition = new Vector3(-dotInHolder.x, -dotInHolder.y, adsEyeRelief - dotInHolder.z) + adsFineOffset;
    }

    private void EnsureUrpMaterials()
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
            return;

        Renderer[] renderers = weaponModel.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] mats = renderers[i].sharedMaterials;
            for (int j = 0; j < mats.Length; j++)
            {
                Material mat = mats[j];
                if (mat == null || mat.shader == null)
                    continue;
                string shaderName = mat.shader.name;
                if (shaderName == "Standard" || shaderName == "Hidden/InternalErrorShader")
                {
                    Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                    Color tint = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                    mat.shader = urpLit;
                    if (mainTex != null && mat.HasProperty("_BaseMap"))
                        mat.SetTexture("_BaseMap", mainTex);
                    if (mat.HasProperty("_BaseColor"))
                        mat.SetColor("_BaseColor", tint);
                }
            }
        }
    }

    private void SetupTopBulletVisual()
    {
        if (bulletPrefab == null || magTransform == null)
            return;

        topBulletVisual = Instantiate(bulletPrefab, magTransform);
        topBulletVisual.name = "TopBulletVisual";
        foreach (Collider col in topBulletVisual.GetComponentsInChildren<Collider>(true))
            Destroy(col);

        Vector3 localPos = new Vector3(0f, 0.055f, 0f);
        MeshFilter mf = magTransform.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            Bounds b = mf.sharedMesh.bounds;
            localPos = new Vector3(b.center.x, b.max.y - 0.004f, b.center.z);
        }

        topBulletVisual.transform.localPosition = localPos;
        topBulletVisual.transform.localRotation = Quaternion.identity;
        topBulletVisual.SetActive(currentAmmo > 0);
    }

    private void SetupMuzzleLight()
    {
        GameObject lightObj = new GameObject("MuzzleFlashLight");
        Transform parent = barrelTransform != null ? barrelTransform : weaponModel;
        lightObj.transform.SetParent(parent != null ? parent : transform, false);

        Vector3 localPos = new Vector3(0f, 0.08f, 0.72f);
        if (barrelTransform != null)
        {
            MeshFilter mf = barrelTransform.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = mf.sharedMesh.bounds;
                localPos = new Vector3(b.center.x, b.center.y, b.max.z + 0.04f);
            }
        }

        lightObj.transform.localPosition = localPos;
        muzzleLight = lightObj.AddComponent<Light>();
        muzzleLight.type = LightType.Point;
        muzzleLight.range = 4.5f;
        muzzleLight.intensity = 3.5f;
        muzzleLight.color = new Color(1f, 0.72f, 0.35f);
        muzzleLight.enabled = false;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (fireCooldown > 0f)
            fireCooldown -= dt;
        if (muzzleFlashTimer > 0f)
        {
            muzzleFlashTimer -= dt;
            if (muzzleFlashTimer <= 0f)
                muzzleLight.enabled = false;
        }
        if (boltCycleTimer > 0f)
            boltCycleTimer = Mathf.Max(0f, boltCycleTimer - dt);

        HandleInput();
        UpdateStateMachine(dt);
        UpdateAds(dt);
    }

    private void LateUpdate()
    {
        ApplyViewmodelPose(Time.deltaTime);
        if (handsIK != null)
            handsIK.SolveHands();
    }

    private void HandleInput()
    {
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;

        if (kb != null && kb.digit1Key.wasPressedThisFrame)
        {
            if (state == WeaponState.Holstered || state == WeaponState.Holstering)
                StartDraw();
            else if (state == WeaponState.Idle || state == WeaponState.CheckingMag || state == WeaponState.Reloading)
                StartHolster();
        }

        if (kb != null && kb.bKey.wasPressedThisFrame && state != WeaponState.Holstered)
        {
            fullAuto = !fullAuto;
            hud.ShowStatus(fullAuto ? "Full-auto" : "Single", 1.4f);
            recoilRotVel.z += fullAuto ? -10f : 10f;
        }

        bool drawReady = state == WeaponState.Drawing && stateTimer >= 0.52f;
        bool sprinting = walker != null && walker.IsSprinting;

        if (state == WeaponState.CheckingMag && !magCheckCanceling && stateTimer > 0.25f)
        {
            bool wantsUrgent = sprinting || (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.isPressed));
            if (wantsUrgent)
            {
                magCheckCanceling = true;
                if (magTransform != null)
                {
                    cancelStartMagOffset = magTransform.localPosition - magRestPos;
                    cancelStartMagRot = magTransform.localRotation;
                }
                if (stateTimer < 1.28f)
                    stateTimer = 1.28f;
            }
        }

        if (kb != null && kb.tKey.wasPressedThisFrame && (state == WeaponState.Idle || drawReady))
            StartMagCheck();

        if (kb != null && kb.rKey.wasPressedThisFrame && (state == WeaponState.Idle || drawReady) && currentAmmo < magCapacity)
            StartReload();

        bool canFireState = state == WeaponState.Idle || drawReady;
        bool triggerHeld = mouse != null && mouse.leftButton.isPressed && canFireState && !sprinting;
        float targetTrig = triggerHeld ? -18f : 0f;
        currentTriggerAngle = Mathf.Lerp(currentTriggerAngle, targetTrig, 1f - Mathf.Exp(-38f * Time.deltaTime));
        if (triggerTransform != null)
            triggerTransform.localRotation = triggerRestRot * Quaternion.Euler(currentTriggerAngle, 0f, 0f);

        if (mouse == null || !canFireState || sprinting)
        {
            dryFireShown = false;
            return;
        }

        if (!mouse.leftButton.isPressed)
            dryFireShown = false;

        bool wantsFire = fullAuto ? mouse.leftButton.isPressed : mouse.leftButton.wasPressedThisFrame;
        if (wantsFire && fireCooldown <= 0f)
        {
            if (drawReady)
                state = WeaponState.Idle;

            if (currentAmmo > 0)
            {
                FireShot();
            }
            else if (mouse.leftButton.wasPressedThisFrame && !dryFireShown)
            {
                dryFireShown = true;
                recoilRotVel.x += 7f;
                hud.ShowStatus("Click (empty)", 1.1f);
            }
        }
    }

    private void StartDraw()
    {
        state = WeaponState.Drawing;
        stateTimer = 0f;
        actionBeatDone = false;
        magCheckCanceling = false;
        ResetMagToRest();
        if (weaponModel != null)
            weaponModel.gameObject.SetActive(true);
    }

    private void StartHolster()
    {
        state = WeaponState.Holstering;
        stateTimer = 0f;
        magCheckCanceling = false;
        ResetMagToRest();
    }

    private void StartMagCheck()
    {
        state = WeaponState.CheckingMag;
        stateTimer = 0f;
        magEstimateShown = false;
        magCheckCanceling = false;
        actionBeatDone = false;
        PlayOneShot(magCheckClip, foleyVolume);
    }

    private void StartReload()
    {
        state = WeaponState.Reloading;
        stateTimer = 0f;
        reloadSwappedAmmo = false;
        actionBeatDone = false;
        magCheckCanceling = false;
        boltGrabPlayedRelease = false;
        reloadWasEmpty = currentAmmo <= 0 || boltLockedOpen;
        PlayOneShot(reloadClip, foleyVolume);
    }

    private void ResetMagToRest()
    {
        if (magTransform != null)
        {
            magTransform.localPosition = magRestPos;
            magTransform.localRotation = magRestRot;
        }
    }

    private void UpdateStateMachine(float dt)
    {
        float timeScale = (state == WeaponState.CheckingMag && magCheckCanceling) ? 2.2f : 1f;
        stateTimer += dt * timeScale;

        float boltPull = boltLockedOpen ? BoltPullDistance : 0f;
        if (boltCycleTimer > 0f)
        {
            float cycleT = 1f - (boltCycleTimer / 0.068f);
            boltPull = Mathf.Max(boltPull, BoltPullDistance * Mathf.Sin(cycleT * Mathf.PI));
        }

        targetMagHandWeight = 0f;
        targetBoltHandWeight = 0f;
        boltGrabPull = 0f;
        boltGrabLift = 0f;
        boltGrabCurl = 42f;
        camAnimRotOffset = Vector3.zero;

        switch (state)
        {
            case WeaponState.Idle:
                animPosOffset = Vector3.zero;
                animRotOffset = Vector3.zero;
                break;

            case WeaponState.Drawing:
            {
                float t = stateTimer;
                float hoist = DrawHoistCurve.Evaluate(Mathf.Min(t, 0.72f));

                Vector3 lowPos = new Vector3(-0.075f, -0.27f, -0.075f);
                Vector3 lowRot = new Vector3(30f, -24f, -16f);
                float settleRoll = Mathf.Sin(Mathf.Clamp01(t / DrawDuration) * Mathf.PI * 2f) * 2.2f * (1f - Smooth01(t / DrawDuration));

                animPosOffset = Vector3.LerpUnclamped(lowPos, Vector3.zero, hoist);
                animRotOffset = Vector3.LerpUnclamped(lowRot, Vector3.zero, hoist) + new Vector3(0f, 0f, settleRoll);
                camAnimRotOffset = new Vector3(0.55f * (1f - Mathf.Clamp01(hoist)), -0.25f * (1f - Mathf.Clamp01(hoist)), -0.4f * (1f - Mathf.Clamp01(hoist)));

                if (t >= 0.42f && !actionBeatDone)
                {
                    actionBeatDone = true;
                    recoilPosVel.z += 0.22f;
                    recoilRotVel += new Vector3(12f, 0f, -9f);
                    shoulderRotVel += new Vector3(5f, 0f, -3.5f);
                }

                if (t >= DrawDuration)
                    state = WeaponState.Idle;
                break;
            }

            case WeaponState.Holstering:
            {
                float t = HolsterCurve.Evaluate(Mathf.Min(stateTimer, HolsterDuration));
                animPosOffset = Vector3.LerpUnclamped(Vector3.zero, new Vector3(-0.075f, -0.27f, -0.075f), t);
                animRotOffset = Vector3.LerpUnclamped(Vector3.zero, new Vector3(30f, -24f, -16f), t);
                camAnimRotOffset = new Vector3(0.45f * t, 0.2f * t, 0.35f * t);
                if (stateTimer >= HolsterDuration)
                {
                    state = WeaponState.Holstered;
                    if (weaponModel != null)
                        weaponModel.gameObject.SetActive(false);
                }
                break;
            }

            case WeaponState.Holstered:
                animPosOffset = new Vector3(-0.07f, -0.26f, -0.07f);
                animRotOffset = new Vector3(28f, -22f, -14f);
                break;

            case WeaponState.CheckingMag:
            {
                float t = stateTimer;
                float cant = MagCantCurve.Evaluate(Mathf.Min(t, MagCheckDuration));
                animPosOffset = new Vector3(0.035f, 0.025f, -0.015f) * cant;
                animRotOffset = new Vector3(-6f, -16f, 22f) * cant;

                if (magTransform != null)
                {
                    Vector3 clearBelow = new Vector3(0f, -0.128f, 0.012f);
                    Vector3 arcControl = new Vector3(-0.135f, -0.115f, -0.020f);
                    Vector3 inspectPos = new Vector3(-0.130f, 0.025f, -0.035f);
                    Quaternion inspectRot = magRestRot * Quaternion.Euler(-24f, 24f, -32f);

                    if (t < 0.20f)
                    {
                        ResetMagToRest();
                    }
                    else if (t < 0.38f)
                    {
                        float p = Smooth01((t - 0.20f) / 0.18f);
                        magTransform.localPosition = magRestPos + Vector3.Lerp(Vector3.zero, clearBelow, p);
                        magTransform.localRotation = magRestRot;
                    }
                    else if (t < 0.68f)
                    {
                        float p = Smooth01((t - 0.38f) / 0.30f);
                        float rp = Smooth01((t - 0.42f) / 0.26f);
                        magTransform.localPosition = magRestPos + EvalQuadBezier(clearBelow, arcControl, inspectPos, p);
                        magTransform.localRotation = Quaternion.Slerp(magRestRot, inspectRot, rp);
                    }
                    else if (t < 1.28f)
                    {
                        float drift = Mathf.Sin((t - 0.68f) * 4.4f);
                        float driftCos = Mathf.Cos((t - 0.68f) * 2.2f);
                        magTransform.localPosition = magRestPos + inspectPos + new Vector3(driftCos * 0.002f, drift * 0.0025f, 0f);
                        magTransform.localRotation = inspectRot * Quaternion.Euler(drift * 1.4f, driftCos * 1.2f, 0f);
                    }
                    else if (t < 1.54f)
                    {
                        float p = Smooth01((t - 1.28f) / 0.26f);
                        float rp = Smooth01((t - 1.28f) / 0.22f);
                        Vector3 startOff = magCheckCanceling ? cancelStartMagOffset : inspectPos;
                        Quaternion startRot = magCheckCanceling ? cancelStartMagRot : inspectRot;
                        Vector3 ctrl = magCheckCanceling
                            ? new Vector3(Mathf.Min(startOff.x, -0.09f), Mathf.Min(startOff.y, -0.115f), -0.020f)
                            : arcControl;
                        magTransform.localPosition = magRestPos + EvalQuadBezier(startOff, ctrl, clearBelow, p);
                        magTransform.localRotation = Quaternion.Slerp(startRot, magRestRot, rp);
                    }
                    else if (t < 1.70f)
                    {
                        float p = Smooth01((t - 1.54f) / 0.16f);
                        magTransform.localPosition = magRestPos + Vector3.Lerp(clearBelow, Vector3.zero, p);
                        magTransform.localRotation = magRestRot;
                    }
                    else
                    {
                        ResetMagToRest();
                    }
                }

                targetMagHandWeight = Smooth01(t / 0.20f) * (1f - Smooth01((t - 1.70f) / 0.24f));
                camAnimRotOffset = new Vector3(1.15f * cant, -0.9f * cant, 0.4f * cant);
                if (t >= 1.70f && t < 1.86f)
                    camAnimRotOffset.x -= 0.85f * Mathf.Sin((t - 1.70f) / 0.16f * Mathf.PI);

                if (topBulletVisual != null)
                    topBulletVisual.SetActive(currentAmmo > 0);

                if (t >= 0.78f && !magEstimateShown && !magCheckCanceling)
                {
                    magEstimateShown = true;
                    hud.ShowStatus(GetTarkovMagEstimate(currentAmmo, magCapacity), 2.8f);
                }

                if (t >= 1.70f && !actionBeatDone)
                {
                    actionBeatDone = true;
                    recoilPosVel.y += 0.34f;
                    recoilRotVel += new Vector3(-16f, 0f, -22f);
                    shoulderPosVel.y += 0.08f;
                    PlayOneShot(magInsertClip, foleyVolume);
                }

                if (t >= MagCheckDuration)
                {
                    magCheckCanceling = false;
                    ResetMagToRest();
                    state = WeaponState.Idle;
                }
                break;
            }

            case WeaponState.Reloading:
            {
                float t = stateTimer;
                float duration = reloadWasEmpty ? EmptyReloadDuration : TacticalReloadDuration;
                float rifleWeight = ReloadCantCurve.Evaluate(Mathf.Clamp01(t / duration));
                float magSwapDip = Mathf.Sin(Mathf.Clamp01((t - 0.35f) / 0.72f) * Mathf.PI) * 0.014f;
                animPosOffset = new Vector3(0.028f, 0.012f - magSwapDip, -0.016f) * rifleWeight;
                animRotOffset = new Vector3(4.5f + magSwapDip * 180f, -13f, 19.5f) * rifleWeight;

                if (magTransform != null)
                {
                    Vector3 clearBelow = new Vector3(0f, -0.130f, 0.012f);
                    Vector3 pouchControl = new Vector3(-0.07f, -0.20f, -0.02f);
                    Vector3 outPos = new Vector3(-0.08f, -0.30f, -0.05f);
                    Quaternion outRot = magRestRot * Quaternion.Euler(20f, 0f, -12f);

                    if (t < 0.20f)
                    {
                        ResetMagToRest();
                    }
                    else if (t < 0.38f)
                    {
                        float p = EaseInOutCubic((t - 0.20f) / 0.18f);
                        magTransform.localPosition = magRestPos + Vector3.Lerp(Vector3.zero, clearBelow, p);
                        magTransform.localRotation = magRestRot;
                    }
                    else if (t < 0.64f)
                    {
                        float p = EaseInOutCubic((t - 0.38f) / 0.26f);
                        magTransform.localPosition = magRestPos + EvalQuadBezier(clearBelow, pouchControl, outPos, p);
                        magTransform.localRotation = Quaternion.Slerp(magRestRot, outRot, p);
                    }
                    else if (t < 0.82f)
                    {
                        magTransform.localPosition = magRestPos + outPos;
                        magTransform.localRotation = outRot;
                    }
                    else if (t < 1.04f)
                    {
                        float p = EaseInOutCubic((t - 0.82f) / 0.22f);
                        float rp = EaseInOutCubic((t - 0.82f) / 0.20f);
                        magTransform.localPosition = magRestPos + EvalQuadBezier(outPos, pouchControl, clearBelow, p);
                        magTransform.localRotation = Quaternion.Slerp(outRot, magRestRot, rp);
                    }
                    else if (t < 1.22f)
                    {
                        float p = EaseOutBack((t - 1.04f) / 0.18f);
                        magTransform.localPosition = magRestPos + Vector3.LerpUnclamped(clearBelow, Vector3.zero, p);
                        magTransform.localRotation = magRestRot;
                    }
                    else
                    {
                        ResetMagToRest();
                    }
                }

                targetMagHandWeight = Smooth01(t / 0.20f) * (1f - Smooth01((t - 1.22f) / 0.18f));
                if (reloadWasEmpty && t >= BoltGrabStart)
                {
                    float u = Mathf.Clamp01((t - BoltGrabStart) / BoltGrabDuration);
                    targetBoltHandWeight = BoltGrabWeightCurve.Evaluate(u);
                    float grabPull01 = BoltPullCurve.Evaluate(u);
                    boltGrabPull = grabPull01 * BoltPullDistance;
                    boltGrabLift = BoltHandLiftCurve.Evaluate(u);
                    boltGrabCurl = BoltHandCurlCurve.Evaluate(u);

                    animPosOffset.z += BoltWeaponZCurve.Evaluate(u);
                    animRotOffset.x += BoltWeaponPitchCurve.Evaluate(u);
                    animRotOffset.z += BoltWeaponRollCurve.Evaluate(u);

                    boltPull = Mathf.Max(boltPull, boltGrabPull);

                    if (u >= 0.68f && !boltGrabPlayedRelease)
                    {
                        boltGrabPlayedRelease = true;
                        boltLockedOpen = false;
                        recoilPosVel.z += 0.26f;
                        recoilRotVel += new Vector3(10f, -6f, -14f);
                        shoulderPosVel.z += 0.08f;
                        PlayOneShot(magInsertClip, foleyVolume * 0.85f);
                    }
                }

                if (t >= 0.76f && !reloadSwappedAmmo)
                {
                    reloadSwappedAmmo = true;
                    currentAmmo = magCapacity;
                    if (topBulletVisual != null)
                        topBulletVisual.SetActive(true);
                }

                if (t >= 1.22f && !actionBeatDone)
                {
                    actionBeatDone = true;
                    recoilPosVel.y += 0.36f;
                    recoilRotVel += new Vector3(-16f, 0f, -22f);
                    shoulderPosVel.y += 0.09f;
                    PlayOneShot(magInsertClip, foleyVolume);
                }

                camAnimRotOffset = new Vector3(0.95f * rifleWeight, -0.65f * rifleWeight, 0.35f * rifleWeight);

                if (t >= duration)
                {
                    ResetMagToRest();
                    state = WeaponState.Idle;
                }
                break;
            }
        }

        float handLerp = 1f - Mathf.Exp(-18f * dt);
        smoothedMagHandWeight = Mathf.Lerp(smoothedMagHandWeight, targetMagHandWeight, handLerp);
        smoothedBoltHandWeight = Mathf.Lerp(smoothedBoltHandWeight, targetBoltHandWeight, handLerp);

        if (boltTransform != null)
            boltTransform.localPosition = boltRestPos + new Vector3(0f, 0f, -boltPull);
    }

    private void FireShot()
    {
        currentAmmo = Mathf.Max(0, currentAmmo - 1);
        fireCooldown = 60f / Mathf.Max(60f, roundsPerMinute);
        boltCycleTimer = 0.068f;
        boltLockedOpen = currentAmmo <= 0;

        if (topBulletVisual != null)
            topBulletVisual.SetActive(currentAmmo > 0);

        float adsScale = Mathf.Lerp(1f, 0.72f, adsBlend);
        consecutiveShots++;
        burstResetTimer = 0.26f;

        float earlyKick = consecutiveShots <= 3 ? 1f + recoilBurstScale * (4 - consecutiveShots) * 0.35f : 0.85f;
        float spreadScale = Mathf.Clamp(0.85f + consecutiveShots * 0.10f, 0.85f, 1.55f);
        float yawKick = Random.Range(-1f, 1f) * spreadScale + recoilSideBias;
        float rollKick = Random.Range(-1f, 1f) * spreadScale + 0.15f;

        float kick = recoilKickBack * recoilBounceKick * adsScale * earlyKick;
        recoilPosVel += new Vector3(
            Random.Range(-0.10f, 0.14f) * adsScale,
            0.16f * adsScale * earlyKick,
            -kick * 38f);
        recoilRotVel += new Vector3(
            -recoilPitchWeapon * 38f * adsScale * earlyKick,
            yawKick * 26f * adsScale,
            rollKick * 42f * adsScale);

        shoulderPosVel += new Vector3(0.02f * yawKick * adsScale, 0.09f * adsScale, -kick * 22f);
        shoulderRotVel += new Vector3(-recoilPitchWeapon * 16f * adsScale * earlyKick, yawKick * 10f * adsScale, rollKick * 14f * adsScale);

        if (walker != null)
        {
            float camPitch = recoilCameraPitch * adsScale * earlyKick;
            camRecoilRecoverPitch += camPitch * 0.65f;
            walker.AddCameraRecoil(
                camPitch,
                yawKick * recoilCameraYaw * adsScale,
                rollKick * 16f * adsScale);
        }

        muzzleLight.enabled = true;
        muzzleFlashTimer = 0.035f;

        EjectShellCasing();
        FireRaycastImpulse();
        PlayOneShot(gunshotClip, gunshotVolume);
        if (shellCasingClip != null)
            StartCoroutine(PlayDelayedSound(shellCasingClip, shellVolume, Random.Range(0.38f, 0.50f)));
    }

    private void PlayOneShot(AudioClip clip, float volume)
    {
        if (clip != null)
            audioSource.PlayOneShot(clip, volume);
    }

    private IEnumerator PlayDelayedSound(AudioClip clip, float volume, float delay)
    {
        yield return new WaitForSeconds(delay);
        PlayOneShot(clip, volume);
    }

    private void EjectShellCasing()
    {
        if (bulletPrefab == null || weaponModel == null)
            return;

        Vector3 spawnPos = weaponModel.TransformPoint(new Vector3(0.028f, 0.095f, 0.10f));
        GameObject shell = Instantiate(bulletPrefab, spawnPos, weaponModel.rotation * Quaternion.Euler(0f, 90f, 0f));

        Transform proj = shell.transform.Find("Bullet_A_Part");
        if (proj != null)
            proj.gameObject.SetActive(false);

        foreach (Collider col in shell.GetComponentsInChildren<Collider>(true))
            Destroy(col);

        Rigidbody rb = shell.AddComponent<Rigidbody>();
        rb.mass = 0.01f;
        rb.linearVelocity = weaponModel.right * Random.Range(2.0f, 2.7f)
                          + weaponModel.up * Random.Range(1.2f, 1.9f)
                          - weaponModel.forward * Random.Range(0.1f, 0.6f);
        rb.angularVelocity = new Vector3(
            Random.Range(-24f, 24f),
            Random.Range(-18f, 18f),
            Random.Range(-28f, 28f));

        Destroy(shell, 1.8f);
    }

    private void FireRaycastImpulse()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return;

        Ray ray = new Ray(cam.transform.position, cam.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, 250f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (walker != null && (hit.transform == walker.transform || hit.transform.IsChildOf(walker.transform)))
                return;
            if (hit.rigidbody != null)
                hit.rigidbody.AddForceAtPosition(ray.direction * 12f, hit.point, ForceMode.Impulse);

            EnemyTarget enemy = hit.collider.GetComponentInParent<EnemyTarget>();
            if (enemy != null)
            {
                bool headshot = hit.collider.name.IndexOf("Head", System.StringComparison.OrdinalIgnoreCase) >= 0;
                bool wasDead = enemy.IsDead;
                enemy.TakeDamage(headshot ? 120f : 34f, ray.direction, hit.transform, hit.point);
                if (!wasDead)
                    hud.RegisterHit(headshot, enemy.IsDead);
            }
        }
    }

    private void UpdateAds(float dt)
    {
        bool sprinting = walker != null && walker.IsSprinting;
        bool drawReady = state == WeaponState.Drawing && stateTimer >= 0.52f;
        bool wantAds = Mouse.current != null && Mouse.current.rightButton.isPressed &&
                       (state == WeaponState.Idle || drawReady) && !sprinting;

        float adsSmoothTime = wantAds ? 0.085f : 0.10f;
        adsBlend = Mathf.SmoothDamp(adsBlend, wantAds ? 1f : 0f, ref adsBlendVel, adsSmoothTime);
        if (walker != null)
        {
            walker.ExternalSensitivityScale = Mathf.Lerp(1f, 0.65f, adsBlend);
            walker.ExternalFovOffset = -8f * adsBlend;
        }
    }

    private void ApplyViewmodelPose(float dt)
    {
        float springDt = Mathf.Min(dt, 0.033f);

        if (burstResetTimer > 0f)
        {
            burstResetTimer -= dt;
            if (burstResetTimer <= 0f)
                consecutiveShots = 0;
        }

        if (walker != null && camRecoilRecoverPitch > 0.001f)
        {
            float recover = camRecoilRecoverPitch * (1f - Mathf.Exp(-7.5f * dt));
            camRecoilRecoverPitch -= recover;
            walker.AddCameraRecoil(-recover, 0f, 0f);
        }

        float omega1 = Mathf.Max(1f, recoilSpringFreq);
        float zeta1 = Mathf.Clamp(recoilDamping, 0.1f, 1.5f);
        float o1Sq = omega1 * omega1;
        float d1 = 2f * zeta1 * omega1;
        recoilPosVel += (-o1Sq * recoilPos - d1 * recoilPosVel) * springDt;
        recoilPos += recoilPosVel * springDt;
        recoilRotVel += (-o1Sq * recoilRot - d1 * recoilRotVel) * springDt;
        recoilRot += recoilRotVel * springDt;

        float omega2 = Mathf.Max(1f, shoulderSpringFreq);
        float zeta2 = Mathf.Clamp(shoulderDamping, 0.1f, 1.5f);
        float o2Sq = omega2 * omega2;
        float d2 = 2f * zeta2 * omega2;
        shoulderPosVel += (-o2Sq * shoulderPos - d2 * shoulderPosVel) * springDt;
        shoulderPos += shoulderPosVel * springDt;
        shoulderRotVel += (-o2Sq * shoulderRot - d2 * shoulderRotVel) * springDt;
        shoulderRot += shoulderRotVel * springDt;

        float animLerp = 1f - Mathf.Exp(-24f * dt);
        smoothedAnimPos = Vector3.Lerp(smoothedAnimPos, animPosOffset, animLerp);
        smoothedAnimRot = Vector3.Lerp(smoothedAnimRot, animRotOffset, animLerp);
        smoothedCamAnimRot = Vector3.Lerp(smoothedCamAnimRot, camAnimRotOffset, animLerp);

        if (walker != null)
            walker.ExternalCameraAngles = smoothedCamAnimRot;

        Vector2 lookDelta = walker != null ? walker.LastLookDelta : Vector2.zero;
        Vector2 lookRate = lookDelta / (Mathf.Max(dt, 0.005f) * 60f);
        float swayScale = Mathf.Lerp(1f, adsSwayMultiplier, adsBlend);
        Vector3 targetSwayPos = new Vector3(
            Mathf.Clamp(-lookRate.x * swayPositionAmount * swayScale, -swayMaxPosition.x, swayMaxPosition.x),
            Mathf.Clamp(-lookRate.y * swayPositionAmount * swayScale, -swayMaxPosition.y, swayMaxPosition.y),
            0f);
        Vector3 targetSwayRot = new Vector3(
            Mathf.Clamp(lookRate.y * swayRotationAmount * swayScale, -swayMaxRotation.x, swayMaxRotation.x),
            Mathf.Clamp(-lookRate.x * swayRotationAmount * swayScale, -swayMaxRotation.y, swayMaxRotation.y),
            Mathf.Clamp(-lookRate.x * swayRotationAmount * 0.65f * swayScale, -swayMaxRotation.z, swayMaxRotation.z));

        float swayLerp = 1f - Mathf.Exp(-Mathf.Max(0.5f, swaySmooth) * dt);
        swayPos = Vector3.Lerp(swayPos, targetSwayPos, swayLerp);
        swayRot = Vector3.Lerp(swayRot, targetSwayRot, swayLerp);

        float moveBlend = walker != null ? walker.MoveBlend : 0f;
        Vector3 jigglePos = Vector3.zero;
        Vector3 jiggleRot = Vector3.zero;
        if (jiggleEnabled)
        {
            float jt = Time.time * jiggleFrequency;
            float jScale = Mathf.Lerp(1f, jiggleAdsMultiplier, adsBlend) * Mathf.Lerp(1f, jiggleMoveMultiplier, moveBlend);
            jigglePos = new Vector3(
                Mathf.Sin(jt * 1.13f) * jigglePosAmplitude.x,
                Mathf.Sin(jt * 2.0f) * jigglePosAmplitude.y,
                Mathf.Cos(jt * 0.91f) * jigglePosAmplitude.z) * jScale;
            jiggleRot = new Vector3(
                Mathf.Sin(jt * 1.73f) * jiggleRotAmplitude.x,
                Mathf.Cos(jt * 1.07f) * jiggleRotAmplitude.y,
                Mathf.Sin(jt * 1.37f) * jiggleRotAmplitude.z) * jScale;
        }

        float sprintBlend = walker != null ? walker.SprintBlend : 0f;
        float bobTimer = walker != null ? walker.BobTimer : 0f;
        float landY = walker != null ? walker.LandingOffsetY : 0f;
        float lean = walker != null ? walker.CurrentLean : 0f;

        float bobScale = Mathf.Lerp(1f, 0.08f, adsBlend) * moveBlend;
        float s = Mathf.Sin(bobTimer);
        Vector3 bobPos = new Vector3(
            s * Mathf.Lerp(0.011f, 0.026f, sprintBlend) * bobScale,
            (s * s - 0.5f) * Mathf.Lerp(0.012f, 0.030f, sprintBlend) * bobScale + landY * 0.20f,
            0f);
        Vector3 bobRot = new Vector3(
            Mathf.Cos(bobTimer * 2f) * Mathf.Lerp(0.65f, 2.0f, sprintBlend) * bobScale - landY * 16f,
            s * Mathf.Lerp(0.55f, 2.2f, sprintBlend) * bobScale,
            -s * Mathf.Lerp(0.75f, 2.8f, sprintBlend) * bobScale + lean * 3.5f * (1f - adsBlend));

        float adsArcRoll = Mathf.Sin(adsBlend * Mathf.PI) * 3.2f;

        Vector3 basePos = Vector3.Lerp(hipPosition, adsPosition, adsBlend) + sprintPosOffset * sprintBlend;
        Vector3 baseRot = sprintEulerOffset * sprintBlend + new Vector3(0f, 0f, adsArcRoll);

        transform.localPosition = basePos + swayPos + jigglePos + bobPos + smoothedAnimPos + recoilPos + shoulderPos;
        transform.localRotation = Quaternion.Euler(baseRot + swayRot + jiggleRot + bobRot + smoothedAnimRot + recoilRot + shoulderRot);
    }

    private static Vector3 EvalQuadBezier(Vector3 p0, Vector3 p1, Vector3 p2, float t)
    {
        float u = 1f - t;
        return u * u * p0 + 2f * u * t * p1 + t * t * p2;
    }

    private static float Smooth01(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    private static float EaseInOutCubic(float x)
    {
        x = Mathf.Clamp01(x);
        return x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) * 0.5f;
    }

    private static float EaseOutBack(float x)
    {
        x = Mathf.Clamp01(x);
        const float c1 = 1.2f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    private static string GetTarkovMagEstimate(int ammo, int capacity)
    {
        if (ammo <= 0) return "Empty";
        if (ammo >= capacity) return "Full";
        float ratio = (float)ammo / Mathf.Max(1, capacity);
        if (ratio >= 0.80f) return "Almost full";
        if (ratio >= 0.58f) return "More than half";
        if (ratio >= 0.40f) return "About half";
        if (ratio >= 0.20f) return "Less than half";
        return "Almost empty";
    }
}
