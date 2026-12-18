// Šis kodas buvo sugeneruotas naudojant Codex.
// Užklausos esmė: atvaizduoti priešų gyvybes.
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(200)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Canvas))]
public class EnemyHealthUI : MonoBehaviour
{
    [Header("References")]
    [Tooltip("If empty, finds EnemyHealth on this enemy's parent objects.")]
    [SerializeField]
    private EnemyHealth enemyHealth;
    [SerializeField]
    private Image healthFill;
    [Tooltip("Optional override. Leave empty on the prefab to follow the active MainCamera.")]
    [SerializeField]
    private Camera playerCamera;
    private void Awake()
    {
        // nepriskirtu gyvybiu ieskom sio prieso tevu objektuose
        if (enemyHealth == null)
        {
            enemyHealth = GetComponentInParent<EnemyHealth>();
        }

        // nesant gyvybiu arba juostos isjungiam rodmenu atnaujinima
        if (enemyHealth == null || healthFill == null)
        {
            Debug.LogError("EnemyHealthUI: nepriskirtos priešo gyvybės arba juosta.", this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        // ijungus objekta iskart parodom dabartines gyvybes
        RefreshHealthBar();
    }

    private void LateUpdate()
    {
        RefreshHealthBar();
        // naudojam aktyvia priskirta kamera, o jos nesant ieskom pagrindines
        Camera viewCamera;
        if (playerCamera != null && playerCamera.isActiveAndEnabled)
        {
            viewCamera = playerCamera;
        }
        else
        {
            viewCamera = Camera.main;
        }

        if (viewCamera == null || !viewCamera.isActiveAndEnabled)
        {
            return;
        }

        // gyvybiu juosta pasukam kaip kamera, kad ji butu atsukta i ziurova
        transform.rotation = viewCamera.transform.rotation;
    }

    private void RefreshHealthBar()
    {
        if (enemyHealth == null || healthFill == null)
        {
            return;
        }

        // juostos uzpildymas rodo gyvybiu dali nuo 0 iki 1, dalyba apsaugom nuo nulio
        healthFill.fillAmount = Mathf.Clamp01(enemyHealth.CurrentHealth / Mathf.Max(1f, enemyHealth.maxHealth));
    }
}
