// Šis kodas buvo sugeneruotas naudojant Codex.
// Užklausos esmė: sukurti sferinį vandens sluoksnį.
using UnityEngine;
using UnityEngine.Rendering;

[AddComponentMenu("")]
[ExecuteAlways]
public sealed class PlanetWater : MonoBehaviour
{
    public const int LongitudeSegments = 128;
    public const int LatitudeSegments = 64;
    private Mesh ownedMesh;
    public Mesh SurfaceMesh => ownedMesh;

    public void Configure(float radius, Material material)
    {
        // tinkleli ir jo rodymo komponentus sukuriam tik pirma karta
        if (ownedMesh == null)
        {
            ownedMesh = BuildUnitSphere();
            gameObject.AddComponent<MeshFilter>().sharedMesh = ownedMesh;
            MeshRenderer renderer = gameObject.AddComponent<MeshRenderer>();
            // vandens sferai isjungiam seseliu metima ir priemima
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // sfera centruojam pagal tevo objekta, o jos spinduli nustatom masteliu
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one * radius;
        // nepriskyrus medziagos naudojam vandens medziaga is resources aplanko
        if (material == null)
        {
            material = Resources.Load<Material>("PlanetWater");
        }

        GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    // sukuriam vienetinio spindulio sfera, kuria veliau galima didinti masteliu
    private static Mesh BuildUnitSphere()
    {
        // kiekvienoje eiluteje paliekam papildoma taska sferos siulei sujungti
        int stride = LongitudeSegments + 1;
        Vector3[] vertices = new Vector3[stride * (LatitudeSegments + 1)];
        Vector3[] normals = new Vector3[vertices.Length];
        int[] indices = new int[LongitudeSegments * (LatitudeSegments - 1) * 6];
        int index = 0;
        for (int y = 0; y <= LatitudeSegments; y++)
        {
            for (int x = 0; x <= LongitudeSegments; x++)
            {
                // eilutes ir stulpelio numerius paverciam platumos ir ilgumos kampais
                float latitude = Mathf.PI * y / LatitudeSegments;
                // paskutine ilgumos virsune sutapatinam su pirma, kad siuleje nebutu tarpo
                float longitude = 2f * Mathf.PI * (x == LongitudeSegments ? 0 : x) / LongitudeSegments;
                Vector3 direction;
                // poliuose naudojam tikslias kryptis, kad visi tos eilutes taskai sutaptu
                if (y == 0)
                {
                    direction = Vector3.up;
                }
                else if (y == LatitudeSegments)
                {
                    direction = Vector3.down;
                }
                else
                {
                    // pagal kampus randam tasko koordinates ant vienetines sferos
                    direction = new Vector3(Mathf.Sin(latitude) * Mathf.Cos(longitude), Mathf.Cos(latitude), Mathf.Sin(latitude) * Mathf.Sin(longitude));
                }

                int vertexIndex = y * stride + x;
                // sferos pavirsiaus normale sutampa su kryptimi nuo jos centro
                vertices[vertexIndex] = normals[vertexIndex] = direction;
                // gretimus taskus jungiam trikampiais, poliuose paliekam tik po viena trikampi
                if (y < LatitudeSegments && x < LongitudeSegments)
                {
                    if (y > 0)
                    {
                        indices[index++] = vertexIndex;
                        indices[index++] = vertexIndex + 1;
                        indices[index++] = vertexIndex + stride;
                    }

                    if (y < LatitudeSegments - 1)
                    {
                        indices[index++] = vertexIndex + 1;
                        indices[index++] = vertexIndex + stride + 1;
                        indices[index++] = vertexIndex + stride;
                    }
                }
            }
        }

        // sukurtas tinklelis yra laikinas ir nesaugomas kartu su scena
        var mesh = new Mesh
        {
            name = "Planet Water Sphere",
            hideFlags = HideFlags.DontSave
        };
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.triangles = indices;
        // perskaiciuojam sferos ribas, pagal kurias nustatomas jos matomumas
        mesh.RecalculateBounds();
        return mesh;
    }

    public void Release()
    {
        if (ownedMesh == null)
        {
            return;
        }

        // nuimam nuorodas i tinkleli, kad jis nebutu naudojamas po sunaikinimo
        Mesh mesh = ownedMesh;
        ownedMesh = null;
        MeshFilter filter = GetComponent<MeshFilter>();
        if (filter != null && filter.sharedMesh == mesh)
        {
            filter.sharedMesh = null;
        }

        // zaidimo metu tinkleli sunaikinam kadro pabaigoje, redaktoriuje iskart
        if (Application.isPlaying)
        {
            Destroy(mesh);
        }
        else
        {
            DestroyImmediate(mesh);
        }
    }

    // sunaikinus vandens objekta atlaisvinam ir jo sukurta tinkleli
    private void OnDestroy()
    {
        Release();
    }
}
