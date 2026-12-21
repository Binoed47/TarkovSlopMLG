using UnityEngine;
using UnityEngine.Rendering;

public class WeaponHandsIK : MonoBehaviour
{
    private const int CurrentHandsTuningVersion = 3;

    [SerializeField, HideInInspector] private int handsTuningVersion;

    private class FingerChain
    {
        public Transform b1;
        public Transform b2;
        public Transform b3;
        public Quaternion bind1;
        public Quaternion bind2;
        public Quaternion bind3;
        public Vector3 curlAxis;
    }

    private class ArmRig
    {
        public bool isRight;
        public Transform shoulder;
        public Transform upperArm;
        public Transform forearm;
        public Transform hand;

        public Quaternion bindShoulder;
        public Quaternion bindUpper;
        public Quaternion bindFore;
        public Quaternion bindHand;

        public Quaternion handRotOffset;
        public Vector3 localPalmOffset;

        public FingerChain thumb;
        public FingerChain index;
        public FingerChain middle;
        public FingerChain ring;
        public FingerChain pinky;

        public bool IsValid => shoulder != null && upperArm != null && forearm != null && hand != null;
    }

    [Header("References")]
    [SerializeField] private Transform armsRoot;
    [SerializeField] private WeaponController weaponController;
    [SerializeField] private Transform weaponModel;
    [SerializeField] private Transform gripTransform;
    [SerializeField] private Transform handguardTransform;
    [SerializeField] private Transform magTransform;
    [SerializeField] private Transform boltTransform;
    [SerializeField] private Transform triggerTransform;

    [Header("Shoulder Anchor (Camera Local)")]
    [SerializeField] private Vector3 armsCameraLocalPos = new Vector3(0f, -2.16f, -0.13f);
    [SerializeField] private Vector3 armsCameraLocalEuler = Vector3.zero;
    [SerializeField] private float armsScale = 1.20f;

    [Header("Grip Offsets (Part Local)")]
    [SerializeField] private Vector3 rightGripOffset = new Vector3(0.008f, -0.004f, -0.008f);
    [SerializeField] private Vector3 leftHandguardOffset = new Vector3(-0.018f, -0.012f, -0.11f);
    [SerializeField] private Vector3 leftMagGripOffset = new Vector3(-0.024f, -0.055f, 0.005f);
    [SerializeField] private Vector3 leftBoltGripOffset = new Vector3(-0.045f, 0.075f, 0.095f);

    private ArmRig rightArm;
    private ArmRig leftArm;

    private Vector3 gripBoundsCenter;
    private Vector3 handguardBoundsCenter;
    private Vector3 magBoundsCenter;
    private bool calibrated;

    private void OnValidate()
    {
        if (handsTuningVersion < CurrentHandsTuningVersion)
            ApplyHandsDefaults();
    }

    private void ApplyHandsDefaults()
    {
        armsCameraLocalPos = new Vector3(0f, -2.16f, -0.13f);
        armsCameraLocalEuler = Vector3.zero;
        armsScale = 1.20f;
        rightGripOffset = new Vector3(0.008f, -0.004f, -0.008f);
        leftHandguardOffset = new Vector3(-0.018f, -0.012f, -0.11f);
        leftMagGripOffset = new Vector3(-0.024f, -0.055f, 0.005f);
        leftBoltGripOffset = new Vector3(-0.045f, 0.075f, 0.095f);
        handsTuningVersion = CurrentHandsTuningVersion;
    }

    private void Awake()
    {
        if (handsTuningVersion < CurrentHandsTuningVersion)
            ApplyHandsDefaults();

        if (weaponController == null)
            weaponController = GetComponent<WeaponController>();
        if (weaponModel == null && transform.childCount > 0)
            weaponModel = transform.GetChild(0);

        if (weaponModel != null)
        {
            ResolveWeaponParts();
            CacheBounds();
        }

        if (armsRoot != null)
            CalibrateArms();
    }

