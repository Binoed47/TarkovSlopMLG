using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public class EnemySpawner : MonoBehaviour
{
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private RuntimeAnimatorController enemyAnimatorController;
    [SerializeField] private FirstPersonWalker player;
    [SerializeField] private int maxAlive = 4;
    [SerializeField] private int spawnOnStart = 2;
    [SerializeField] private float spawnInterval = 6f;
    [SerializeField] private float minSpawnDistance = 12f;
    [SerializeField] private float maxSpawnDistance = 24f;

    private EnemyTarget[] activeEnemies;

    private void Start()
    {
        if (player == null)
            player = FindAnyObjectByType<FirstPersonWalker>();

        activeEnemies = new EnemyTarget[Mathf.Max(1, maxAlive)];

        EnemyTarget[] existing = FindObjectsByType<EnemyTarget>();
        int idx = 0;
        for (int i = 0; i < existing.Length && idx < activeEnemies.Length; i++)
        {
            if (!existing[i].IsDead)
            {
                activeEnemies[idx] = existing[i];
                idx++;
            }
        }

        for (int i = idx; i < Mathf.Min(spawnOnStart, activeEnemies.Length); i++)
            SpawnOne(i);

        StartCoroutine(SpawnLoop());
    }

    private IEnumerator SpawnLoop()
    {
        while (true)
        {
            yield return new WaitForSeconds(spawnInterval);
            if (player == null || player.IsDead)
                continue;

            for (int i = 0; i < activeEnemies.Length; i++)
            {
                if (activeEnemies[i] == null || activeEnemies[i].IsDead)
                {
                    SpawnOne(i);
                    break;
                }
            }
        }
    }

    private void SpawnOne(int slot)
    {
        if (enemyPrefab == null || player == null)
            return;

        Vector3 spawnPos = PickSpawnPosition();
        Vector3 lookDir = player.transform.position - spawnPos;
        lookDir.y = 0f;
        Quaternion rot = lookDir.sqrMagnitude > 0.01f
            ? Quaternion.LookRotation(lookDir.normalized, Vector3.up)
            : Quaternion.identity;

        GameObject obj = Instantiate(enemyPrefab, spawnPos, rot);
        obj.name = "OrkAssasin_" + slot;

        Animator anim = obj.GetComponentInChildren<Animator>();
        if (anim != null && enemyAnimatorController != null)
        {
            anim.runtimeAnimatorController = enemyAnimatorController;
            anim.applyRootMotion = false;
        }

        if (obj.GetComponent<CapsuleCollider>() == null)
        {
            CapsuleCollider bodyCol = obj.AddComponent<CapsuleCollider>();
            bodyCol.height = 1.55f;
            bodyCol.radius = 0.40f;
            bodyCol.center = new Vector3(0f, 0.78f, 0f);
        }

        foreach (Transform t in obj.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Head1" || t.name == "ORK_Head")
            {
                if (t.GetComponent<SphereCollider>() == null)
                {
                    SphereCollider headCol = t.gameObject.AddComponent<SphereCollider>();
                    headCol.center = new Vector3(0f, 0.08f, 0f);
                    headCol.radius = 0.22f;
                }
                break;
            }
        }

        EnemyTarget target = obj.GetComponent<EnemyTarget>();
        if (target == null)
            target = obj.AddComponent<EnemyTarget>();

        activeEnemies[slot] = target;
    }

    private Vector3 PickSpawnPosition()
    {
        Vector3 center = player.transform.position;
        float angle = Random.Range(0f, Mathf.PI * 2f);
        float dist = Random.Range(minSpawnDistance, maxSpawnDistance);
        Vector3 pos = center + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);

        if (Physics.Raycast(pos + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 40f, ~0, QueryTriggerInteraction.Ignore))
            pos.y = hit.point.y;
        else
            pos.y = 0f;

        if (NavMesh.SamplePosition(pos, out NavMeshHit navHit, 6f, NavMesh.AllAreas))
            pos = navHit.position;

        return pos;
    }
}
