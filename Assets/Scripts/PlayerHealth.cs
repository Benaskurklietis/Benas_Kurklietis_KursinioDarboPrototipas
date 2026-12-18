using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    public float maxHealth = 100f;
    public bool invulnerable = false;
    private float currentHealth;
    public float CurrentHealth => currentHealth;
    public bool IsDead => currentHealth <= 0f;
    public event System.Action Died;
    // Gyvybes atsiradus(nemaziau nei 1)
    private void Awake()
    {
        currentHealth = Mathf.Max(1f, maxHealth);
    }
    // patikrinam, kad gyvybiu reiksme nebutu maziau nei 1
    private void OnValidate()
    {
        maxHealth = Mathf.Max(1f, maxHealth);
    }
    public void TakeDamage(float amount)
    {
        // jei zaidejas mires arba zala lygi 0 ar mazesne, nutraukiam metoda
        if (IsDead || amount <= 0f)
        {
            return;
        }
        // jei zaidejas nera nemirtingas, mazinam gyvybes
        if (!invulnerable)
        {
            currentHealth = Mathf.Max(0f, currentHealth - amount);
        }
        // jei zaidejas mire, pranesam skirptam per prenumerata
        if (IsDead)
        {
            Died?.Invoke();
        }
    }
}