    private void ResolveWeaponParts()
    {
        foreach (Transform t in weaponModel.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name;
            if (gripTransform == null && n.IndexOf("Grip", System.StringComparison.OrdinalIgnoreCase) >= 0)
                gripTransform = t;
            else if (handguardTransform == null && n.IndexOf("BarrelGuard", System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                     n.IndexOf("Rail", System.StringComparison.OrdinalIgnoreCase) < 0)
                handguardTransform = t;
            else if (magTransform == null && n.IndexOf("Mag", System.StringComparison.OrdinalIgnoreCase) >= 0)
                magTransform = t;
            else if (boltTransform == null && n.IndexOf("Bolt", System.StringComparison.OrdinalIgnoreCase) >= 0)
                boltTransform = t;
            else if (triggerTransform == null && n.IndexOf("Trigger", System.StringComparison.OrdinalIgnoreCase) >= 0)
                triggerTransform = t;
        }
    }

    private void CacheBounds()
    {
        gripBoundsCenter = GetMeshBoundsCenter(gripTransform);
        handguardBoundsCenter = GetMeshBoundsCenter(handguardTransform);
        magBoundsCenter = GetMeshBoundsCenter(magTransform);
    }

    private static Vector3 GetMeshBoundsCenter(Transform t)
    {
        if (t == null)
            return Vector3.zero;
        MeshFilter mf = t.GetComponent<MeshFilter>();
        return (mf != null && mf.sharedMesh != null) ? mf.sharedMesh.bounds.center : Vector3.zero;
    }

    private void CalibrateArms()
    {
        armsRoot.localPosition = armsCameraLocalPos;
        armsRoot.localRotation = Quaternion.Euler(armsCameraLocalEuler);
        armsRoot.localScale = Vector3.one * armsScale;

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        foreach (SkinnedMeshRenderer smr in armsRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            smr.updateWhenOffscreen = true;
            smr.shadowCastingMode = ShadowCastingMode.Off;

            Material[] mats = smr.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material mat = mats[i];
                if (mat == null)
                    continue;
                if (urpLit != null && (mat.shader == null || mat.shader.name == "Standard" || mat.shader.name == "Hidden/InternalErrorShader"))
                {
                    Color tint = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                    Texture tex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                    mat.shader = urpLit;
                    if (mat.HasProperty("_BaseColor"))
                        mat.SetColor("_BaseColor", tint);
                    if (tex != null && mat.HasProperty("_BaseMap"))
                        mat.SetTexture("_BaseMap", tex);
                }
                if (mat.HasProperty("_Smoothness"))
                    mat.SetFloat("_Smoothness", 0.16f);
                if (mat.HasProperty("_Metallic"))
                    mat.SetFloat("_Metallic", 0f);
            }
        }

        leftArm = BuildArmRig(".L", false);
        rightArm = BuildArmRig(".R", true);
        calibrated = leftArm.IsValid && rightArm.IsValid;
    }

    private ArmRig BuildArmRig(string suffix, bool isRight)
    {
        ArmRig rig = new ArmRig
        {
            isRight = isRight,
            shoulder = FindBone("shoulder" + suffix),
            upperArm = FindBone("upper_arm" + suffix),
            forearm = FindBone("forearm" + suffix),
            hand = FindBone("hand" + suffix)
        };

        if (!rig.IsValid)
            return rig;

        rig.bindShoulder = rig.shoulder.localRotation;
        rig.bindUpper = rig.upperArm.localRotation;
        rig.bindFore = rig.forearm.localRotation;
        rig.bindHand = rig.hand.localRotation;

        rig.thumb = BuildFinger("thumb", suffix);
        rig.index = BuildFinger("f_index", suffix);
        rig.middle = BuildFinger("f_middle", suffix);
        rig.ring = BuildFinger("f_ring", suffix);
        rig.pinky = BuildFinger("f_pinky", suffix);

        if (rig.index.b1 != null && rig.middle.b1 != null && rig.ring.b1 != null && rig.pinky.b1 != null)
        {
            Vector3 avgKnuckle = (rig.index.b1.position + rig.middle.b1.position + rig.ring.b1.position + rig.pinky.b1.position) * 0.25f;
            Vector3 worldFingersDir = (avgKnuckle - rig.hand.position).normalized;
            Vector3 worldThumbSide = Vector3.ProjectOnPlane((rig.index.b1.position - rig.pinky.b1.position).normalized, worldFingersDir).normalized;
            Vector3 worldPalmNormal = (isRight
                ? Vector3.Cross(worldFingersDir, worldThumbSide)
                : Vector3.Cross(worldThumbSide, worldFingersDir)).normalized;

            rig.handRotOffset = Quaternion.Inverse(Quaternion.LookRotation(worldFingersDir, worldThumbSide)) * rig.hand.rotation;

            float palmDist = Vector3.Distance(rig.hand.position, rig.middle.b1.position) * 0.72f;
            Vector3 worldPalmGrip = rig.hand.position + worldFingersDir * palmDist + worldPalmNormal * 0.018f;
            rig.localPalmOffset = rig.hand.InverseTransformPoint(worldPalmGrip);

            Vector3 curlTargetDir = (worldPalmNormal - worldFingersDir * 0.35f).normalized;
            CalibrateFingerCurl(rig.thumb, curlTargetDir);
            CalibrateFingerCurl(rig.index, curlTargetDir);
            CalibrateFingerCurl(rig.middle, curlTargetDir);
            CalibrateFingerCurl(rig.ring, curlTargetDir);
            CalibrateFingerCurl(rig.pinky, curlTargetDir);
        }
        else
        {
            rig.handRotOffset = Quaternion.identity;
            rig.localPalmOffset = Vector3.zero;
        }

        return rig;
    }

