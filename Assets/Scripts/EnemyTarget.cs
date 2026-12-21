using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public class EnemyTarget : MonoBehaviour
{
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float chaseRange = 26f;
    [SerializeField] private float attackRange = 1.95f;
    [SerializeField] private float moveSpeed = 3.5f;
    [SerializeField] private float attackDamage = 55f;
    [SerializeField] private float attackCooldown = 1.35f;
    [SerializeField] private float attackWindup = 0.42f;
    [SerializeField] private Color hitFlashColor = new Color(0.9f, 0.22f, 0.22f, 1f);
    [SerializeField] private float flashDuration = 0.08f;

    [Header("Hit Jiggle Bones")]
    [SerializeField] private float jiggleStiffness = 140f;
    [SerializeField] private float jiggleDamping = 10f;
    [SerializeField] private float jiggleBodyImpulse = 420f;
    [SerializeField] private float jiggleHeadImpulse = 620f;
    [SerializeField] private float jiggleMaxAngle = 32f;

    [Header("Ragdoll")]
    [SerializeField] private bool ragdollEnabled = true;
    [SerializeField] private float ragdollForce = 24f;
    [SerializeField] private float ragdollCleanupDelay = 14f;
    [SerializeField] private int ragdollIgnoreDepth = 5;
    [SerializeField] private float physicalDeathDuration = 0.85f;
    [SerializeField] private float deathMuscleTorque = 180f;
    [SerializeField] private float deathMuscleDamping = 18f;
    [SerializeField] private float deathUprightAssist = 140f;

    public bool IsDead => isDead;

    private struct JiggleBone
    {
        public Transform bone;
        public float weight;
        public Vector3 angleOffset;
        public Vector3 angleVel;
        public bool isHead;
    }

    private float currentHealth;
    private float attackTimer;
    private float hitAnimCooldown;
    private float hitStaggerTimer;
    private bool isAttacking;
    private bool isDead;
    private float fallProgress;
    private Quaternion startRot;
    private Quaternion fallRot;

    private FirstPersonWalker player;
    private Animator animator;
    private NavMeshAgent agent;
    private Material[] materials;
    private Color[] baseColors;
    private Coroutine flashRoutine;
    private Coroutine attackRoutine;
    private JiggleBone[] jiggleBones;

    private void Awake()
    {
        currentHealth = maxHealth;
        player = FindAnyObjectByType<FirstPersonWalker>();
        animator = GetComponentInChildren<Animator>();
        agent = GetComponent<NavMeshAgent>();
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit navHit, 8f, NavMesh.AllAreas))
        {
            transform.position = navHit.position;
            if (agent == null)
                agent = gameObject.AddComponent<NavMeshAgent>();
            agent.speed = moveSpeed;
            agent.stoppingDistance = attackRange * 0.85f;
            agent.angularSpeed = 480f;
            agent.acceleration = 14f;
            agent.radius = 0.42f;
            agent.height = 1.8f;
            agent.updateRotation = false;
        }
        else if (agent != null)
        {
            agent.enabled = false;
        }

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        UpgradeLegacyMaterials(renderers);

        int totalMats = 0;
        for (int i = 0; i < renderers.Length; i++)
            totalMats += renderers[i].sharedMaterials.Length;

        materials = new Material[totalMats];
        baseColors = new Color[totalMats];
        int idx = 0;
        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] instMats = renderers[i].materials;
            for (int j = 0; j < instMats.Length; j++)
            {
                materials[idx] = instMats[j];
                baseColors[idx] = instMats[j] != null && instMats[j].HasProperty("_BaseColor")
                    ? instMats[j].GetColor("_BaseColor")
                    : Color.white;
                idx++;
            }
        }

        CollectJiggleBones();
    }

    private void CollectJiggleBones()
    {
        Transform[] all = GetComponentsInChildren<Transform>(true);
        int count = 0;
        for (int i = 0; i < all.Length; i++)
        {
            if (GetBoneJiggleWeight(all[i].name, out _) > 0f)
                count++;
        }

        jiggleBones = new JiggleBone[count];
        int idx = 0;
        for (int i = 0; i < all.Length; i++)
        {
            float w = GetBoneJiggleWeight(all[i].name, out bool isHead);
            if (w > 0f)
            {
                jiggleBones[idx] = new JiggleBone
                {
                    bone = all[i],
                    weight = w,
                    isHead = isHead
                };
                idx++;
            }
        }
    }

    private static float GetBoneJiggleWeight(string name, out bool isHead)
    {
        isHead = false;
        if (name.Contains("Ctrl") || name.Contains("Effector"))
            return 0f;

        switch (name)
        {
            case "ORK_Head":
                isHead = true;
                return 1.2f;
            case "ORK_Neck":
                return 0.85f;
            case "ORK_Spine2":
                return 0.95f;
            case "ORK_Spine1":
                return 0.75f;
            case "ORK_Spine":
                return 0.55f;
            case "ORK_Hips":
                return 0.35f;
            case "toga_front":
            case "toga_front1":
            case "toga_back1":
            case "toga_back2":
                return 0.45f;
            default:
                return 0f;
        }
    }

    private void UpgradeLegacyMaterials(Renderer[] renderers)
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
            return;

        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] mats = renderers[i].sharedMaterials;
            for (int j = 0; j < mats.Length; j++)
            {
                Material mat = mats[j];
                if (mat == null || mat.shader == null)
                    continue;
                string shaderName = mat.shader.name;
                if (shaderName == "Standard" || shaderName == "Hidden/InternalErrorShader" || shaderName.Contains("Two_Sided"))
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

    public void TakeDamage(float amount, Vector3 hitDir)
    {
        TakeDamage(amount, hitDir, null, transform.position + Vector3.up * 1.1f);
    }

    public void TakeDamage(float amount, Vector3 hitDir, Transform hitBone, Vector3 hitPoint)
    {
        if (isDead)
            return;

        currentHealth -= amount;
        ApplyHitJiggle(hitDir, hitBone, hitPoint);

        if (flashRoutine != null)
            StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashHit());

        if (currentHealth <= 0f)
        {
            isDead = true;
            if (attackRoutine != null)
            {
                StopCoroutine(attackRoutine);
                attackRoutine = null;
            }
            isAttacking = false;

            foreach (Collider col in GetComponentsInChildren<Collider>(true))
                col.enabled = false;

            if (agent != null)
                agent.enabled = false;

            if (ragdollEnabled && animator != null)
            {
                ActivateRagdoll(hitDir, hitPoint);
            }
            else if (animator != null)
            {
                animator.SetFloat("Speed", 0f);
                animator.SetTrigger("Die");
            }
            else
            {
                startRot = transform.rotation;
                Vector3 flatDir = new Vector3(hitDir.x, 0f, hitDir.z);
                if (flatDir.sqrMagnitude < 0.001f)
                    flatDir = -transform.forward;
                fallRot = Quaternion.LookRotation(flatDir.normalized, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
            }

            if (ragdollCleanupDelay > 0f)
                Destroy(gameObject, ragdollCleanupDelay);
            return;
        }

        if (!isAttacking && hitAnimCooldown <= 0f)
        {
            hitAnimCooldown = 1.2f;
            hitStaggerTimer = 0.22f;
            if (animator != null)
                animator.SetTrigger("Hit");
        }
    }

    private void ApplyHitJiggle(Vector3 hitDir, Transform hitBone, Vector3 hitPoint)
    {
        if (jiggleBones.Length == 0)
            return;

        Vector3 flatDir = hitDir.sqrMagnitude > 0.001f ? hitDir.normalized : -transform.forward;
        Vector3 worldAxis = Vector3.Cross(Vector3.up, flatDir).normalized;
        if (worldAxis.sqrMagnitude < 0.001f)
            worldAxis = transform.right;

        bool hitHead = hitBone != null && hitBone.name.IndexOf("Head", System.StringComparison.OrdinalIgnoreCase) >= 0;
        float twistSign = Random.value < 0.5f ? -1f : 1f;

        for (int i = 0; i < jiggleBones.Length; i++)
        {
            JiggleBone jb = jiggleBones[i];
            if (jb.bone == null)
                continue;

            float boost = 1f;
            if (hitBone != null && (jb.bone == hitBone || jb.bone.IsChildOf(hitBone) || hitBone.IsChildOf(jb.bone)))
                boost = 1.45f;
            else if (hitHead && jb.isHead)
                boost = 1.6f;

            float distFalloff = 1f / (1f + Vector3.Distance(jb.bone.position, hitPoint) * 1.4f);
            float impulse = (jb.isHead ? jiggleHeadImpulse : jiggleBodyImpulse) * jb.weight * boost * Mathf.Max(0.35f, distFalloff);
            Vector3 randomTwist = Vector3.up * (impulse * 0.28f * twistSign * Random.Range(0.5f, 1.1f));
            jb.angleVel += worldAxis * impulse + randomTwist;
            jiggleBones[i] = jb;
        }
    }

    private void ActivateRagdoll(Vector3 hitDir, Vector3 hitPoint)
    {
        animator.enabled = false;

        string[] boneNames =
        {
            "ORK_Hips",
            "ORK_Spine",
            "ORK_Spine1",
            "ORK_Spine2",
            "ORK_Head",
            "ORK_LeftArm",
            "ORK_RightArm",
            "ORK_LeftForeArm",
            "ORK_RightForeArm",
            "ORK_LeftUpLeg",
            "ORK_RightUpLeg",
            "ORK_LeftLeg",
            "ORK_RightLeg"
        };

        string[] parentNames =
        {
            null,
            "ORK_Hips",
            "ORK_Spine",
            "ORK_Spine1",
            "ORK_Spine2",
            "ORK_Spine2",
            "ORK_Spine2",
            "ORK_LeftArm",
            "ORK_RightArm",
            "ORK_Hips",
            "ORK_Hips",
            "ORK_LeftUpLeg",
            "ORK_RightUpLeg"
        };

        float[] masses =
        {
            14f, 8f, 8f, 10f, 4.5f,
            3.5f, 3.5f, 2.2f, 2.2f,
            7f, 7f, 4.5f, 4.5f
        };

        float[] radii =
        {
            0.16f, 0.14f, 0.14f, 0.16f, 0.13f,
            0.075f, 0.075f, 0.06f, 0.06f,
            0.095f, 0.095f, 0.075f, 0.075f
        };

        Transform[] all = GetComponentsInChildren<Transform>(true);
        Rigidbody[] bodies = new Rigidbody[boneNames.Length];
        Collider[] colliders = new Collider[boneNames.Length];
        int[] parentIndices = new int[boneNames.Length];
        Quaternion[] poseLocalRots = new Quaternion[boneNames.Length];

        for (int i = 0; i < boneNames.Length; i++)
        {
            parentIndices[i] = -1;
            Transform t = FindBone(all, boneNames[i]);
            if (t == null)
                continue;

            poseLocalRots[i] = t.localRotation;

            Rigidbody rb = t.gameObject.AddComponent<Rigidbody>();
            rb.mass = masses[i];
            rb.linearDamping = 0.25f;
            rb.angularDamping = 0.8f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            bodies[i] = rb;

            if (boneNames[i] == "ORK_Head")
            {
                SphereCollider sc = t.gameObject.AddComponent<SphereCollider>();
                sc.radius = radii[i];
                sc.center = new Vector3(0f, 0.06f, 0f);
                colliders[i] = sc;
            }
            else
            {
                CapsuleCollider cc = t.gameObject.AddComponent<CapsuleCollider>();
                cc.radius = radii[i];
                cc.height = radii[i] * 2.6f;
                cc.direction = 1;
                colliders[i] = cc;
            }
        }

        for (int i = 1; i < boneNames.Length; i++)
        {
            if (bodies[i] == null || parentNames[i] == null)
                continue;

            int parentIdx = -1;
            for (int p = 0; p < boneNames.Length; p++)
            {
                if (boneNames[p] == parentNames[i])
                {
                    parentIdx = p;
                    break;
                }
            }
            if (parentIdx < 0 || bodies[parentIdx] == null)
                continue;

            parentIndices[i] = parentIdx;
            CharacterJoint joint = bodies[i].gameObject.AddComponent<CharacterJoint>();
            joint.connectedBody = bodies[parentIdx];
            joint.enableProjection = true;
            joint.lowTwistLimit = new SoftJointLimit { limit = -35f };
            joint.highTwistLimit = new SoftJointLimit { limit = 35f };
            joint.swing1Limit = new SoftJointLimit { limit = 40f };
            joint.swing2Limit = new SoftJointLimit { limit = 30f };
        }

        IgnoreRagdollNeighbours(colliders, parentIndices, ragdollIgnoreDepth);

        Vector3 dir = hitDir.sqrMagnitude > 0.001f ? hitDir.normalized : -transform.forward;
        Rigidbody closest = null;
        float bestDist = float.MaxValue;
        for (int i = 0; i < bodies.Length; i++)
        {
            if (bodies[i] == null)
                continue;
            float d = Vector3.SqrMagnitude(bodies[i].position - hitPoint);
            if (d < bestDist)
            {
                bestDist = d;
                closest = bodies[i];
            }
        }

        Vector3 impulse = (dir + Vector3.up * 0.2f).normalized * ragdollForce;
        if (closest != null)
            closest.AddForceAtPosition(impulse, hitPoint, ForceMode.Impulse);
        if (bodies[3] != null && bodies[3] != closest)
            bodies[3].AddForce(impulse * 0.45f, ForceMode.Impulse);

        if (physicalDeathDuration > 0f)
            StartCoroutine(PhysicalDeathRoutine(bodies, parentIndices, poseLocalRots, dir));
    }

    private static void IgnoreRagdollNeighbours(Collider[] colliders, int[] parentIndices, int maxDepth)
    {
        int n = colliders.Length;
        for (int i = 0; i < n; i++)
        {
            if (colliders[i] == null)
                continue;
            for (int j = i + 1; j < n; j++)
            {
                if (colliders[j] == null)
                    continue;
                if (GetBoneGraphDistance(i, j, parentIndices) <= maxDepth)
                    Physics.IgnoreCollision(colliders[i], colliders[j], true);
            }
        }
    }

    private static int GetBoneGraphDistance(int a, int b, int[] parentIndices)
    {
        int distA = 0;
        for (int curA = a; curA >= 0 && distA <= 16; curA = parentIndices[curA], distA++)
        {
            int distB = 0;
            for (int curB = b; curB >= 0 && distB <= 16; curB = parentIndices[curB], distB++)
            {
                if (curA == curB)
                    return distA + distB;
            }
        }
        return int.MaxValue;
    }

    private IEnumerator PhysicalDeathRoutine(Rigidbody[] bodies, int[] parentIndices, Quaternion[] poseLocalRots, Vector3 hitDir)
    {
        float elapsed = 0f;
        Vector3 fallAxis = Vector3.Cross(Vector3.up, hitDir).normalized;
        if (fallAxis.sqrMagnitude < 0.001f)
            fallAxis = transform.right;

        while (elapsed < physicalDeathDuration)
        {
            elapsed += Time.fixedDeltaTime;
            float t = Mathf.Clamp01(elapsed / physicalDeathDuration);
            float strength = (1f - t) * (1f - t);

            if (bodies[0] != null)
                bodies[0].AddForce(Vector3.up * (deathUprightAssist * strength), ForceMode.Force);
            if (bodies[3] != null)
                bodies[3].AddTorque(fallAxis * (deathMuscleTorque * 0.55f * t * strength), ForceMode.Force);

            for (int i = 1; i < bodies.Length; i++)
            {
                Rigidbody rb = bodies[i];
                int p = parentIndices[i];
                if (rb == null || p < 0 || bodies[p] == null)
                    continue;

                Quaternion targetWorld = bodies[p].rotation * poseLocalRots[i];
                Quaternion delta = targetWorld * Quaternion.Inverse(rb.rotation);
                delta.ToAngleAxis(out float angleDeg, out Vector3 axis);
                if (angleDeg > 180f)
                    angleDeg -= 360f;
                if (float.IsNaN(axis.x) || axis.sqrMagnitude < 0.0001f)
                    continue;

                float angleRad = angleDeg * Mathf.Deg2Rad;
                Vector3 torque = axis.normalized * (angleRad * deathMuscleTorque * strength)
                               - rb.angularVelocity * (deathMuscleDamping * strength);
                rb.AddTorque(torque, ForceMode.Force);
            }

            yield return new WaitForFixedUpdate();
        }
    }

    private static Transform FindBone(Transform[] bones, string name)
    {
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i].name == name)
                return bones[i];
        }
        return null;
    }

    private void LateUpdate()
    {
        if (jiggleBones.Length == 0)
            return;

        float dt = Mathf.Min(Time.deltaTime, 0.033f);

        for (int i = 0; i < jiggleBones.Length; i++)
        {
            JiggleBone jb = jiggleBones[i];
            if (jb.bone == null)
                continue;

            Vector3 accel = -jiggleStiffness * jb.angleOffset - jiggleDamping * jb.angleVel;
            jb.angleVel += accel * dt;
            jb.angleOffset += jb.angleVel * dt;

            if (jb.angleOffset.sqrMagnitude > jiggleMaxAngle * jiggleMaxAngle)
                jb.angleOffset = jb.angleOffset.normalized * jiggleMaxAngle;

            if (jb.angleOffset.sqrMagnitude > 0.0001f)
                jb.bone.rotation = Quaternion.Euler(jb.angleOffset) * jb.bone.rotation;

            jiggleBones[i] = jb;
        }
    }

    private void Update()
    {
        if (attackTimer > 0f)
            attackTimer -= Time.deltaTime;
        if (hitAnimCooldown > 0f)
            hitAnimCooldown -= Time.deltaTime;
        if (hitStaggerTimer > 0f)
            hitStaggerTimer -= Time.deltaTime;

        if (isDead)
        {
            if (animator == null && fallProgress < 1f)
            {
                fallProgress = Mathf.MoveTowards(fallProgress, 1f, Time.deltaTime * 2.4f);
                transform.rotation = Quaternion.Slerp(startRot, fallRot, fallProgress * fallProgress);
            }
            return;
        }

        bool useNavMesh = agent != null && agent.enabled && agent.isOnNavMesh;

        if (player == null || player.IsDead)
        {
            if (useNavMesh)
                agent.isStopped = true;
            if (animator != null)
                animator.SetFloat("Speed", 0f);
            return;
        }

        Vector3 toPlayer = player.transform.position - transform.position;
        toPlayer.y = 0f;
        float dist = toPlayer.magnitude;

        if (dist <= chaseRange && dist > 0.01f)
        {
            Quaternion targetRot = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 8f);

            if (!isAttacking && hitStaggerTimer <= 0f && dist > attackRange)
            {
                if (useNavMesh)
                {
                    agent.isStopped = false;
                    agent.speed = moveSpeed;
                    agent.SetDestination(player.transform.position);
                    if (animator != null)
                        animator.SetFloat("Speed", agent.velocity.magnitude);
                }
                else
                {
                    transform.position += toPlayer.normalized * (moveSpeed * Time.deltaTime);
                    if (animator != null)
                        animator.SetFloat("Speed", moveSpeed);
                }
            }
            else
            {
                StopAgent(useNavMesh);

                if (!isAttacking && dist <= attackRange && attackTimer <= 0f)
                    attackRoutine = StartCoroutine(AttackRoutine());
            }
        }
        else
        {
            StopAgent(useNavMesh);
        }
    }

    private void StopAgent(bool useNavMesh)
    {
        if (useNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
        if (animator != null)
            animator.SetFloat("Speed", 0f);
    }

    private IEnumerator AttackRoutine()
    {
        isAttacking = true;
        attackTimer = attackCooldown;

        if (animator != null)
            animator.SetTrigger("Attack");

        yield return new WaitForSeconds(attackWindup);

        if (!isDead && player != null && !player.IsDead)
        {
            Vector3 diff = player.transform.position - transform.position;
            diff.y = 0f;
            if (diff.magnitude <= attackRange + 0.65f)
                player.TakeDamage(attackDamage);
        }

        yield return new WaitForSeconds(0.45f);
        isAttacking = false;
        attackRoutine = null;
    }

    private IEnumerator FlashHit()
    {
        for (int i = 0; i < materials.Length; i++)
        {
            if (materials[i] != null && materials[i].HasProperty("_BaseColor"))
                materials[i].SetColor("_BaseColor", hitFlashColor);
        }

        yield return new WaitForSeconds(flashDuration);

        for (int i = 0; i < materials.Length; i++)
        {
            if (materials[i] != null && materials[i].HasProperty("_BaseColor"))
                materials[i].SetColor("_BaseColor", baseColors[i]);
        }
        flashRoutine = null;
    }
}
