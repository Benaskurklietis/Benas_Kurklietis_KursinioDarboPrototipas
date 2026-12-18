using UnityEngine;

public class PlanetDemoCamera : MonoBehaviour
{
    public Transform[] planets;
    public float rotationSpeed = 12f;
    public float changeInterval = 4f;

    private int currentPlanet = 0;
    private float timer = 0f;

    private void Update()
    {
        // sukam kamera aplink dabartine planeta
        transform.RotateAround(planets[currentPlanet].position,
            Vector3.up, rotationSpeed * Time.deltaTime);

        transform.LookAt(planets[currentPlanet].position);

        timer += Time.deltaTime;

        // kas kelias sekundes pereinam prie kitos planetos
        if (timer >= changeInterval)
        {
            // issaugom kameros pozicija dabartines planetos atzvilgiu
            Vector3 offset = transform.position - planets[currentPlanet].position;

            currentPlanet++;

            // pasieke paskutine planeta griztam prie pirmos
            if (currentPlanet >= planets.Length)
            {
                currentPlanet = 0;
            }

            // perkeliam kamera prie kitos planetos islaikydami ta pacia pozicija jos atzvilgiu
            transform.position = planets[currentPlanet].position + offset;
            transform.LookAt(planets[currentPlanet].position);

            timer = 0f;
        }
    }
}