    private FingerChain BuildFinger(string prefix, string suffix)
    {
        FingerChain fc = new FingerChain
        {
            b1 = FindBone(prefix + ".01" + suffix),
            b2 = FindBone(prefix + ".02" + suffix),
            b3 = FindBone(prefix + ".03" + suffix)
        };
        if (fc.b1 != null) fc.bind1 = fc.b1.localRotation;
        if (fc.b2 != null) fc.bind2 = fc.b2.localRotation;
        if (fc.b3 != null) fc.bind3 = fc.b3.localRotation;
        return fc;
    }

    private void CalibrateFingerCurl(FingerChain fc, Vector3 inwardWorldDir)
    {
        if (fc.b1 == null)
            return;

        Transform tip = fc.b3 != null ? fc.b3 : (fc.b2 != null ? fc.b2 : null);
        if (tip == null)
        {
            fc.curlAxis = Vector3.right;
            return;
        }

        Vector3[] candidates = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        Vector3 bestAxis = Vector3.right;
        float bestScore = float.NegativeInfinity;
        Vector3 bindTipPos = tip.position;

        for (int i = 0; i < candidates.Length; i++)
        {
            fc.b1.localRotation = fc.bind1 * Quaternion.Euler(candidates[i] * 15f);
            float score = Vector3.Dot(tip.position - bindTipPos, inwardWorldDir);
            if (score > bestScore)
            {
                bestScore = score;
                bestAxis = candidates[i];
            }
        }
        fc.b1.localRotation = fc.bind1;

        fc.curlAxis = bestAxis;
    }

