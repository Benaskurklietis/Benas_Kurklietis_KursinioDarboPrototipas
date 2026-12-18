// Šis kodas buvo sugeneruotas naudojant Codex.
// Užklausos esmė: atvaizduoti žaidėjo gyvybių kiekį ekrane ir keisti teksto spalvą pagal likusių gyvybių kiekį.
// Rezultatas dalinai koreguotas.
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class PlayerHealthUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField]
    private PlayerHealth playerHealth;
    [SerializeField]
    private Image healthFill;
    [SerializeField]
    private TextMeshProUGUI healthText;
    [Header("Health bar colors")]
    [SerializeField]
    private Color healthyColor = new Color(0.2f, 0.8f, 0.35f);
    [SerializeField]
    private Color warningColor = new Color(1f, 0.78f, 0.15f);
    [SerializeField]
    private Color criticalColor = new Color(0.9f, 0.2f, 0.2f);
    // pradine reiksme uztikrina, kad gyvybiu tekstas butu atnaujintas pirma karta
    private float displayedHealth = float.NaN;
    private float displayedMaxHealth = float.NaN;
    private void OnEnable()
    {
        // vel ijungus juosta priverstinai atnaujinam rodoma gyvybiu kieki
        displayedHealth = float.NaN;
        RefreshUI();
    }

    private void Start()
    {
        // be gyvybiu, juostos arba teksto negalim atnaujinti rodmenu
        if (playerHealth == null || healthFill == null || healthText == null)
        {
            Debug.LogError("PlayerHealthUI: nepriskirtos žaidėjo gyvybės, juosta arba tekstas.", this);
            enabled = false;
            return;
        }

        RefreshUI();
    }

    private void LateUpdate()
    {
        RefreshUI();
    }

    // atnaujinam gyvybiu juostos ilgi, spalva ir teksta
    private void RefreshUI()
    {
        if (playerHealth == null || healthFill == null || healthText == null)
        {
            return;
        }

        float current = playerHealth.CurrentHealth;
        // apsaugom dalyba nuo nulio ir gaunam gyvybiu dali nuo 0 iki 1
        float maximum = Mathf.Max(1f, playerHealth.maxHealth);
        float fraction = Mathf.Clamp01(current / maximum);
        // keiciam desini juostos krasta pagal likusiu gyvybiu dali
        RectTransform fillRect = healthFill.rectTransform;
        Vector2 anchorMax = fillRect.anchorMax;
        anchorMax.x = fraction;
        fillRect.anchorMax = anchorMax;
        // spalva parenkam pagal tai, ar liko daugiau nei puse, ketvirtis ar maziau gyvybiu
        if (fraction > 0.5f)
        {
            healthFill.color = healthyColor;
        }
        else if (fraction >= 0.25f)
        {
            healthFill.color = warningColor;
        }
        else
        {
            healthFill.color = criticalColor;
        }

        // teksta keiciam tik pasikeitus gyvybems arba ju didziausiam kiekiui
        if (current != displayedHealth || maximum != displayedMaxHealth)
        {
            healthText.text = $"{current:0.##} / {maximum:0.##}";
            displayedHealth = current;
            displayedMaxHealth = maximum;
        }
    }
}
