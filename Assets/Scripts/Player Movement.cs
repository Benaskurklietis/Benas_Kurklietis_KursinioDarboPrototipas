// Šis kodas buvo sugeneruotas naudojant Codex.
// Užklausos esmė: sukurti skriptą kuris leidzia valdyti žaidėjo judėjimą sferoje, judėjimą vandenyje ir kameros valdymą.
using UnityEngine;
using UnityEngine.Serialization;

[RequireComponent(typeof(Rigidbody))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Judėjimas")]
    [FormerlySerializedAs("moveSpeed")]
    [Tooltip("1 = įprastas ėjimo greitis (10 Unity vienetų per sekundę).")]
    public float walkSpeed = 1f;
    public float jumpForce = 6f;
    [Tooltip("Santykinis sprinto greitis: 1.5 = 150 % įprasto ėjimo greičio.")]
    [Min(0f)]
    public float sprintSpeed = 1.5f;
    [Header("Kolideris")]
    [FormerlySerializedAs("crouchCollider")]
    public CapsuleCollider bodyCollider;
    [Header("Kamera")]
    public Transform cameraPivot;
    public Camera playerCamera;
    public float mouseSensitivity = 2f;
    [Min(0.1f)]
    public float cameraDistance = 4f;
    public LayerMask cameraCollisionMask = ~0;
    [Header("Sferinė gravitacija")]
    public Transform planet;
    [Header("Žemės tikrinimas")]
    public LayerMask groundMask = ~0;
    public bool IsSprinting { get; private set; }
    public bool IsInWater { get; private set; }

    private const float SprintFOV = 75f;
    private const float FOVTransitionSpeed = 8f;
    private const float CollisionRadius = 0.3f;
    private const float CameraSmoothSpeed = 10f;
    private const float GravityStrength = 9.81f;
    // prie netolimo pavirsiaus pritraukiam, kad leidziantis slaitu nebutu trumpu atitrukimu
    private const float GroundSnapDistance = 0.3f;
    // trumpa laika po nulipimo nuo krasto dar leidziam suoli
    private const float CoyoteTime = 0.1f;
    private const float SpawnClearance = 0.05f;
    private const float BaseWalkSpeed = 10f;
    private const float GroundProbeLift = 0.1f;
    private const float GroundContactDistance = 0.06f;
    private const float MinimumGroundDot = 0.5f;
    private const float JumpGroundIgnoreTime = 0.1f;
    private readonly RaycastHit[] groundHits = new RaycastHit[16];
    private bool groundedLastStep;
    private bool jumpConsumed;
    // kol nera kontakto ar suolio, laikom, kad nuo ju praejo neribotai daug laiko
    private float timeSinceGrounded = float.PositiveInfinity;
    private float timeSinceJump = float.PositiveInfinity;
    private Rigidbody playerRigidbody;
    private PlayerHealth playerHealth;
    private bool IsControlBlocked => Time.timeScale <= 0f || (playerHealth != null && playerHealth.IsDead);

    private float verticalRotation = 0f;
    private Vector2 moveInput;
    private float pendingYaw;
    private bool jumpRequested;
    private readonly RaycastHit[] cameraHits = new RaycastHit[32];
    private Collider[] playerColliders;
    private Vector3 initialCameraOffset;
    private float currentCameraDistance = -1f;
    private bool sprintHeld;
    private float initialFOV;
    private CubeSphereGenerator planetGenerator;
    private const float WaterBoundaryHysteresis = 0.03f;
    void Awake()
    {
        playerRigidbody = GetComponent<Rigidbody>();
        playerHealth = GetComponentInParent<PlayerHealth>();
        // isjungiam iprasta gravitacija ir fizikos sukimasi, nes juos valdysim patys
        playerRigidbody.useGravity = false;
        playerRigidbody.isKinematic = false;
        playerRigidbody.freezeRotation = true;
        // tarp fizikos zingsniu zaidejo padeti ir pasukima rodom tolygiai
        playerRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
        // isimenam zaidejo koliderius, kad atsiradimo vieta tiktu visam kunui
        playerColliders = GetComponentsInChildren<Collider>();
        InitializeBodyCollider();
        // nepriskirtos planetos ieskom scenoje
        if (planet == null)
        {
            CubeSphereGenerator generator = FindFirstObjectByType<CubeSphereGenerator>();
            if (generator != null)
            {
                planet = generator.transform;
            }
        }

        if (planet == null)
        {
            Debug.LogError("PlayerMovement: nepriskirta planeta.", this);
            enabled = false;
            return;
        }
    }

    void Start()
    {
        // nepriskirtos kameros ieskom jos sukimosi atramos objektuose
        if (cameraPivot != null)
        {
            if (playerCamera == null)
            {
                playerCamera = cameraPivot.GetComponentInChildren<Camera>();
            }

            if (playerCamera != null)
            {
                // isimenam pradine kameros vieta jos sukimosi atramos atzvilgiu
                initialCameraOffset = cameraPivot.InverseTransformPoint(playerCamera.transform.position);
            }
        }

        // pradini matymo kampa issaugom, kad ji grazintumem baigus sprinta
        if (playerCamera != null)
        {
            initialFOV = playerCamera.fieldOfView;
        }

        // pries ieskodami atsiradimo vietos uztikrinam, kad reljefas jau sukurtas
        CubeSphereGenerator generator = planet.GetComponent<CubeSphereGenerator>();
        if (generator != null)
        {
            generator.EnsureGenerated();
        }

        if (!TryRespawn())
        {
            enabled = false;
            return;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        // uzblokavus valdyma istrinam ir anksciau sukauptas komandas
        if (IsControlBlocked)
        {
            ClearInput();
            return;
        }

        // horizontalu peles pasukima kaupiam, o vertikalu pritaikom ziurejimui
        pendingYaw += Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;
        verticalRotation -= mouseY;
        // neleidziam ziureti toliau nei tiesiai aukstyn arba zemyn
        verticalRotation = Mathf.Clamp(verticalRotation, -90f, 90f);
        float moveX = Input.GetAxisRaw("Horizontal");
        float moveZ = Input.GetAxisRaw("Vertical");
        // normalizavus ivesti istrizai judam tokiu paciu greiciu kaip tiesiai
        moveInput = new Vector2(moveX, moveZ).normalized;
        sprintHeld = Input.GetKey(KeyCode.LeftShift);
        // suolio paspaudima isimenam iki fizikos zingsnio, kad jo neprarastumem tarp kadru
        if (Input.GetButtonDown("Jump"))
        {
            jumpRequested = true;
        }
    }

    void LateUpdate()
    {
        if (IsControlBlocked)
        {
            return;
        }

        // kameros atramos pasukima sudarom is zaidejo krypties ir ziurejimo aukscio
        if (cameraPivot != null)
        {
            cameraPivot.rotation = transform.rotation * Quaternion.Euler(verticalRotation, 0f, 0f);
        }

        if (playerCamera != null)
        {
            // matymo kampa prie sprinto ar iprastos reiksmes artinam tolygiai pagal kadro trukme
            playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView,
                IsSprinting ? SprintFOV : initialFOV,
                1f - Mathf.Exp(-FOVTransitionSpeed * Time.deltaTime));
        }

        UpdateCameraCollision();
    }

    private void InitializeBodyCollider()
    {
        // nepriskirtos kuno kapsules ieskom zaidejo objektuose
        if (bodyCollider == null)
        {
            bodyCollider = GetComponentInChildren<CapsuleCollider>();
        }

        // kapsule turi priklausyti zaidejo kunui, buti vertikali ir neveikti kaip trigger
        if (bodyCollider == null || bodyCollider.attachedRigidbody != playerRigidbody ||
            bodyCollider.isTrigger || bodyCollider.direction != 1 ||
            Vector3.Dot(bodyCollider.transform.up, transform.up) < 0.999f)
        {
            Debug.LogError("PlayerMovement: reikia vertikalaus žaidėjo CapsuleCollider.", this);
            bodyCollider = null;
        }
    }

    private void UpdateCameraCollision()
    {
        if (cameraPivot == null || playerCamera == null)
        {
            return;
        }

        Quaternion viewRotation = transform.rotation * Quaternion.Euler(verticalRotation, 0f, 0f);
        playerCamera.transform.rotation = viewRotation;
        Vector3 up = transform.up;
        // ziurint vertikaliai sonini kameros poslinki palaipsniui mazinam iki nulio
        float horizontalWeight = Mathf.Clamp01(Mathf.Cos(verticalRotation * Mathf.Deg2Rad));
        Vector3 pivotOffset = cameraPivot.position - transform.position;
        // atramos poslinki padalijam i aukscio ir sonine dalis, kad aukstis nesumazetu
        Vector3 origin = transform.position + Vector3.Project(pivotOffset, up) + Vector3.ProjectOnPlane(pivotOffset, up) * horizontalWeight;
        // pradini kameros poslinki pritaikom zaidejo pasukimui ir norimam atstumui
        Vector3 framingOffset = transform.TransformVector(new Vector3(initialCameraOffset.x * horizontalWeight, initialCameraOffset.y, 0f));
        Vector3 offset = framingOffset - viewRotation * Vector3.forward * Mathf.Max(0.1f, cameraDistance);
        float desiredDistance = offset.magnitude;
        // sutapus kameros vietai ir atramai nebandome dalyti is nulinio atstumo
        if (desiredDistance < 0.0001f)
        {
            playerCamera.transform.position = origin;
            currentCameraDistance = 0f;
            return;
        }

        Vector3 direction = offset / desiredDistance;
        float halfHeight;
        // artimosios kameros plokstumos dydi skaiciuojam pagal jos projekcijos tipa
        if (playerCamera.orthographic)
        {
            halfHeight = playerCamera.orthographicSize;
        }
        else
        {
            // is matymo kampo ir plokstumos atstumo randam puse jos aukscio
            halfHeight = playerCamera.nearClipPlane * Mathf.Tan(playerCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        }

        // tikrinimo sfera apima ir artimosios kameros plokstumos kampus
        float nearPlaneRadius = new Vector3(halfHeight * playerCamera.aspect, halfHeight, playerCamera.nearClipPlane).magnitude;
        float radius = Mathf.Max(CollisionRadius, nearPlaneRadius);
        RaycastHit[] hits = cameraHits;
        // iki norimos kameros vietos tikrinam kelia sfera, kad kamera nelistu i kliutis
        int hitCount = Physics.SphereCastNonAlloc(origin, radius, direction, hits,
            desiredDistance, cameraCollisionMask, QueryTriggerInteraction.Ignore);
        // uzsipildzius masyvui surenkam visus susidurimus, kad nepraleistumem artimiausios kliuties
        if (hitCount == hits.Length)
        {
            hits = Physics.SphereCastAll(origin, radius, direction, desiredDistance, cameraCollisionMask, QueryTriggerInteraction.Ignore);
            hitCount = hits.Length;
        }

        // ieskom trumpiausio saugaus atstumo, ignoruodami paties zaidejo koliderius
        float safeDistance = desiredDistance;
        for (int i = 0; i < hitCount; i++)
        {
            if (!IsPlayerCollider(hits[i].collider))
            {
                safeDistance = Mathf.Min(safeDistance, Mathf.Max(0f, hits[i].distance - 0.05f));
            }
        }

        // prie kliuties kamera pritraukiam iskart, o i laisva vieta ja grazinam palaipsniui
        if (currentCameraDistance < 0f || safeDistance <= currentCameraDistance)
        {
            currentCameraDistance = safeDistance;
        }
        else
        {
            currentCameraDistance = Mathf.Lerp(currentCameraDistance, safeDistance, 1f - Mathf.Exp(-CameraSmoothSpeed * Time.deltaTime));
        }

        playerCamera.transform.position = origin + direction * currentCameraDistance;
    }

    private bool IsPlayerCollider(Collider collider)
    {
        // atpazistam tam paciam kunui arba zaidejo objektams priklausancius koliderius
        return collider.attachedRigidbody == playerRigidbody || collider.transform.IsChildOf(transform);
    }

    // atsiradimo komanda vykdom tik zaidimo metu, sekmes atveju vel ijungiam judejima
    [ContextMenu("Respawn")]
    public void Respawn()
    {
        if (Application.isPlaying && playerRigidbody != null && TryRespawn())
        {
            enabled = true;
        }
    }

    private bool TryRespawn()
    {
        if (planet == null)
        {
            return false;
        }

        MeshCollider planetCollider = planet.GetComponent<MeshCollider>();
        if (planetCollider == null || !planetCollider.enabled || planetCollider.sharedMesh == null)
        {
            Debug.LogError("PlayerMovement: nėra planetos paviršiaus MeshCollider.", this);
            return false;
        }

        // pries fizikos uzklausa atnaujinam pakeistu objektu padetis
        Physics.SyncTransforms();
        // paieska pradedam virs visos planetos ribu, ties jos centro x ir z koordinatemis
        Bounds bounds = planetCollider.bounds;
        float padding = Mathf.Max(1f, bounds.extents.magnitude);
        Vector3 rayOrigin = new Vector3(planet.position.x, bounds.max.y + padding, planet.position.z);
        if (!planetCollider.Raycast(new Ray(rayOrigin, Vector3.down), out RaycastHit hit, bounds.size.y + padding * 2f))
        {
            Debug.LogError("PlayerMovement: nerastas planetos paviršius +Y kryptimi.", this);
            return false;
        }

        // zaidejo virsu nukreipiam nuo planetos centro i rasta pavirsiaus taska
        Vector3 up = (hit.point - planet.position).normalized;
        Quaternion spawnRotation = Quaternion.FromToRotation(playerRigidbody.rotation * Vector3.up, up) * playerRigidbody.rotation;
        float bottomOffset = GetSpawnBottomOffset(hit.normal, spawnRotation);
        // keliant nuo centro poslinki padidinam pagal slaita, kad liktu tarpas iki pavirsiaus
        Vector3 spawnPosition = hit.point + up * ((SpawnClearance - bottomOffset) / Mathf.Max(0.1f, Vector3.Dot(up, hit.normal)));
        // perkeliant zaideja trumpam isjungiam tarpiniu padeciu rodymo glodinima
        playerRigidbody.interpolation = RigidbodyInterpolation.None;
        transform.SetPositionAndRotation(spawnPosition, spawnRotation);
        playerRigidbody.position = spawnPosition;
        playerRigidbody.rotation = spawnRotation;
        // po perkelimo nepaliekam ankstesnio kritimo ar sukimosi greicio
        playerRigidbody.linearVelocity = Vector3.zero;
        playerRigidbody.angularVelocity = Vector3.zero;
        Physics.SyncTransforms();
        // papildomai isstumiam kuna, jei kuris nors kolideris vis dar kertasi su reljefu
        ResolveSpawnPenetration(planetCollider);
        playerRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
        // naujoje vietoje isvalom ivesti ir ankstesnes judejimo busenas
        moveInput = Vector2.zero;
        pendingYaw = 0f;
        jumpRequested = false;
        sprintHeld = false;
        IsSprinting = false;
        ResetGrounding();
        Vector3 spawnUp = (playerRigidbody.position - planet.position).normalized;
        IsInWater = false;
        UpdateWaterState(playerRigidbody.rotation);
        // patvirtinus netolima atrama leidziam sokti iskart po atsiradimo
        if (TryGetGround(spawnUp, playerRigidbody.rotation, out _, out float spawnGap) && spawnGap <= GroundSnapDistance)
        {
            groundedLastStep = true;
            timeSinceGrounded = 0f;
        }

        // kameros atstuma naujoje vietoje nustatom is naujo be seno glodinimo
        currentCameraDistance = -1f;
        UpdateCameraCollision();
        return true;
    }

    private float GetSpawnBottomOffset(Vector3 normal, Quaternion spawnRotation)
    {
        // apskaiciuojam, kaip kunas pasisuks, ir pavirsiaus krypti pritaikom ankstesnei padeciai
        Quaternion rotationDelta = spawnRotation * Quaternion.Inverse(transform.rotation);
        Vector3 previousNormal = Quaternion.Inverse(rotationDelta) * normal;
        Vector3 absoluteNormal = new Vector3(Mathf.Abs(previousNormal.x), Mathf.Abs(previousNormal.y), Mathf.Abs(previousNormal.z));
        float lowestPoint = float.PositiveInfinity;
        foreach (Collider collider in playerColliders)
        {
            // kuno apaciai vertinam tik aktyvius, ne trigger zaidejo fizinio kuno koliderius
            if (!collider.enabled || collider.isTrigger || collider.attachedRigidbody != playerRigidbody)
            {
                continue;
            }

            Bounds bounds = collider.bounds;
            Vector3 centre = bounds.center;
            // koliderio ribu dydi projektuojam i pavirsiaus krypti, kad rastumem jo krasta
            float extent = Vector3.Dot(bounds.extents, absoluteNormal);
            if (collider is CapsuleCollider capsule)
            {
                Vector3 scale = capsule.transform.lossyScale;
                scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                int axisIndex = capsule.direction;
                // spinduliui naudojam dvi kapsules asiai statmenas mastelio kryptis
                float radiusScale = Mathf.Max(scale[(axisIndex + 1) % 3], scale[(axisIndex + 2) % 3]);
                float radius = capsule.radius * radiusScale;
                // is puses kapsules aukscio atimam spinduli ir gaunam tiesiosios dalies puse
                float halfSegment = Mathf.Max(0f, capsule.height * scale[axisIndex] * 0.5f - radius);
                Vector3 localAxis;
                if (axisIndex == 0)
                {
                    localAxis = Vector3.right;
                }
                else if (axisIndex == 1)
                {
                    localAxis = Vector3.up;
                }
                else
                {
                    localAxis = Vector3.forward;
                }

                // pagal pasukta kapsules asi ivertinam, kiek jos ilgio tenka pavirsiaus krypciai
                Vector3 axis = rotationDelta * capsule.transform.TransformDirection(localAxis);
                extent = radius + halfSegment * Mathf.Abs(Vector3.Dot(axis, normal));
                centre = capsule.transform.TransformPoint(capsule.center);
            }

            // centro poslinki ir koliderio dydi sujungiam, kad rastumem zemiausia kuno vieta
            Vector3 centreOffset = rotationDelta * (centre - transform.position);
            lowestPoint = Mathf.Min(lowestPoint, Vector3.Dot(centreOffset, normal) - extent);
        }

        return float.IsPositiveInfinity(lowestPoint) ? 0f : lowestPoint;
    }

    private void ResolveSpawnPenetration(MeshCollider planetCollider)
    {
        // isstumima kartojam kelis kartus, nes viena pataisa gali palikti kita persidengima
        for (int pass = 0; pass < 4; pass++)
        {
            bool moved = false;
            foreach (Collider collider in playerColliders)
            {
                if (!collider.enabled || collider.isTrigger || collider.attachedRigidbody != playerRigidbody)
                {
                    continue;
                }

                // persidengima tikrinam tik su fizikos funkcijai tinkamais kolideriu tipais
                if (!(collider is CapsuleCollider || collider is SphereCollider ||
                    collider is BoxCollider || collider is MeshCollider mesh && mesh.convex))
                {
                    continue;
                }

                // randam krypti ir atstuma, kuriu reikia kunui atskirti nuo planetos
                if (Physics.ComputePenetration(collider, collider.transform.position, collider.transform.rotation,
                    planetCollider, planetCollider.transform.position, planetCollider.transform.rotation,
                    out Vector3 direction, out float distance))
                {
                    // kuna isstumiam is reljefo ir papildomai paliekam nedideli tarpa
                    Vector3 correctedPosition = playerRigidbody.position + direction * (distance + SpawnClearance);
                    transform.position = correctedPosition;
                    playerRigidbody.position = correctedPosition;
                    Physics.SyncTransforms();
                    moved = true;
                }
            }

            if (!moved)
            {
                break;
            }
        }
    }

    void FixedUpdate()
    {
        if (IsControlBlocked || planet == null)
        {
            return;
        }

        // nustatoma kryptis nuo planetos centro i zaideja
        Vector3 up = (playerRigidbody.position - planet.position).normalized;
        // planetos centre negaletumem nustatyti galiojancios krypties aukstyn
        if (up.sqrMagnitude < 0.5f)
        {
            return;
        }

        // kuno virsu pritaikom planetai ir pridedam sukaupta peles pasukima
        Quaternion surfaceRotation = Quaternion.FromToRotation(playerRigidbody.rotation * Vector3.up, up) * playerRigidbody.rotation;
        Quaternion targetRotation = Quaternion.AngleAxis(pendingYaw, up) * surfaceRotation;
        pendingYaw = 0f;
        // pasukima perduodam fizikos kunui, kad veiktu nustatytas glodinimas
        playerRigidbody.MoveRotation(targetRotation);
        UpdateWaterState(targetRotation);
        IsSprinting = sprintHeld && moveInput.sqrMagnitude > 0.001f;
        Vector3 desiredDirection = targetRotation * new Vector3(moveInput.x, 0f, moveInput.y);
        // judejima paliekam plokstumoje, statmenoje krypciai nuo planetos centro
        Vector3 tangentDirection = Vector3.ProjectOnPlane(desiredDirection, up).normalized;
        timeSinceGrounded += Time.fixedDeltaTime;
        timeSinceJump += Time.fixedDeltaTime;
        Vector3 velocity = playerRigidbody.linearVelocity;
        // pradejus suoli arba dar kylant neleidziam zemes patikrai jo nutraukti
        bool leavingJump = jumpConsumed && (timeSinceJump < JumpGroundIgnoreTime || Vector3.Dot(velocity, up) > 0.1f);
        bool hasGround = TryGetGround(up, targetRotation, out RaycastHit ground, out float gap);
        bool grounded = !leavingJump && hasGround && gap <= GroundContactDistance;
        // suolis po nulipimo nuo krasto turi pirmenybe pries pritraukima prie zemes
        bool coyoteJump = jumpRequested && !jumpConsumed && timeSinceGrounded <= CoyoteTime;
        // nesokanti zaideja pritraukiam prie netolimo pavirsiaus, jei ka tik ant jo stovejo
        if (!grounded && !leavingJump && !jumpConsumed && groundedLastStep && !coyoteJump && hasGround && gap <= GroundSnapDistance)
        {
            playerRigidbody.position -= up * Mathf.Max(0f, gap - 0.01f);
            grounded = true;
        }

        // atsiremus i zeme atnaujinam kontakto laika ir vel leidziam suoli
        if (grounded)
        {
            timeSinceGrounded = 0f;
            jumpConsumed = false;
        }

        // galutini greiti sudarom is ejimo, sprinto ir vandens koeficientu
        float walkingSpeed = BaseWalkSpeed * walkSpeed;
        float speed = IsSprinting ? walkingSpeed * sprintSpeed : walkingSpeed;
        if (IsInWater)
        {
            speed *= CubeSphereGenerator.WaterMoveSpeed;
        }

        // ant zemes judam pagal slaita, o ore issaugom kilimo arba kritimo greiti
        if (grounded)
        {
            playerRigidbody.linearVelocity = Vector3.ProjectOnPlane(tangentDirection, ground.normal).normalized * speed;
        }
        else
        {
            playerRigidbody.linearVelocity = tangentDirection * speed + Vector3.Project(velocity, up);
        }
        // taikom gravitacijos jega priesinga kryptimi (planetos centro link)
        playerRigidbody.AddForce(-up * GravityStrength, ForceMode.Acceleration);
        // suolio salyga tikrinam po kontakto atnaujinimo, kad butu galima sokti ir nusileidus
        if (jumpRequested && !jumpConsumed && timeSinceGrounded <= CoyoteTime)
        {
            // pries atsispirdami nuimam sena vertikalu greiti, vandenyje taikom mazesni impulsa
            playerRigidbody.linearVelocity = Vector3.ProjectOnPlane(playerRigidbody.linearVelocity, up);
            playerRigidbody.AddForce(up * jumpForce * (IsInWater ? CubeSphereGenerator.WaterJumpSpeed : 1f), ForceMode.Impulse);
            // isimenam panaudota suoli, kad ore nebutu galima sokti dar karta
            jumpConsumed = true;
            timeSinceJump = 0f;
            timeSinceGrounded = float.PositiveInfinity;
            grounded = false;
        }

        // kontakta issaugom kitam zingsniui, o vienkartine suolio uzklausa isvalom
        groundedLastStep = grounded;
        jumpRequested = false;
    }

    private bool TryGetGround(Vector3 up, Quaternion targetRotation, out RaycastHit ground, out float gap)
    {
        // be tinkamos kapsules zeme tikrintumem nuo zaidejo padeties pakeltu spinduliu
        Vector3 origin = playerRigidbody.position + up * GroundProbeLift;
        float radius = 0f;
        float inset = 0f;
        if (bodyCollider != null)
        {
            // kapsules spinduli ir auksti paverciam i pasaulio vienetus pagal masteli
            Vector3 scale = bodyCollider.transform.lossyScale;
            radius = bodyCollider.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float height = Mathf.Max(bodyCollider.height * Mathf.Abs(scale.y), radius * 2f);
            // kapsules centra skaiciuojam pagal numatyta fizikos pasukima, o ne rodoma tarpine padeti
            Quaternion rotationDelta = targetRotation * Quaternion.Inverse(transform.rotation);
            Vector3 center = playerRigidbody.position + rotationDelta * (bodyCollider.transform.TransformPoint(bodyCollider.center) - transform.position);
            // paieska pradedam ties apatines kapsules sferos centru, ji siek tiek pakeldami
            origin = center - up * (height * 0.5f - radius) + up * GroundProbeLift;
            // tikrinimo sfera truputi sumazinam, kad ji neprasidetu lieciant pavirsiu
            inset = Mathf.Min(0.02f, radius * 0.1f);
        }

        // paieskos atstume ivertinam pakelima, pritraukimo riba ir pataisa del nuolydzio
        float distance = GroundProbeLift + GroundSnapDistance + inset / MinimumGroundDot;
        RaycastHit[] hits = groundHits;
        int hitCount;
        if (radius > 0f)
        {
            hitCount = Physics.SphereCastNonAlloc(origin, radius - inset, -up, hits, distance,
                groundMask, QueryTriggerInteraction.Ignore);
        }
        else
        {
            hitCount = Physics.RaycastNonAlloc(origin, -up, hits, distance,
                groundMask, QueryTriggerInteraction.Ignore);
        }
        // uzsipildzius rezultatams kartojam uzklausa be masyvo dydzio apribojimo
        if (hitCount == hits.Length)
        {
            if (radius > 0f)
            {
                hits = Physics.SphereCastAll(origin, radius - inset, -up, distance,
                    groundMask, QueryTriggerInteraction.Ignore);
            }
            else
            {
                hits = Physics.RaycastAll(origin, -up, distance,
                    groundMask, QueryTriggerInteraction.Ignore);
            }
            hitCount = hits.Length;
        }

        ground = default;
        gap = float.PositiveInfinity;
        // pasirenkam artimiausia ne zaidejo kolideri, nes rezultatai gali buti nesurikiuoti
        float closestDistance = float.PositiveInfinity;
        for (int i = 0; i < hitCount; i++)
        {
            if (!IsPlayerCollider(hits[i].collider) && hits[i].distance < closestDistance)
            {
                ground = hits[i];
                closestDistance = hits[i].distance;
            }
        }

        if (ground.collider == null)
        {
            return false;
        }

        // pagal pavirsiaus krypti atmetam 60 laipsniu ir statesnius slaitus
        float groundDot = Vector3.Dot(ground.normal, up);
        if (groundDot <= MinimumGroundDot)
        {
            return false;
        }

        // is matuoto atstumo atimam pakelima ir mazesnio spindulio pataisa pagal slaita
        gap = ground.distance - GroundProbeLift - inset / groundDot;
        return true;
    }

    // isvalom kontakta ir suolio istorija, bet nesuteikiam naujo suolio ore
    private void ResetGrounding()
    {
        groundedLastStep = false;
        jumpConsumed = false;
        timeSinceGrounded = float.PositiveInfinity;
        timeSinceJump = float.PositiveInfinity;
    }

    private void UpdateWaterState(Quaternion targetRotation)
    {
        // generatoriaus nuoroda atnaujinam, jei pasikeite pasirinkta planeta
        if (planetGenerator == null || planetGenerator.transform != planet)
        {
            planetGenerator = planet != null ? planet.GetComponent<CubeSphereGenerator>() : null;
        }

        // isjungus vandeni arba generatoriu zaidejo nebelaikom esanciu vandenyje
        if (planetGenerator == null || !planetGenerator.isActiveAndEnabled || !planetGenerator.enableWater)
        {
            IsInWater = false;
            return;
        }

        Vector3 feet = playerRigidbody.position;
        if (bodyCollider != null)
        {
            // kapsules apacios taska perkeliam pagal numatyta zaidejo pasukima
            Quaternion rotationDelta = targetRotation * Quaternion.Inverse(transform.rotation);
            feet += rotationDelta * (bodyCollider.transform.TransformPoint(bodyCollider.center -
                Vector3.up * (bodyCollider.height * 0.5f)) - transform.position);
        }

        // pediu atstuma nuo centro skaiciuojam tais paciais planetos vienetais kaip vandens spinduli
        float distance = planet.InverseTransformPoint(feet).magnitude;
        // ieinant reikia buti siek tiek giliau, iseinant pakilti siek tiek auksciau
        float boundary = planetGenerator.WaterRadius + (IsInWater ? WaterBoundaryHysteresis : -WaterBoundaryHysteresis);
        IsInWater = distance < boundary;
    }

    private void ClearInput()
    {
        moveInput = Vector2.zero;
        pendingYaw = 0f;
        jumpRequested = false;
        sprintHeld = false;
    }

    void OnDisable()
    {
        // isjungus komponenta nepaliekam ankstesnes ivesties ar judejimo busenu
        ClearInput();
        IsSprinting = false;
        IsInWater = false;
        ResetGrounding();
        // pradini matymo kampa grazinam tik jei kamera jau buvo paruosta
        if (playerCamera != null && initialFOV > 0f)
        {
            playerCamera.fieldOfView = initialFOV;
        }
    }
}
