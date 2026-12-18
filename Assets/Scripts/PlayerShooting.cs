// Šis kodas buvo sugeneruotas naudojant Codex.
// Užklausos esmė: realizuoti šaudymo mechaniką naudojant Raycast metodą.
// Rezultatas dalinai koreguotas.
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;

#endif
[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
public class PlayerShooting : MonoBehaviour
{
    [Header("Šaudymas")]
    [Min(0f)]
    public float damage = 25f;
    [Tooltip("Šūvių skaičius per sekundę.")]
    [Min(0.01f)]
    public float fireRate = 10f;
    [Min(0.1f)]
    public float range = 100f;
    [Tooltip("Turi apimti ir priešus, ir planetą bei kitas kliūtis.")]
    public LayerMask hitMask = ~0;
    [InspectorName("Camera")]
    public Camera shootingCamera;
    // susidurimu rezultatams pernaudojam ta pati masyva
    private readonly RaycastHit[] hitBuffer = new RaycastHit[32];
    private Rigidbody playerBody;
    private PlayerHealth playerHealth;
    private Transform playerRoot;
    private float nextFireTime;
    private void Awake()
    {
        playerBody = GetComponentInParent<Rigidbody>();
        playerHealth = GetComponentInParent<PlayerHealth>();
        // isimenam zaidejo sakni, kad suvis ignoruotu jo paties koliderius
        if (playerBody != null)
        {
            playerRoot = playerBody.transform;
        }
        else
        {
            playerRoot = transform;
        }
    }

    private void Start()
    {
        // kameros pirmiausia ieskom zaidejo objektuose, po to naudojam pagrindine
        if (shootingCamera == null)
        {
            shootingCamera = GetComponentInChildren<Camera>();
        }

        if (shootingCamera == null)
        {
            shootingCamera = Camera.main;
        }

        // be kameros negalim nustatyti suvio krypties
        if (shootingCamera == null)
        {
            Debug.LogError("PlayerShooting: nepriskirta kamera.", this);
            enabled = false;
        }
    }

    private void OnValidate()
    {
        // inspector reiksmes apribojam, kad suvio intervalas ir nuotolis liktu teigiami
        fireRate = Mathf.Max(0.01f, fireRate);
        damage = Mathf.Max(0f, damage);
        range = Mathf.Max(0.1f, range);
    }

    private void LateUpdate()
    {
        // saudom laikant mygtuka tik tada, kai aktyvus zaidimo langas
        if (Application.isFocused && IsFireHeld())
        {
            TryShoot();
        }
    }

    // saudymo mygtuka tikrinam pagal projekte ijungta ivesties sistema
    private static bool IsFireHeld()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButton(0);
#else
        return false;
#endif
    }

    public bool TryShoot()
    {
        // nesaudom per pauze, mirus arba dar nesulaukus kito suvio laiko
        if (!isActiveAndEnabled || shootingCamera == null || !shootingCamera.isActiveAndEnabled ||
            (playerHealth != null && playerHealth.IsDead) ||
            Time.timeScale <= 0f || Time.time < nextFireTime)
        {
            return false;
        }

        // suviu skaiciu per sekunde paverciam tarpu tarp dvieju suviu
        float interval = 1f / Mathf.Max(0.01f, fireRate);
        // trumpai veluojant islaikom suviu ritma, po ilgos pertraukos laika skaiciuojam is naujo
        if (Time.time - nextFireTime < interval)
        {
            nextFireTime += interval;
        }
        else
        {
            nextFireTime = Time.time + interval;
        }

        // suvi siunciam per ekrano centra, kuriame yra taikiklis
        Ray ray = shootingCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        RaycastHit[] hits = hitBuffer;
        int hitCount = Physics.RaycastNonAlloc(ray, hits, Mathf.Max(0.1f, range), hitMask, QueryTriggerInteraction.Ignore);
        // uzsipildzius masyvui surenkam visus susidurimus, kad nepraleistumem artimiausio
        if (hitCount == hits.Length)
        {
            hits = Physics.RaycastAll(ray, Mathf.Max(0.1f, range), hitMask, QueryTriggerInteraction.Ignore);
            hitCount = hits.Length;
        }

        // ieskom artimiausios kliuties, nes fizikos uzklausa rezultatu nesurikiuoja
        Collider closestCollider = null;
        float closestDistance = float.PositiveInfinity;
        for (int i = 0; i < hitCount; i++)
        {
            Collider candidate = hits[i].collider;
            // ignoruojam zaidejo objektus ir tam paciam fiziniam kunui priklausancius koliderius
            if (candidate.transform.IsChildOf(playerRoot) || (playerBody != null && candidate.attachedRigidbody == playerBody))
            {
                continue;
            }

            if (hits[i].distance < closestDistance)
            {
                closestDistance = hits[i].distance;
                closestCollider = candidate;
            }
        }

        // patikrinam ar suvis pataike i objekta
        if (closestCollider != null)
        {
            // ieskom EnemyHealth skripto pataikytame objekte
            EnemyHealth enemy = closestCollider.GetComponentInParent<EnemyHealth>();
            // jei pataikem i priesa, perduodam zalos kieki
            if (enemy != null)
            {
                enemy.TakeDamage(damage);
            }
        }
        // grazinam true, nes suvis buvo atliktas
        return true;
    }
}
