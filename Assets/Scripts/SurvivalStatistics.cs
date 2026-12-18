// Šis kodas buvo sugeneruotas naudojant Codex.
// Užklausos esmė: skaičiuoti žaidėjo išgyvenimo laiką ir nužudytų priešų skaičių.
// Rezultatas dalinai koreguotas.
using UnityEngine;
// Skripto vygdymo eiliskumas
[DefaultExecutionOrder(200)]
public class SurvivalStatistics : MonoBehaviour
{
    [SerializeField]
    //nutempiam Player objekta i SurvivalStatistics skripta, kad galetume pasiekti jo PlayerHealth skripta
    private PlayerHealth playerHealth;
    public double SurvivalTimeSeconds { get; private set; }
    public int KillCount { get; private set; }
    public bool IsFinished { get; private set; }
    // Pradines reiksmes
    private void Awake()
    {
        SurvivalTimeSeconds = 0;
        KillCount = 0;
        IsFinished = false;
    }
    private void OnEnable()
    {
        // Jeigu Enemyhealth skripte ivyko KilledByPlayer ivykis, tada sitam skripte kvieciam OnEnemyKilled metoda
        EnemyHealth.KilledByPlayer += OnEnemyKilled;
        // Jeigu PLayer objekto PlayerHealth skripte ivyko Died ivykis, tada sitam skripte kvieciam OnPlayerDied metoda
        playerHealth.Died += OnPlayerDied;
    }
    // Jeigu objektas su SurvivalStatistics skriptu isjungiamas arba sunaikinamas atsaukiame prenumeratas.
    private void OnDisable()
    {
        EnemyHealth.KilledByPlayer -= OnEnemyKilled;
        playerHealth.Died -= OnPlayerDied;
    }
    
    private void Update()
    {
        // Jeigu isFinished yra true(zaidejas mires) arba playerHealth yra null arba playerHealth.IsDead yra true, baigiam
        if (IsFinished || playerHealth == null || playerHealth.IsDead)
        {
            return;
        }
        //Jeigu zaidimas nesustabdytas skaiciuojam isgyvenimo laika
        if (Time.timeScale > 0f)
        {
            SurvivalTimeSeconds += Time.deltaTime;
        }
    }

    private void OnEnemyKilled()
    {
        // Jeigu isFinished yra false(zaidejas gyvas) ir playerHealth nera null ir playerHealth.IsDead yra false tada didinam KillCount
        if (!IsFinished && playerHealth != null && !playerHealth.IsDead)
        {
            KillCount++;
        }
    }

    // Jeigu zaidejas mire IsFinished nustatom true.
    private void OnPlayerDied()
    {
        IsFinished = true;
    }
}
