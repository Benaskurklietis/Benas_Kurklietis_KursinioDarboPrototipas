// Šis kodas buvo sugeneruotas naudojant Codex.
// Užklausos esmė: generuoti priešus atsitiktinėse vietose aplink žaidėją.
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(75)]
[DisallowMultipleComponent]
public class EnemySpawner : MonoBehaviour
{
    [Header("Nuorodos")]
    public EnemyMovement enemyPrefab;
    [HideInInspector] public Transform planet;
    [HideInInspector] public PlayerHealth player;
    [Header("Generavimas")]
    [Min(0)] public int maxEnemies = 20;
    [Min(0.02f)] public float spawnInterval = 2f;
    [Min(0f)] public float minSpawnDistance = 10f;
    [Min(0f)] public float maxSpawnDistance = 25f;

    // vietos paieskos bandymu skaiciu ribojam, kad generavimas neuztruktu per ilgai
    private const int MaxSpawnAttempts = 12;
    private const float PlanetRadius = 50f;
    private readonly List<GameObject> spawnedEnemies = new List<GameObject>();
    private MeshCollider planetCollider;
    private CapsuleCollider prefabCollider;
    private float nextSpawnTime;

    // pries skaiciuodami priesus is saraso pasalinam jau sunaikintus objektus
    public int ActiveEnemyCount
    {
        get
        {
            RemoveDestroyedEnemies();
            return spawnedEnemies.Count;
        }
    }

    private void Start()
    {
        // nepriskirtos planetos ir zaidejo ieskom scenoje
        if (planet == null)
        {
            CubeSphereGenerator generator = FindFirstObjectByType<CubeSphereGenerator>();
            if (generator != null)
                planet = generator.transform;
        }
        if (player == null)
            player = FindFirstObjectByType<PlayerHealth>();
        if (planet != null)
            planetCollider = planet.GetComponent<MeshCollider>();
        if (enemyPrefab != null)
            prefabCollider = enemyPrefab.GetComponent<CapsuleCollider>();

        // tikrinam, kad priesas butu prefab su vertikalia kapsule ir be rigidbody
        if (planetCollider == null || player == null || prefabCollider == null ||
            !prefabCollider.enabled || prefabCollider.isTrigger || prefabCollider.direction != 1 ||
            !enemyPrefab.enabled || enemyPrefab.GetComponentInChildren<Rigidbody>(true) != null ||
            enemyPrefab.gameObject.scene.IsValid())
        {
            Debug.LogError("EnemySpawner: netinkamas Enemy Prefab, Planet arba Player.", this);
            enabled = false;
        }
    }

    private void OnValidate()
    {
        // ribojam priesu kieki ir islaikom teigiama generavimo intervala
        maxEnemies = Mathf.Max(0, maxEnemies);
        spawnInterval = Mathf.Max(0.02f, spawnInterval);
        // atstuma ribojam puse bazines sferos apskritimo ilgio
        minSpawnDistance = Mathf.Clamp(minSpawnDistance, 0f, Mathf.PI * PlanetRadius);
        maxSpawnDistance = Mathf.Clamp(maxSpawnDistance, minSpawnDistance, Mathf.PI * PlanetRadius);
    }

    private void Update()
    {
        // per pauze arba zaidejui mirus priesu negeneruojam
        if (player == null || player.IsDead || Time.timeScale <= 0f)
            return;

        RemoveDestroyedEnemies();
        // sumazinus limita pasalinam saraso pabaigoje esancius papildomus priesus
        while (spawnedEnemies.Count > maxEnemies)
        {
            int last = spawnedEnemies.Count - 1;
            Destroy(spawnedEnemies[last]);
            spawnedEnemies.RemoveAt(last);
        }
        // naujos vietos ieskom tik suejus nustatytam intervalui
        if (Time.time < nextSpawnTime)
            return;
        nextSpawnTime = Time.time + spawnInterval;
        TrySpawnEnemy();
    }

    private bool TrySpawnEnemy()
    {
        RemoveDestroyedEnemies();
        // nepradedam paieskos be pavirsiaus arba jau pasiekus priesu limita
        if (Time.timeScale <= 0f || player == null || player.IsDead || enemyPrefab == null ||
            planetCollider == null || !planetCollider.enabled || planetCollider.sharedMesh == null ||
            prefabCollider == null || spawnedEnemies.Count >= maxEnemies)
            return false;

        // randam krypti nuo planetos centro i zaideja
        Vector3 playerUp = (player.transform.position - planet.position).normalized;
        Physics.SyncTransforms();
        // kelis kartus bandom rasti tinkama ir neuzimta atsiradimo vieta
        for (int attempt = 0; attempt < MaxSpawnAttempts; attempt++)
        {
            float distance = Random.Range(minSpawnDistance, maxSpawnDistance);
            // lanko atstuma padalijam is spindulio ir gaunam kampa radianais
            float angle = distance / PlanetRadius;
            // parenkam atsitiktine krypti i sali nuo zaidejo, o ne aukstyn ar zemyn
            Vector3 tangent = Vector3.ProjectOnPlane(Random.onUnitSphere, playerUp).normalized;
            if (tangent.sqrMagnitude < 0.001f)
                continue;
            // pagal kampa ir sonine krypti randam naujos vietos krypti nuo planetos centro
            Vector3 spawnUp = playerUp * Mathf.Cos(angle) + tangent * Mathf.Sin(angle);
            // priesa pastatom statmenai planetai ir atsitiktinai pasukam aplink jo vertikalia asi
            Quaternion upright = Quaternion.FromToRotation(Vector3.up, spawnUp);
            Quaternion turn = Quaternion.AngleAxis(Random.Range(0f, 360f), spawnUp);
            Quaternion rotation = turn * upright;

            if (!EnemyMovement.TryGetSurfacePosition(planetCollider, prefabCollider, spawnUp, rotation,
                out Vector3 position, out Vector3 normal))
                continue;
            // patikrinam ar pasirinkta vieta nera uzimta
            if (!EnemyMovement.IsPositionFree(prefabCollider, position, rotation))
                continue;

            // sukuriam priesa pasirinktoje vietoje
            EnemyMovement enemy = Instantiate(enemyPrefab, position, rotation);
            // priskiriam priesui planeta ir zaideja
            enemy.planet = planet;
            enemy.player = player;
            // aktyvuojam priesa ir pridedam ji i sugeneruotu priesu sarasa
            enemy.gameObject.SetActive(true);
            spawnedEnemies.Add(enemy.gameObject);
            // atnaujinam fizikos duomenis, kad kiti priesai neatsirastu toje pacioje vietoje
            Physics.SyncTransforms();
            return true;
        }
        return false;
    }

    private void RemoveDestroyedEnemies()
    {
        // sarasas tikrinamas nuo galo, kad salinant nesikeistu dar netikrintu elementu vietos
        for (int index = spawnedEnemies.Count - 1; index >= 0; index--)
        {
            if (spawnedEnemies[index] == null)
                spawnedEnemies.RemoveAt(index);
        }
    }

    // sunaikinus generatoriu pasalinam ir jo sukurtus priesus
    private void OnDestroy()
    {
        foreach (GameObject enemy in spawnedEnemies)
        {
            if (enemy != null)
                Destroy(enemy);
        }
    }
}