    private Transform FindBone(string exactName)
    {
        foreach (Transform t in armsRoot.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == exactName)
                return t;
        }
        return null;
    }

    public void SolveHands()
    {
        if (!calibrated || armsRoot == null || weaponModel == null)
            return;

        bool active = weaponModel.gameObject.activeSelf;
        if (armsRoot.gameObject.activeSelf != active)
            armsRoot.gameObject.SetActive(active);
        if (!active)
            return;

        armsRoot.localPosition = armsCameraLocalPos;
        armsRoot.localRotation = Quaternion.Euler(armsCameraLocalEuler);
        armsRoot.localScale = Vector3.one * armsScale;

        Vector3 rPalmPos = gripTransform != null
            ? gripTransform.TransformPoint(gripBoundsCenter + rightGripOffset)
            : weaponModel.TransformPoint(new Vector3(0.008f, -0.025f, -0.03f));
        Vector3 rFingers = weaponModel.TransformDirection(new Vector3(-0.18f, -0.22f, 0.96f).normalized);
        Vector3 rThumbUp = weaponModel.TransformDirection(new Vector3(0.05f, 0.97f, 0.22f).normalized);
        Vector3 rPole = armsRoot.TransformPoint(new Vector3(0.38f, 1.18f, -0.10f));

        Vector3 hgPos = handguardTransform != null
            ? handguardTransform.TransformPoint(handguardBoundsCenter + leftHandguardOffset)
            : weaponModel.TransformPoint(new Vector3(-0.016f, 0.055f, 0.22f));
        Vector3 hgFingers = weaponModel.TransformDirection(new Vector3(0.50f, 0.08f, 0.86f).normalized);
        Vector3 hgThumbUp = weaponModel.TransformDirection(new Vector3(-0.10f, 0.99f, 0.08f).normalized);

        Vector3 lPalmPos = hgPos;
        Vector3 lFingers = hgFingers;
        Vector3 lThumbUp = hgThumbUp;

        float magWeight = weaponController.LeftHandMagWeight;
        float boltWeight = weaponController.LeftHandBoltCatchWeight;
        float boltPull = weaponController.LeftHandBoltPull;
        float boltLift = weaponController.LeftHandBoltLift;
        float boltCurl = weaponController.LeftHandBoltCurl;

        if (magWeight > 0.001f && magTransform != null)
        {
            Vector3 magPos = magTransform.TransformPoint(magBoundsCenter + leftMagGripOffset);
            Vector3 magFingers = (magTransform.forward * 0.65f + magTransform.right * 0.72f - magTransform.up * 0.22f).normalized;
            Vector3 magThumbUp = magTransform.up;
            float transArc = Mathf.Sin(magWeight * Mathf.PI);
            Vector3 clearance = (-weaponModel.right * 0.048f - weaponModel.up * 0.042f) * transArc;
            lPalmPos = Vector3.Lerp(lPalmPos, magPos, magWeight) + clearance;
            lFingers = Vector3.Slerp(lFingers, magFingers, magWeight).normalized;
            lThumbUp = Vector3.Slerp(lThumbUp, magThumbUp, magWeight).normalized;
        }

        if (boltWeight > 0.001f)
        {
            Vector3 boltLocal = leftBoltGripOffset + new Vector3(-boltLift * 0.65f, boltLift, -boltPull);
            Vector3 catchPos = weaponModel.TransformPoint(boltLocal);
            Vector3 catchFingers = weaponModel.TransformDirection(new Vector3(0.32f, 0.14f, 0.94f).normalized);
            Vector3 catchThumbUp = weaponModel.TransformDirection(new Vector3(-0.16f, 0.97f, -0.18f).normalized);
            Vector3 catchClearance = -weaponModel.right * (0.032f * Mathf.Sin(boltWeight * Mathf.PI));
            lPalmPos = Vector3.Lerp(lPalmPos, catchPos, boltWeight) + catchClearance;
            lFingers = Vector3.Slerp(lFingers, catchFingers, boltWeight).normalized;
            lThumbUp = Vector3.Slerp(lThumbUp, catchThumbUp, boltWeight).normalized;
        }

        Vector3 lPole = armsRoot.TransformPoint(new Vector3(-0.36f, 1.15f, -0.05f));

        float triggerPull = weaponController.TriggerPull01;
        SolveArm(rightArm, rPalmPos, rFingers, rThumbUp, rPole);
        ApplyFingerPose(rightArm.thumb, 24f);
        ApplyFingerPose(rightArm.index, Mathf.Lerp(10f, 36f, triggerPull));
        ApplyFingerPose(rightArm.middle, 50f);
        ApplyFingerPose(rightArm.ring, 50f);
        ApplyFingerPose(rightArm.pinky, 50f);

        SolveArm(leftArm, lPalmPos, lFingers, lThumbUp, lPole);
        float leftThumbCurl = boltWeight > 0.25f ? Mathf.Lerp(18f, boltCurl * 0.85f, boltWeight) : (magWeight > 0.3f ? 32f : 18f);
        float leftFingerCurl = boltWeight > 0.05f ? Mathf.Lerp(42f, boltCurl, boltWeight) : (magWeight > 0.3f ? 48f : 42f);
        ApplyFingerPose(leftArm.thumb, leftThumbCurl);
        ApplyFingerPose(leftArm.index, leftFingerCurl);
        ApplyFingerPose(leftArm.middle, leftFingerCurl + 4f);
        ApplyFingerPose(leftArm.ring, leftFingerCurl + 6f);
        ApplyFingerPose(leftArm.pinky, leftFingerCurl + 8f);
    }

    private void SolveArm(ArmRig arm, Vector3 targetPalmPos, Vector3 fingersDir, Vector3 thumbUpDir, Vector3 polePos)
    {
        arm.shoulder.localRotation = arm.bindShoulder;
        arm.upperArm.localRotation = arm.bindUpper;
        arm.forearm.localRotation = arm.bindFore;
        arm.hand.localRotation = arm.bindHand;

        Quaternion desiredHandRot = Quaternion.LookRotation(fingersDir, thumbUpDir) * arm.handRotOffset;
        Vector3 targetWrist = targetPalmPos - desiredHandRot * Vector3.Scale(arm.localPalmOffset, arm.hand.lossyScale);

        float a = Vector3.Distance(arm.upperArm.position, arm.forearm.position);
        float b = Vector3.Distance(arm.forearm.position, arm.hand.position);
        float totalLen = Mathf.Max(0.001f, a + b);

        float rawDist = Vector3.Distance(arm.upperArm.position, targetWrist);
        float assistWeight = Mathf.Lerp(0.25f, 0.50f, Mathf.Clamp01((rawDist / totalLen - 0.65f) / 0.25f));
        Vector3 shToUpper = arm.upperArm.position - arm.shoulder.position;
        Vector3 shToTarget = targetWrist - arm.shoulder.position;
        if (shToUpper.sqrMagnitude > 0.0001f && shToTarget.sqrMagnitude > 0.0001f)
        {
            Quaternion shDelta = Quaternion.FromToRotation(shToUpper.normalized, shToTarget.normalized);
            arm.shoulder.rotation = Quaternion.Slerp(Quaternion.identity, shDelta, assistWeight) * arm.shoulder.rotation;
        }

        Vector3 rootPos = arm.upperArm.position;
        Vector3 toTarget = targetWrist - rootPos;
        float c = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(a - b) + 0.005f, totalLen * 0.998f);
        Vector3 targetDir = toTarget.sqrMagnitude > 0.00001f ? toTarget.normalized : Vector3.forward;

        Vector3 planeNormal = Vector3.Cross(targetDir, polePos - rootPos);
        if (planeNormal.sqrMagnitude < 0.00001f)
            planeNormal = Vector3.Cross(targetDir, Vector3.up);
        planeNormal.Normalize();

        float cosAlpha = Mathf.Clamp((a * a + c * c - b * b) / (2f * a * c), -1f, 1f);
        float alphaDeg = Mathf.Acos(cosAlpha) * Mathf.Rad2Deg;

        Vector3 desiredUpperDir = Quaternion.AngleAxis(alphaDeg, planeNormal) * targetDir;
        Vector3 currentUpperDir = arm.forearm.position - rootPos;
        if (currentUpperDir.sqrMagnitude > 0.00001f)
            arm.upperArm.rotation = Quaternion.FromToRotation(currentUpperDir.normalized, desiredUpperDir.normalized) * arm.upperArm.rotation;

        Vector3 forePos = arm.forearm.position;
        Vector3 desiredForeDir = targetWrist - forePos;
        desiredForeDir = desiredForeDir.sqrMagnitude > 0.00001f ? desiredForeDir.normalized : targetDir;
        Vector3 currentForeDir = arm.hand.position - forePos;
        if (currentForeDir.sqrMagnitude > 0.00001f)
            arm.forearm.rotation = Quaternion.FromToRotation(currentForeDir.normalized, desiredForeDir) * arm.forearm.rotation;

        Quaternion wristDelta = desiredHandRot * Quaternion.Inverse(arm.hand.rotation);
        wristDelta.ToAngleAxis(out float twistAngle, out Vector3 twistAxis);
        if (twistAngle > 180f)
            twistAngle -= 360f;
        float projectedTwist = Vector3.Dot(twistAxis, desiredForeDir) * twistAngle;
        if (!float.IsNaN(projectedTwist) && Mathf.Abs(projectedTwist) > 0.01f)
            arm.forearm.rotation = Quaternion.AngleAxis(projectedTwist * 0.45f, desiredForeDir) * arm.forearm.rotation;

        arm.hand.rotation = desiredHandRot;
    }

    private static void ApplyFingerPose(FingerChain fc, float angleDeg)
    {
        if (fc.b1 != null) fc.b1.localRotation = fc.bind1 * Quaternion.Euler(fc.curlAxis * angleDeg);
        if (fc.b2 != null) fc.b2.localRotation = fc.bind2 * Quaternion.Euler(fc.curlAxis * (angleDeg * 1.15f));
        if (fc.b3 != null) fc.b3.localRotation = fc.bind3 * Quaternion.Euler(fc.curlAxis * (angleDeg * 0.85f));
    }
}
