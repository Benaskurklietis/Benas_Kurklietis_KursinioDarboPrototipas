using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    public float maxHealth = 100f;
    private float currentHealth;
    private bool isDead;
    public float CurrentHealth => currentHealth;
    public bool IsDead => isDead;
    // Šis kodas buvo sugeneruotas naudojant ChatGPT. 
    // Užklausa: "Koks geriausias budas sukurti prieso mirties eventa kai zaidime atsiras daug vis nauju priesu ir as noriu suskaiciuoti kiek priesu nuzudziau?"  
    // Rezultatas dalinai koreguotas. 
    // Static leidzia kitiem skriptam gauti si eventa nekuriantnaujo evento kiekvienam priesui(bendras eventas visiem priesam)
    public static event System.Action KilledByPlayer;
    // Išvalo ankstesnes evento prenumeratas tarp sesiju (apsauginis kodas)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEvents()
    {
        KilledByPlayer = null;
    }
    // Gyvybes atsiradus(nemaziau nei 1)
    private void Awake()
    {
        currentHealth = Mathf.Max(1f, maxHealth);
    }
    // Patikrinam, kad gyvybiu reiksme nebutu maziau nei 1
    private void OnValidate()
    {
        maxHealth = Mathf.Max(1f, maxHealth);
    }

    public void TakeDamage(float amount)
    {
        // jei priesas mires arba zala lygi 0 ar mazesne, nutraukiam metoda
        if (isDead || amount <= 0f)
        {
            return;
        }

        // mazinam prieso gyvybes, bet neleidziam joms nukristi zemiau 0
        currentHealth = Mathf.Max(0f, currentHealth - amount);
        // patikrinam ar priesas mire
        isDead = currentHealth <= 0f;
        if (isDead)
        {
            // jie priesas mire, pranešam kitiem skriptam per prenumerata
            KilledByPlayer?.Invoke();
            // sunaikinam prieso objekta
            Destroy(gameObject);
        }
    }
}
