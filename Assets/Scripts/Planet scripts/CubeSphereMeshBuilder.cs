// Šis kodas buvo sugeneruotas naudojant Codex.
// Užklausos esmė: sugeneruoti šešių kubo sienų geometriją, transformuoti kubo viršūnes į sferos formą ir keisti jų atstumą nuo planetos centro pagal apskaičiuotas triukšmo reikšmes.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class CubeSphereMeshBuilder
{
    public static long VertexCount(int resolution) => 6L * (resolution + 1) * (resolution + 1);
    public static long TriangleCount(int resolution) => 12L * resolution * resolution;
    public static long EstimatedPeakBytes(int resolution) => VertexCount(resolution) * 256L +
        TriangleCount(resolution) * 3L * 32L + 128L * 1024 * 1024;
    public static void Fill(Mesh mesh, int resolution, float radius, PlanetNoiseSampler sampler)
    {
        int rowLength = resolution + 1;
        int verticesPerFace = rowLength * rowLength;
        var vertices = new Vector3[verticesPerFace * 6];
        var normals = new Vector3[vertices.Length];
        var firstAtSeam = new Dictionary<Vector3Int, int>(12 * resolution + 8);
        var seamPairs = new List<KeyValuePair<int, int>>(12 * resolution + 8);
        Vector3[] faces =
        {
            Vector3.up,
            Vector3.down,
            Vector3.left,
            Vector3.right,
            Vector3.forward,
            Vector3.back
        };
        for (int face = 0; face < 6; face++)
        {
            Vector3 faceNormal = faces[face];
            Vector3 faceAxisA = new Vector3(faceNormal.y, faceNormal.z, faceNormal.x);
            Vector3 faceAxisB = Vector3.Cross(faceNormal, faceAxisA);
            int faceStartIndex = face * verticesPerFace;
            for (int y = 0; y <= resolution; y++)
            {
                for (int x = 0; x <= resolution; x++)
                {
                    int vertexIndex = faceStartIndex + y * rowLength + x;
                    Vector3 direction = (faceNormal + faceAxisA * ((2 * x - resolution) / (float)resolution) +
                        faceAxisB * ((2 * y - resolution) / (float)resolution)).normalized;
                    vertices[vertexIndex] = direction * (radius + sampler.EvaluateCombined(direction));
                    if (x != 0 && y != 0 && x != resolution && y != resolution)
                    {
                        continue;
                    }

                    Vector3Int key = Vector3Int.RoundToInt(faceNormal) * resolution +
                        Vector3Int.RoundToInt(faceAxisA) * (2 * x - resolution) +
                        Vector3Int.RoundToInt(faceAxisB) * (2 * y - resolution);
                    if (firstAtSeam.TryGetValue(key, out int first))
                    {
                        seamPairs.Add(new KeyValuePair<int, int>(first, vertexIndex));
                    }
                    else
                    {
                        firstAtSeam.Add(key, vertexIndex);
                    }
                }
            }

            for (int y = 0; y < resolution; y++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    int vertexIndex = faceStartIndex + y * rowLength + x;
                    Accumulate(vertices, normals, vertexIndex, vertexIndex + 1, vertexIndex + rowLength);
                    Accumulate(vertices, normals, vertexIndex + 1, vertexIndex + rowLength + 1, vertexIndex + rowLength);
                }
            }
        }

        foreach (var pair in seamPairs)
        {
            normals[pair.Key] += normals[pair.Value];
        }

        for (int vertexIndex = 0; vertexIndex < normals.Length; vertexIndex++)
        {
            float squaredLength = normals[vertexIndex].sqrMagnitude;
            normals[vertexIndex] = squaredLength > 0f ? normals[vertexIndex] / Mathf.Sqrt(squaredLength) : vertices[vertexIndex].normalized;
        }

        foreach (var pair in seamPairs)
        {
            normals[pair.Value] = normals[pair.Key];
        }

        mesh.Clear();
        mesh.indexFormat = vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.subMeshCount = 6;
        int[] indices = new int[resolution * resolution * 6];
        int indexOffset = 0;
        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                int vertexIndex = y * rowLength + x;
                indices[indexOffset++] = vertexIndex;
                indices[indexOffset++] = vertexIndex + 1;
                indices[indexOffset++] = vertexIndex + rowLength;
                indices[indexOffset++] = vertexIndex + 1;
                indices[indexOffset++] = vertexIndex + rowLength + 1;
                indices[indexOffset++] = vertexIndex + rowLength;
            }
        }

        for (int face = 0; face < 6; face++)
        {
            mesh.SetTriangles(indices, face, false, face * verticesPerFace);
        }

        mesh.RecalculateBounds();
    }

    private static void Accumulate(Vector3[] vertices, Vector3[] normals, int firstVertexIndex, int secondVertexIndex, int thirdVertexIndex)
    {
        Vector3 firstEdge = vertices[secondVertexIndex] - vertices[firstVertexIndex];
        Vector3 secondEdge = vertices[thirdVertexIndex] - vertices[firstVertexIndex];
        Vector3 areaWeightedNormal = Vector3.Cross(firstEdge, secondEdge);
        normals[firstVertexIndex] += areaWeightedNormal;
        normals[secondVertexIndex] += areaWeightedNormal;
        normals[thirdVertexIndex] += areaWeightedNormal;
    }
}
