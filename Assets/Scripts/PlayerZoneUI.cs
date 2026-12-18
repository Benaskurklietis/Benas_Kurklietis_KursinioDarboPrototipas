// Šis kodas buvo sugeneruotas naudojant Codex.
// Užklausos esmė: nustatytižaidėjo poziciją iratvaizduoti zonos numerį ekrane.
// Rezultatas dalinai koreguotas.
using TMPro;
using UnityEngine;

public class PlayerZoneUI : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private Transform planet;
    [SerializeField] private TMP_Text zoneText;

    private void Update()
    {
        // jei nepriskirtas zaidejas, planeta arba tekstas nutraukiam metoda
        if (player == null || planet == null || zoneText == null)
        {
            return;
        }

        // zaidejo vieta skaiciuojam planetos atzvilgiu
        Vector3 position = planet.InverseTransformPoint(player.position);

        // pasiimam x, y ir z koordinaciu reiksmes be minuso zenklo
        float x = Mathf.Abs(position.x);
        float y = Mathf.Abs(position.y);
        float z = Mathf.Abs(position.z);
        int zone;

        // vygdom if salyga kurioje lyginam y, x ar z yra didziausia reiksme

        // jei y koordinate didziausia, zaidejas yra 1 arba 2 zonoje, jeigu skaicius yra neigiamas
        if (y >= x && y >= z)
        {
            zone = position.y >= 0f ? 1 : 2;
        }
        // jei x koordinate didziausia, zaidejas yra 3 arba 4 zonoje, jeigu skaicius yra neigiamas
        else if (x >= z)
        {
            zone = position.x < 0f ? 3 : 4;
        }
         // jei z koordinate didziausia, zaidejas yra 5 arba 6 zonoje, jeigu skaicius yra neigiamas
        else
        {
            zone = position.z >= 0f ? 5 : 6;
        }

        // zonos numeri parodom ekrane
        zoneText.SetText("Zona: {0}", zone);
    }
}
