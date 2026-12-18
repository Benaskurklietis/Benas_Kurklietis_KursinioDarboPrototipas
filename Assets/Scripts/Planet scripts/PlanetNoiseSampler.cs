// Šis kodas buvo sugeneruotas naudojant Codex.
// Užklausos esmė: naudojant FastNoiseLite.cs apskaičiuoti triukšmo sluoksnių reikšmes
using System.Collections.Generic;
using UnityEngine;

public sealed class PlanetNoiseSampler
{
    private readonly FastNoiseLite[] noiseGenerators;
    private readonly PlanetNoiseLayer[] noiseLayers;
    public float Radius { get; }

    public const float MaximumHeightRatio = 0.35f;
    public PlanetNoiseSampler(int seed, float radius, IList<PlanetNoiseLayer> settings)
    {
        Radius = PlanetNoiseLayer.Safe(radius, 20f, 1f, 100000f);
        int layerCount = 0;
        if (settings != null)
        {
            layerCount = settings.Count;
        }

        noiseLayers = new PlanetNoiseLayer[layerCount];
        noiseGenerators = new FastNoiseLite[layerCount];
        for (int layerIndex = 0; layerIndex < layerCount; layerIndex++)
        {
            if (settings[layerIndex] == null)
            {
                continue;
            }

            PlanetNoiseLayer layer = settings[layerIndex].Copy();
            layer.Validate();
            noiseLayers[layerIndex] = layer;
            FastNoiseLite noise = new FastNoiseLite(seed);
            switch (layer.noiseType)
            {
                case PlanetNoiseType.OpenSimplex2:
                    noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
                    break;
                case PlanetNoiseType.OpenSimplex2S:
                    noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2S);
                    break;
                case PlanetNoiseType.Perlin:
                    noise.SetNoiseType(FastNoiseLite.NoiseType.Perlin);
                    break;
                default:
                    noise.SetNoiseType(FastNoiseLite.NoiseType.Cellular);
                    break;
            }

            switch (layer.fractalType)
            {
                case PlanetFractalType.FBm:
                    noise.SetFractalType(FastNoiseLite.FractalType.FBm);
                    break;
                case PlanetFractalType.Ridged:
                    noise.SetFractalType(FastNoiseLite.FractalType.Ridged);
                    break;
                default:
                    noise.SetFractalType(FastNoiseLite.FractalType.None);
                    break;
            }

            noise.SetFrequency(layer.frequency);
            noise.SetFractalOctaves(layer.octaves);
            noise.SetFractalLacunarity(layer.lacunarity);
            noise.SetFractalGain(layer.gain);
            noise.SetCellularDistanceFunction(layer.cellularDistance);
            noise.SetCellularReturnType(layer.cellularReturn);
            noise.SetCellularJitter(layer.cellularJitter);
            noiseGenerators[layerIndex] = noise;
        }
    }

    public float EvaluateLayer(int index, Vector3 direction)
    {
        // jei sluoksnis neegzistuoja, grazinam 0
        if (index < 0 || index >= noiseLayers.Length || noiseLayers[index] == null)
        {
            return 0f;
        }

        // pasiimam pasirinkto triuksmo sluoksnio nustatymus
        PlanetNoiseLayer layer = noiseLayers[index];
        // prie koordinates pridedam sluoksnio poslinki
        Vector3 samplePosition = direction + layer.offset;
        // naudojant FastNoiseLite biblioteka apskaiciuojam triuksmo reiksme pagal x, y ir z koordinates
        float value = noiseGenerators[index].GetNoise(samplePosition.x, samplePosition.y, samplePosition.z);
        // apribojam triuksmo reiksme nuo -1 iki 1 ir padauginam is sluoksnio stiprumo
        return PlanetNoiseLayer.Safe(value, 0f, -1f, 1f) * layer.strength;
    }

    public float EvaluateCombined(Vector3 direction)
    {
        // pradine reljefo aukscio pokycio reiksme
        double combinedHeight = 0;
        // pereinam per visus triuksmo sluoksnius
        for (int layerIndex = 0; layerIndex < noiseLayers.Length; layerIndex++)
        {
            // patikrinam ar sluoksnis egzistuoja ir yra ijungtas
            if (noiseLayers[layerIndex] != null && noiseLayers[layerIndex].enabled)
            {
                // apskaiciuojam sluoksnio reiksme ir pridedam prie bendro aukscio pokycio
                combinedHeight += EvaluateLayer(layerIndex, direction);
            }
        }
        // apskaiciuojam maksimalu leidziama reljefo aukscio pokyti
        float limit = Radius * MaximumHeightRatio;
        // grazinam bendra reljefo aukscio pokyti nevirsijant nustatytu ribu
        return (float)System.Math.Max(-limit, System.Math.Min(limit, combinedHeight));
    }
}
