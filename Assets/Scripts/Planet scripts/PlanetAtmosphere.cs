// Šis kodas buvo sugeneruotas naudojant Codex.
// Užklausos esmė: sukurti atmosferos sluoksnį aplink planetą ir perduoti reikalingus duomenis atmosferos shaderiui.
// Skriptas skirtas planetos vizualinei išvaizdai pagerinti ir yra tik kosmetinis.
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class PlanetAtmosphere : MonoBehaviour
{
    private static readonly int ThicknessId = Shader.PropertyToID("_Thickness");
    private static readonly int RadiusId = Shader.PropertyToID("_PlanetRadius");
    private static readonly int WorldToLocalId = Shader.PropertyToID("_PlanetWorldToLocal");
    private CubeSphereGenerator planet;
    private MeshRenderer shellRenderer;
    private MaterialPropertyBlock properties;
    private Material appliedMaterial;
    private float appliedRadius = -1f;
    private float appliedThickness = -1f;
    private Matrix4x4 appliedMatrix;
    private bool ownsProperties;
    private void OnEnable()
    {
        Sync();
    }

    private void LateUpdate()
    {
        Sync();
    }

    private void OnTransformParentChanged()
    {
        planet = null;
        ClearProperties();
        Sync();
    }

    private void Sync()
    {
        if (planet == null && transform.parent != null)
        {
            planet = transform.parent.GetComponentInParent<CubeSphereGenerator>();
        }

        if (planet == null || !planet.isActiveAndEnabled)
        {
            ClearProperties();
            return;
        }

        if (shellRenderer == null)
        {
            shellRenderer = GetComponent<MeshRenderer>();
        }

        Material material = shellRenderer.sharedMaterial;
        if (material == null || !material.HasProperty(ThicknessId) || !material.HasProperty(RadiusId))
        {
            return;
        }

        if (!ownsProperties || appliedMaterial != material)
        {
            shellRenderer.shadowCastingMode = ShadowCastingMode.Off;
            shellRenderer.receiveShadows = false;
            shellRenderer.lightProbeUsage = LightProbeUsage.Off;
            shellRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            shellRenderer.allowOcclusionWhenDynamic = false;
        }

        float radius = CubeSphereGenerator.Radius;
        if (planet.enableWater)
        {
            radius = Mathf.Max(radius, planet.WaterRadius);
        }

        float thickness = Mathf.Clamp(material.GetFloat(ThicknessId), 0.001f, 0.25f);
        float diameter = radius * (1f + thickness) * 2f * 1.03f;
        Transform parent = transform.parent;
        Vector3 localCentre = parent.InverseTransformPoint(planet.transform.position);
        if (transform.localPosition != localCentre)
        {
            transform.localPosition = localCentre;
        }

        if (transform.localRotation != Quaternion.identity)
        {
            transform.localRotation = Quaternion.identity;
        }

        Vector3 scale = Vector3.one * diameter;
        if (transform.localScale != scale)
        {
            transform.localScale = scale;
        }

        Matrix4x4 worldToLocal = planet.transform.worldToLocalMatrix;
        if (ownsProperties && appliedMaterial == material && appliedRadius == radius && appliedThickness == thickness && appliedMatrix == worldToLocal)
        {
            return;
        }

        if (properties == null)
        {
            properties = new MaterialPropertyBlock();
        }

        properties.Clear();
        properties.SetFloat(RadiusId, radius);
        properties.SetMatrix(WorldToLocalId, worldToLocal);
        shellRenderer.SetPropertyBlock(properties);
        ownsProperties = true;
        appliedMaterial = material;
        appliedRadius = radius;
        appliedThickness = thickness;
        appliedMatrix = worldToLocal;
    }

    private void ClearProperties()
    {
        if (ownsProperties && shellRenderer != null)
        {
            shellRenderer.SetPropertyBlock(null);
        }

        ownsProperties = false;
        appliedMaterial = null;
    }

    private void OnDisable()
    {
        ClearProperties();
    }
}
