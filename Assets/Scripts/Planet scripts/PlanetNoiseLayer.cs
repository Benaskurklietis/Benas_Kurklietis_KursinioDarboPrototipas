// Šis kodas buvo sugeneruotas naudojant Codex.
// Užklausos esmė: sukurti triukšmo sluoksnių nustatymus, leidžiančius pasirinkti triukšmo algoritmą, dažnį, amplitudę ir kitus reljefo generavimo parametrus.
using System;
using System.Collections.Generic;
using UnityEngine;

public enum PlanetNoiseType
{
    OpenSimplex2,
    OpenSimplex2S,
    Perlin,
    Cellular
}

public enum PlanetFractalType
{
    None,
    [InspectorName("fBm")]
    FBm,
    Ridged
}

[Serializable]
public sealed class PlanetNoiseLayer
{
    public string name = "Noise Layer";
    public bool enabled = true;
    public PlanetNoiseType noiseType = PlanetNoiseType.OpenSimplex2;
    public PlanetFractalType fractalType = PlanetFractalType.FBm;
    [Tooltip("Frequency on the unit sphere, independent of planet Radius.")]
    public float frequency = 1.4f;
    [Tooltip("Maximum signed height contribution in planet local units.")]
    public float strength = 2f;
    public Vector3 offset;
    public int octaves = 4;
    public float lacunarity = 2f;
    public float gain = 0.4f;
    public FastNoiseLite.CellularDistanceFunction cellularDistance = FastNoiseLite.CellularDistanceFunction.Euclidean;
    public FastNoiseLite.CellularReturnType cellularReturn = FastNoiseLite.CellularReturnType.Distance;
    public float cellularJitter = 1f;
    public PlanetNoiseLayer Copy() => (PlanetNoiseLayer)MemberwiseClone();
    public void Validate()
    {
        if (!Enum.IsDefined(typeof(PlanetNoiseType), noiseType))
        {
            noiseType = PlanetNoiseType.OpenSimplex2;
        }

        if (!Enum.IsDefined(typeof(PlanetFractalType), fractalType))
        {
            fractalType = PlanetFractalType.None;
        }

        if (!Enum.IsDefined(typeof(FastNoiseLite.CellularDistanceFunction), cellularDistance))
        {
            cellularDistance = FastNoiseLite.CellularDistanceFunction.Euclidean;
        }

        if (!Enum.IsDefined(typeof(FastNoiseLite.CellularReturnType), cellularReturn))
        {
            cellularReturn = FastNoiseLite.CellularReturnType.Distance;
        }

        octaves = Mathf.Clamp(octaves, 1, 8);
        lacunarity = Safe(lacunarity, 2f, 1f, 4f);
        gain = Safe(gain, 0.4f, 0f, 1f);
        float maxFrequency = 128f;
        if (fractalType != PlanetFractalType.None)
        {
            maxFrequency = Mathf.Min(128f, 4096f / Mathf.Pow(lacunarity, octaves - 1));
        }

        frequency = Safe(frequency, 1.4f, 0.0001f, maxFrequency);
        strength = Safe(strength, 0f, 0f, 10000f);
        offset = new Vector3(Safe(offset.x, 0f, -10000f, 10000f), Safe(offset.y, 0f, -10000f, 10000f), Safe(offset.z, 0f, -10000f, 10000f));
        cellularJitter = Safe(cellularJitter, 1f, 0f, 1f);
    }

    public static float Safe(float value, float fallback, float min, float max)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            value = fallback;
        }

        return Mathf.Clamp(value, min, max);
    }

    public static List<PlanetNoiseLayer> CreateDefaults() => new List<PlanetNoiseLayer>
    {
        new PlanetNoiseLayer
        {
            name = "Base Terrain"
        },
        new PlanetNoiseLayer
        {
            name = "Mountains",
            fractalType = PlanetFractalType.Ridged,
            frequency = 2.8f,
            strength = 0.6f,
            octaves = 3,
            offset = new Vector3(11, -7, 3)
        },
        new PlanetNoiseLayer
        {
            name = "Surface Detail",
            noiseType = PlanetNoiseType.Perlin,
            frequency = 10f,
            strength = 0.05f,
            octaves = 2,
            gain = 0.35f,
            offset = new Vector3(-4, 13, 8)
        }
    };
}
