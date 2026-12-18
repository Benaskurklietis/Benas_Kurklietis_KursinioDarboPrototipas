// Šis kodas buvo sugeneruotas naudojant Codex.
// Užklausos esmė: realizuoti priešų judėjimą sferinės planetos paviršiumi link žaidėjo.
// Rezultatas dalinai koreguotas.
using UnityEngine;

[DefaultExecutionOrder(50)]
[DisallowMultipleComponent]
[RequireComponent(typeof(EnemyHealth), typeof(CapsuleCollider))]
public class EnemyMovement : MonoBehaviour
{
    [Header("Nuorodos")]
    public Transform planet;
    public PlayerHealth player;

    [Header("Persekiojimas")]
    [Min(0.1f)] public float detectionRange = 40f;
    [Min(0f)] public float moveSpeed = 3f;
    [Min(0f)] public float rotationSpeed = 180f;

    [Header("Puolimas")]
    [Min(0f)] public float attackDamage = 10f;
    [Min(0.01f)] public float attackInterval = 1f;

    private const float MaxSlopeAngle = 60f;
    private const float SurfaceClearance = 0.05f;
    private const float MaxStepHeight = 0.5f;
    private const float AttackReach = 0.1f;
    private EnemyHealth health;
    private CapsuleCollider bodyCollider;
    private CapsuleCollider playerCollider;
    private MeshCollider planetCollider;
    private Vector3 surfaceNormal;
    private float nextAttackTime;

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        bodyCollider = GetComponent<CapsuleCollider>();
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
        if (player != null)
            playerCollider = player.GetComponentInChildren<CapsuleCollider>();

        // judeti leidziam tik su tinkama vertikalia kapsule ir be rigidbody
        if (planetCollider == null || playerCollider == null || bodyCollider.isTrigger ||
            !bodyCollider.enabled || bodyCollider.direction != 1 ||
            GetComponentInParent<Rigidbody>() != null || GetComponentInChildren<Rigidbody>() != null)
        {
            Debug.LogError("EnemyMovement: netinkamos Planet, Player arba priešo koliderio nuorodos.", this);
            enabled = false;
            return;
        }

