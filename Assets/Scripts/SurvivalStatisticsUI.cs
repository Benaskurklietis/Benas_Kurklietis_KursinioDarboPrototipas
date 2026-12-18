// Šis kodas buvo sugeneruotas naudojant Codex.
// Užklausos esmė: atvaizduoti žaidėjo išgyvenimo laiką ir nužudytų priešų skaičių.
// Rezultatas dalinai koreguotas.
using TMPro;
using UnityEngine;

[DefaultExecutionOrder(300)]
[DisallowMultipleComponent]
public sealed class SurvivalStatisticsUI : MonoBehaviour
{
    [SerializeField]
    private SurvivalStatistics statistics;
    [SerializeField]
    private TextMeshProUGUI timeText;
    [SerializeField]
    private TextMeshProUGUI killsText;
    private const string TimerFormat = "<mspace=0.65em>{0:00}:{1:00}</mspace><size=70%><mspace=0.65em>.{2:00}</mspace></size>";
    private long displayedCentiseconds = -1;
    private int displayedKills = -1;
    private void Awake()
    {
        if (statistics == null || timeText == null || killsText == null)
        {
            Debug.LogError("SurvivalStatisticsUI: nepriskirta statistika arba UI tekstai.", this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        displayedCentiseconds = -1;
        displayedKills = -1;
        Refresh();
    }

    private void LateUpdate()
    {
        Refresh();
    }

    private void Refresh()
    {
        if (statistics == null || timeText == null || killsText == null)
        {
            return;
        }

        long centiseconds = (long)(statistics.SurvivalTimeSeconds * 100d);
        if (displayedCentiseconds != centiseconds)
        {
            displayedCentiseconds = centiseconds;

            timeText.SetText(TimerFormat, (float)(centiseconds / 6000), (float)(centiseconds / 100 % 60), (float)(centiseconds % 100));
        }

        if (displayedKills != statistics.KillCount)
        {
            displayedKills = statistics.KillCount;
            killsText.text = $"Nužudymai: {displayedKills}";
        }
    }
}
