// Šis kodas buvo sugeneruotas naudojant Codex.
// Užklausos esmė: sukurti procedūrinės planetos generavimo sistemą, kuri valdo planetos spindulį, rezoliuciją, seed ir triukšmo sluoksnių parametrus, inicijuoja geometrijos generavimą ir priskiria ją planetos objektui.
using UnityEngine;
using System.Collections.Generic;

[ExecuteAlways]
[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public class CubeSphereGenerator : MonoBehaviour
{
    public const float Radius = 50f;
    public const int Resolution = 200;
    public const float WaterMoveSpeed = 0.5f;
    public const float WaterJumpSpeed = 0.5f;
    [Header("Terrain")]
    public int seed = 1337;
    public List<PlanetNoiseLayer> noiseLayers = PlanetNoiseLayer.CreateDefaults();
    [Header("Water")]
    public bool enableWater = true;
    public float waterLevel;
    [Tooltip("Empty uses Resources/PlanetWater, the supplied transparent URP material.")]
    public Material waterMaterial;
    public float WaterRadius => Mathf.Max(0.01f, Radius + waterLevel);
    public PlanetWater WaterSurface => waterSurface;

    private PlanetWater waterSurface;
    public int GenerationCount { get; private set; }

    [Header("Surface Colors")]
    [ColorUsage(false)]
    public Color sandColor = new Color(0.76f, 0.65f, 0.43f);
    [ColorUsage(false)]
    public Color grassColor = new Color(0.18f, 0.42f, 0.16f);
    [ColorUsage(false)]
    public Color rockColor = new Color(0.46f, 0.47f, 0.48f);
    [ColorUsage(false)]
    public Color snowColor = new Color(0.92f, 0.96f, 1f);
    [Header("Topology Debug")]
    public bool debugColors;
    private static readonly Color[] FaceColors =
    {
        Color.red,
        Color.green,
        Color.blue,
        Color.yellow,
        Color.cyan,
        Color.magenta
    };
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int WaterRadiusId = Shader.PropertyToID("_PlanetWaterRadius");
    private static readonly int SandColorId = Shader.PropertyToID("_SandColor");
    private static readonly int GrassColorId = Shader.PropertyToID("_GrassColor");
    private static readonly int RockColorId = Shader.PropertyToID("_RockColor");
    private static readonly int SnowColorId = Shader.PropertyToID("_SnowColor");
    private static readonly int DebugColorsId = Shader.PropertyToID("_DebugColors");
    private MaterialPropertyBlock surfaceProperties;
    private Mesh generatedMesh;
    private void OnEnable()
    {
        EnsureGenerated();
    }

    private void Start()
    {
        if (Application.isPlaying)
        {
            EnsureGenerated();
        }
    }

    private void OnValidate()
    {
        ValidateSettings();
    }

    private void ValidateSettings()
    {
        waterLevel = PlanetNoiseLayer.Safe(waterLevel, 0f, -Radius * 0.95f, Radius * 4f);
        if (noiseLayers == null)
        {
            noiseLayers = new List<PlanetNoiseLayer>();
        }

        foreach (PlanetNoiseLayer layer in noiseLayers)
        {
            layer?.Validate();
        }
    }

    public PlanetNoiseSampler CreateNoiseSampler() => new PlanetNoiseSampler(seed, Radius, noiseLayers);
    public void EnsureGenerated()
    {
        if (generatedMesh == null)
        {
            Generate();
        }
    }

    public void RefreshAppearance()
    {
        ValidateSettings();
        SyncWater();
        ApplySurfaceColors();
    }

    private void OnDisable()
    {
        ClearSurfaceColors();
        ReleaseWater();
        ReleaseMesh();
    }

    [ContextMenu("Generate")]
    public void Generate()
    {
        ValidateSettings();
        if (!SystemInfo.supports32bitsIndexBuffer)
        {
            Debug.LogError("Nepalaikomi 32 bitų tinklo indeksai.", this);
            return;
        }

        MeshCollider collider = GetComponent<MeshCollider>();
        collider.sharedMesh = null;
        if (generatedMesh == null)
        {
            generatedMesh = new Mesh
            {
                name = "Cube Sphere Terrain",
                hideFlags = HideFlags.DontSave
            };
        }

        CubeSphereMeshBuilder.Fill(generatedMesh, Resolution, Radius, CreateNoiseSampler());
        GetComponent<MeshFilter>().sharedMesh = generatedMesh;
        collider.sharedMesh = generatedMesh;
        MeshRenderer renderer = GetComponent<MeshRenderer>();
        Material[] previousMaterials = renderer.sharedMaterials;
        Material[] materials = new Material[6];
        for (int face = 0; face < 6; face++)
        {
            if (previousMaterials.Length == 0)
            {
                materials[face] = null;
            }
            else if (face < previousMaterials.Length)
            {
                materials[face] = previousMaterials[face];
            }
            else
            {
                materials[face] = previousMaterials[0];
            }
        }

        renderer.sharedMaterials = materials;
        GenerationCount++;
        SyncWater();
        ApplySurfaceColors();
    }

    private void SyncWater()
    {
        if (!enableWater)
        {
            ReleaseWater();
            return;
        }

        if (waterSurface == null)
        {
            GameObject child = new GameObject("Planet Water")
            {
                hideFlags = HideFlags.DontSave
            };
            child.transform.SetParent(transform, false);
            waterSurface = child.AddComponent<PlanetWater>();
        }

        waterSurface.Configure(WaterRadius, waterMaterial);
    }

    private void ReleaseWater()
    {
        if (waterSurface == null)
        {
            return;
        }

        GameObject owned = waterSurface.gameObject;
        waterSurface.Release();
        owned.SetActive(false);
        waterSurface = null;
        if (Application.isPlaying)
        {
            Destroy(owned);
        }
        else
        {
            DestroyImmediate(owned);
        }
    }

    private void ReleaseMesh()
    {
        if (generatedMesh == null)
        {
            return;
        }

        if (GetComponent<MeshFilter>().sharedMesh == generatedMesh)
        {
            GetComponent<MeshFilter>().sharedMesh = null;
        }

        if (GetComponent<MeshCollider>().sharedMesh == generatedMesh)
        {
            GetComponent<MeshCollider>().sharedMesh = null;
        }

        if (Application.isPlaying)
        {
            Destroy(generatedMesh);
        }
        else
        {
            DestroyImmediate(generatedMesh);
        }

        generatedMesh = null;
    }

    private void ApplySurfaceColors()
    {
        MeshRenderer meshRenderer = GetComponent<MeshRenderer>();
        Material[] materials = meshRenderer.sharedMaterials;
        if (surfaceProperties == null)
        {
            surfaceProperties = new MaterialPropertyBlock();
        }

        for (int face = 0; face < materials.Length; face++)
        {
            bool heightColors = materials[face] != null && materials[face].HasProperty(WaterRadiusId);
            if (debugColors || heightColors)
            {
                surfaceProperties.Clear();
                if (heightColors)
                {
                    surfaceProperties.SetFloat(WaterRadiusId, WaterRadius);
                    surfaceProperties.SetColor(SandColorId, sandColor);
                    surfaceProperties.SetColor(GrassColorId, grassColor);
                    surfaceProperties.SetColor(RockColorId, rockColor);
                    surfaceProperties.SetColor(SnowColorId, snowColor);
                    surfaceProperties.SetFloat(DebugColorsId, debugColors ? 1f : 0f);
                }

                if (debugColors)
                {
                    surfaceProperties.SetColor(BaseColorId, FaceColors[face % FaceColors.Length]);
                    surfaceProperties.SetTexture(BaseMapId, Texture2D.whiteTexture);
                }

                meshRenderer.SetPropertyBlock(surfaceProperties, face);
            }
            else
            {
                meshRenderer.SetPropertyBlock(null, face);
            }
        }
    }

    private void ClearSurfaceColors()
    {
        MeshRenderer meshRenderer = GetComponent<MeshRenderer>();
        for (int face = 0; face < meshRenderer.sharedMaterials.Length; face++)
        {
            meshRenderer.SetPropertyBlock(null, face);
        }
    }
}