        // prieso virsu nukreipiam nuo planetos centro
        Vector3 up = (transform.position - planet.position).normalized;
        Quaternion rotation = Quaternion.FromToRotation(transform.up, up) * transform.rotation;
        // pradine vieta pritaikom tik radus atrama ir laisva vieta kapsulei
        if (TryGetSurfacePosition(planetCollider, bodyCollider, up, rotation, out Vector3 position, out surfaceNormal) &&
            IsPositionFree(bodyCollider, position, rotation))
        {
            transform.SetPositionAndRotation(position, rotation);
            Physics.SyncTransforms();
        }
    }

    private void OnValidate()
    {
        // inspector reiksmes ribojam, kad atstumai, greiciai ir zala netaptu neigiami
        detectionRange = Mathf.Max(0.1f, detectionRange);
        moveSpeed = Mathf.Max(0f, moveSpeed);
        rotationSpeed = Mathf.Max(0f, rotationSpeed);
        attackDamage = Mathf.Max(0f, attackDamage);
        attackInterval = Mathf.Max(0.01f, attackInterval);
    }

    private void Update()
    {
        // ilgo kadro judejimo laika ribojam, kad priesas nedarytu per didelio suolio
        float deltaTime = Mathf.Min(Time.deltaTime, 0.1f);
        TickMovement(deltaTime);
    }

    private void TickMovement(float deltaTime)
    {
        // judeti ir pulti nustojam per pauze, mirus arba dingus pavirsiui
        if (deltaTime <= 0f || Time.timeScale <= 0f || health.IsDead || player == null ||
            player.IsDead || planetCollider == null || !planetCollider.enabled || planetCollider.sharedMesh == null)
            return;

        // nustatom krypti nuo planetos centro i priesa
        Vector3 up = (transform.position - planet.position).normalized;
        // nustatom krypti nuo prieso i zaideja
        Vector3 toPlayer = player.transform.position - transform.position;
        // pradine judejimo kryptis (priesas nejuda)
        Vector3 direction = Vector3.zero;
        // jei zaidejas yra aptikimo atstumu, bet dar nepasiektas puolimo atstumas
        if (toPlayer.magnitude <= detectionRange && PlayerDistance() > AttackReach)
        {
            // pritaikom judejimo krypti planetos liestine, kad priesas nejudetu per planetos vidu
            direction = Vector3.ProjectOnPlane(toPlayer, up).normalized;
        }
        // iskvieciam judejimo planetos pavirsiumi metoda
        MoveOnSurface(direction, up, deltaTime);
        // bandom pulti zaideja
        TryAttack();
    }

    private void MoveOnSurface(Vector3 direction, Vector3 up, float deltaTime)
    {
        // pirmiausia prieso virsu pritaikom dabartinei vietai ant planetos
        Quaternion rotation = Quaternion.FromToRotation(transform.up, up) * transform.rotation;
        if (direction.sqrMagnitude > 0.001f)
        {
            // i judejimo puse sukames palaipsniui pagal greiti laipsniais per sekunde
            Quaternion facing = Quaternion.LookRotation(direction, up);
            rotation = Quaternion.RotateTowards(rotation, facing, rotationSpeed * deltaTime);
        }

        // judejimo krypti pritaikom tikram reljefo nuolydziui
        Vector3 surfaceDirection = Vector3.ProjectOnPlane(direction, surfaceNormal).normalized;
        // vieno zingsnio ilgi ribojam kapsules spinduliu, kad neprasoktumem mazu kliuciu
        float step = Mathf.Min(moveSpeed * deltaTime, bodyCollider.radius * transform.lossyScale.x);
        Vector3 candidate = transform.position + surfaceDirection * step;
        // naujoje vietoje prieso virsu vel nukreipiam nuo planetos centro
        Vector3 candidateUp = (candidate - planet.position).normalized;
        rotation = Quaternion.FromToRotation(rotation * Vector3.up, candidateUp) * rotation;
        // tikrinam, ar numatytoje vietoje yra tinkama atrama
        if (!TryGetSurfacePosition(planetCollider, bodyCollider, candidateUp, rotation,
            out Vector3 position, out Vector3 normal))
            return;

        // lyginam dabartini ir nauja auksti nuo planetos centro
        float currentHeight = Vector3.Distance(transform.position, planet.position);
        float nextHeight = Vector3.Distance(position, planet.position);
        if (Mathf.Abs(nextHeight - currentHeight) > MaxStepHeight)
            return;
        // nejudam i uzimta vieta, taciau leidziam atsitraukti is susigrudimo
        if (!IsPositionFree(bodyCollider, position, rotation, allowMovingAway: true))
            return;

        // pritaikom patikrinta padeti ir isimenam naujo pavirsiaus nuolydi
        transform.SetPositionAndRotation(position, rotation);
        surfaceNormal = normal;
        Physics.SyncTransforms();
    }

    private float PlayerDistance()
    {
        // matuojam tarpa tarp kolideriu pavirsiu, o ne tarp veikeju centru
        Vector3 playerPoint = playerCollider.ClosestPoint(bodyCollider.bounds.center);
        Vector3 enemyPoint = bodyCollider.ClosestPoint(playerPoint);
        return Vector3.Distance(enemyPoint, playerPoint);
    }

    private void TryAttack()
    {
        // jei dar neatėjo kito smugio laikas arba zaidejas per toli, nepuolam
        if (Time.time < nextAttackTime || PlayerDistance() > AttackReach)
            return;
        // pasiimam prieso ir zaidejo kolideriu centru pozicijas
        Vector3 origin = bodyCollider.bounds.center;
        Vector3 target = playerCollider.bounds.center;
        // apskaiciuojam puolimo krypti ir atstuma
        Vector3 attackDirection = target - origin;
        float distance = attackDirection.magnitude;
        // naudojant Raycast patikrinam ar tarp prieso ir zaidejo nera planetos reljefo
        if (distance > 0.001f && planetCollider.Raycast(new Ray(origin, attackDirection.normalized), out RaycastHit hit, distance))
            return;
        // nustatom kada priesas vel gales pulti
        nextAttackTime = Time.time + attackInterval;
        // sumazinam zaidejo gyvybes
        player.TakeDamage(attackDamage);
    }

    internal static bool TryGetSurfacePosition(MeshCollider terrain, CapsuleCollider body,
        Vector3 up, Quaternion rotation, out Vector3 position, out Vector3 normal)
    {
        position = Vector3.zero;
        normal = up;
        Bounds bounds = terrain.bounds;
        Vector3 centre = terrain.transform.position;
        // spinduli pradedam uz planetos ribu ir nukreipiam i jos centra
        float rayLength = bounds.extents.magnitude + Vector3.Distance(bounds.center, centre) + 1f;
        Ray ray = new Ray(centre + up * rayLength, -up);
        // atmetam nerasta arba per statu pavirsiu
        if (!terrain.Raycast(ray, out RaycastHit surface, rayLength * 2f) ||
            Vector3.Angle(surface.normal, up) > MaxSlopeAngle)
            return false;

        // kapsule pakeliam virs rasto pavirsiaus, kad galetumem ja nuleisti is virsaus
        float probeHeight = body.height * Mathf.Abs(body.transform.lossyScale.y) + 2f;
        Vector3 probePosition = surface.point + up * probeHeight;
        GetCapsulePoints(body, probePosition, rotation, out Vector3 bottom, out Vector3 top, out float radius);
        // ieskom atramos visu kapsules plociu, kad jos krastai neilistu i reljefa
        RaycastHit[] supports = Physics.CapsuleCastAll(bottom, top, radius, -up, probeHeight * 2f,
            1 << terrain.gameObject.layer, QueryTriggerInteraction.Ignore);
        float nearest = float.PositiveInfinity;
        // is rastu atramu pasirenkam artimiausia butent planetos pavirsiu
        foreach (RaycastHit support in supports)
        {
            if (support.collider == terrain && support.distance < nearest)
            {
                nearest = support.distance;
                normal = support.normal;
            }
        }
        // atrama turi buti rasta ir jos nuolydis negali virsyti leistinos ribos
        if (float.IsPositiveInfinity(nearest) || Vector3.Angle(normal, up) > MaxSlopeAngle)
            return false;
        // nuleidziam kapsule iki atramos ir paliekam nedideli tarpa nuo pavirsiaus
        position = probePosition - up * (nearest - SurfaceClearance);
        return true;
    }

    internal static void GetCapsulePoints(CapsuleCollider body, Vector3 position, Quaternion rotation,
        out Vector3 bottom, out Vector3 top, out float radius)
    {
        // kapsules matmenis paverciam i pasaulio vienetus pagal objekto masteli
        Vector3 scale = body.transform.lossyScale;
        radius = body.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float halfHeight = Mathf.Max(radius, body.height * Mathf.Abs(scale.y) * 0.5f);
        // kapsules centro poslinki pritaikom numatytai objekto vietai ir pasukimui
        Vector3 centre = position + rotation * Vector3.Scale(body.center, scale);
        // atimam apvaliu galu spinduli ir randam tu galu centru poslinkius
        Vector3 halfSegment = rotation * Vector3.up * (halfHeight - radius);
        bottom = centre - halfSegment;
        top = centre + halfSegment;
    }

    // kuriant priesa reikalaujam laisvos vietos be persidengimu su kliutimis
    internal static bool IsPositionFree(CapsuleCollider body, Vector3 position, Quaternion rotation)
    {
        return IsPositionFree(body, position, rotation, allowMovingAway: false);
    }

    private static bool IsPositionFree(CapsuleCollider body, Vector3 position, Quaternion rotation, bool allowMovingAway)
    {
        // numatytoje vietoje surenkam kapsule lieciancias kliutis
        GetCapsulePoints(body, position, rotation, out Vector3 bottom, out Vector3 top, out float radius);
        Collider[] obstacles = Physics.OverlapCapsule(bottom, top, radius, ~0, QueryTriggerInteraction.Ignore);
        foreach (Collider obstacle in obstacles)
        {
            // paties prieso kolideriu nelaikom kliutimis
            if (obstacle.transform.IsChildOf(body.transform))
                continue;
            // susigrudus leidziam zingsni, kuris mazina persidengima su kitu priesu
            if (allowMovingAway && obstacle.GetComponentInParent<EnemyMovement>() != null)
            {
                // pirmiausia tikrinam persidengima numatytoje vietoje
                bool overlapsNext = Physics.ComputePenetration(body, position, rotation, obstacle,
                    obstacle.transform.position, obstacle.transform.rotation, out _, out float nextDepth);
                if (!overlapsNext)
                    continue;
                // numatyta persidengima lyginam su esamu, kad leistumem atsitraukti
                bool overlapsNow = Physics.ComputePenetration(body, body.transform.position, body.transform.rotation,
                    obstacle, obstacle.transform.position, obstacle.transform.rotation, out _, out float currentDepth);
                if (overlapsNow && nextDepth < currentDepth)
                    continue;
            }
            // likusi neignoruota kliutis reiskia, kad si vieta uzimta
            return false;
        }
        return true;
    }
}
