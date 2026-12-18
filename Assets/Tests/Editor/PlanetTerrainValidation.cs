using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class PlanetTerrainValidation
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    static PlanetTerrainValidation()
    {
        EditorApplication.update += PlayTick;
    }

    public static void ValidateEditMode()
    {
        ValidateNoise();
        ValidateMeshes();
        ValidateEditor();
    }

    public static void RunBatch()
    {
        try
        {
            ValidateEditMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool("PlanetTerrainPlayChecks", true);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
            else
            {
                throw;
            }
        }
    }

    public static void RunGameplayBatch()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool("PlanetTerrainPlayChecks", true);
        EditorApplication.EnterPlaymode();
    }

    private static void PlayTick()
    {
        if (!SessionState.GetBool("PlanetTerrainPlayChecks", false) || !EditorApplication.isPlaying || EditorApplication.isCompiling || Time.deltaTime <= 0)
        {
            return;
        }

        SessionState.SetBool("PlanetTerrainPlayChecks", false);
        try
        {
            Physics.simulationMode = SimulationMode.Script;
            ValidateGameplay(20);
            ValidateGameplay(50);
            ValidateGameplay(100);
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(0);
            }
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
        }
    }

    private static void ValidateNoise()
    {
        foreach (PlanetNoiseType type in Enum.GetValues(typeof(PlanetNoiseType)))
        {
            foreach (PlanetFractalType fractal in Enum.GetValues(typeof(PlanetFractalType)))
            {
                var layer = new PlanetNoiseLayer
                {
                    noiseType = type,
                    fractalType = fractal,
                    frequency = 2.4f,
                    strength = 1f
                };
                var settings = new List<PlanetNoiseLayer>
                {
                    layer
                };
                var a = new PlanetNoiseSampler(1337, 50, settings);
                var b = new PlanetNoiseSampler(1337, 50, settings);
                var c = new PlanetNoiseSampler(7331, 50, settings);
                float min = 1;
                float max = -1;
                bool differentSeed = false;
                for (int i = 0; i < 64; i++)
                {
                    Vector3 direction = new Vector3(Mathf.Sin(i * 0.7f), Mathf.Cos(i * 1.3f), Mathf.Sin(i * 2.1f + 1)).normalized;
                    float value = a.EvaluateCombined(direction);
                    Check(value == b.EvaluateCombined(direction), "deterministic noise");
                    Check(Finite(value) && Mathf.Abs(value) <= 1.0001f, "bounded 3D noise");
                    differentSeed |= value != c.EvaluateCombined(direction);
                    min = Mathf.Min(min, value);
                    max = Mathf.Max(max, value);
                }

                Check(differentSeed && max - min > 0.01f, "seed/type/fractal changes output " + type + "/" + fractal);
            }
        }

        var layers = PlanetNoiseLayer.CreateDefaults();
        var sampler = new PlanetNoiseSampler(1337, 50, layers);
        Vector3 p = new Vector3(1, 2, 3).normalized;
        float sum = 0;
        for (int i = 0; i < layers.Count; i++)
        {
            sum += sampler.EvaluateLayer(i, p);
        }

        Near(sum, sampler.EvaluateCombined(p), 0.00001f, "combined is sum");
        float detail = sampler.EvaluateLayer(2, p);
        layers[2].enabled = false;
        var disabled = new PlanetNoiseSampler(1337, 50, layers);
        Near(disabled.EvaluateLayer(2, p), detail, 0f, "disabled individual still sampled");
        Near(disabled.EvaluateCombined(p), sum - detail, 0.00001f, "disabled omitted from combined");
        layers.Add(new PlanetNoiseLayer { strength = 0 });
        Near(new PlanetNoiseSampler(1337, 50, layers).EvaluateCombined(p), disabled.EvaluateCombined(p), 0f, "add zero layer");
        layers.RemoveAt(3);
        Near(new PlanetNoiseSampler(1337, 50, layers).EvaluateCombined(p), disabled.EvaluateCombined(p), 0f, "remove layer");
        foreach (PlanetNoiseLayer l in layers)
        {
            l.enabled = false;
        }

        Near(new PlanetNoiseSampler(1337, 50, layers).EvaluateCombined(p), 0f, 0f, "all layers disabled");
        var invalid = new PlanetNoiseLayer
        {
            frequency = float.PositiveInfinity,
            strength = float.MaxValue,
            offset = new Vector3(float.NaN, float.MaxValue, float.NegativeInfinity),
            octaves = int.MaxValue,
            lacunarity = float.MaxValue,
            gain = float.NaN
        };
        Check(Finite(new PlanetNoiseSampler(1, float.NaN, new[] { invalid }).EvaluateCombined(p)), "extreme parameters finite");
    }

    private static void ValidateMeshes()
    {
        var owner = new GameObject("Planet validation mesh");
        owner.SetActive(false);
        var planet = owner.AddComponent<CubeSphereGenerator>();
        var externalMesh = new Mesh
        {
            name = "External mesh ownership validation"
        };
        owner.GetComponent<MeshFilter>().sharedMesh = externalMesh;
        Material[] materials = new Material[6];
        try
        {
            Shader shader = Shader.Find("Hidden/InternalErrorShader");
            Check(shader != null, "test material shader available");
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = new Material(shader);
            }

            owner.GetComponent<MeshRenderer>().sharedMaterials = materials;
            planet.enableWater = false;
            owner.SetActive(true);
            Check(planet.GenerationCount == 1, "initial activation generates missing terrain");
            Check(owner.GetComponent<MeshFilter>().sharedMesh.vertexCount == 242406, "fixed 200 resolution vertex count");
            Check(owner.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3 == 480000, "fixed 200 resolution triangle count");
            Mesh reused = null;
            foreach (int testSeed in new[]
            {
                1337,
                7331
            }

            )
            {
                planet.seed = testSeed;
                planet.Generate();
                Mesh mesh = owner.GetComponent<MeshFilter>().sharedMesh;
                if (reused != null)
                {
                    Check(mesh == reused, "mesh object reused");
                }

                reused = mesh;
                Vector3[] vertices = mesh.vertices;
                Vector3[] normals = mesh.normals;
                int resolution = CubeSphereGenerator.Resolution;
                int index = 0;
                var common = new Dictionary<Vector3Int, int>();
                int[] ids = new int[vertices.Length];
                PlanetNoiseSampler sampler = planet.CreateNoiseSampler();
                Vector3[] faces =
                {
                    Vector3.up,
                    Vector3.down,
                    Vector3.left,
                    Vector3.right,
                    Vector3.forward,
                    Vector3.back
                };
                foreach (Vector3 n in faces)
                {
                    Vector3 a = new Vector3(n.y, n.z, n.x);
                    Vector3 b = Vector3.Cross(n, a);
                    for (int y = 0; y <= resolution; y++)
                    {
                        for (int x = 0; x <= resolution; x++, index++)
                        {
                            Vector3 direction = (n + a * ((2 * x - resolution) / (float)resolution) + b * ((2 * y - resolution) / (float)resolution)).normalized;
                            float terrainHeight = sampler.EvaluateCombined(direction);
                            Near(vertices[index].magnitude, CubeSphereGenerator.Radius + terrainHeight, CubeSphereGenerator.Radius * 0.000002f, "sampler/mesh same coordinates");
                            Check(Finite(vertices[index].x) && Vector3.Dot(normals[index], direction) > 0f, "finite outward normal");
                            Vector3Int key = Vector3Int.RoundToInt(n) * resolution + Vector3Int.RoundToInt(a) * (2 * x - resolution) + Vector3Int.RoundToInt(b) * (2 * y - resolution);
                            if (common.TryGetValue(key, out int previous))
                            {
                                Check(vertices[index].Equals(vertices[previous]), "bit-identical face seam positions");
                                Check(normals[index].Equals(normals[previous]), "bit-identical smooth seam normals");
                                ids[index] = ids[previous];
                            }
                            else
                            {
                                ids[index] = common.Count;
                                common.Add(key, index);
                            }
                        }
                    }
                }

                var edges = new Dictionary<(int, int), int>();
                int[] triangles = mesh.triangles;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 a = vertices[triangles[i]];
                    Vector3 b = vertices[triangles[i + 1]];
                    Vector3 c = vertices[triangles[i + 2]];
                    Check(Vector3.Dot(Vector3.Cross(b - a, c - a), a) > 0f, "triangle outward winding");
                    for (int j = 0; j < 3; j++)
                    {
                        int aId = ids[triangles[i + j]];
                        int bId = ids[triangles[i + (j + 1) % 3]];
                        var key = (Mathf.Min(aId, bId), Mathf.Max(aId, bId));
                        edges.TryGetValue(key, out int count);
                        edges[key] = count + 1;
                    }
                }

                foreach (int count in edges.Values)
                {
                    Check(count == 2, "closed manifold edges");
                }

                Check(owner.GetComponent<MeshCollider>().sharedMesh == mesh && mesh.subMeshCount == 6, "complete collider/material submeshes");
                Material[] retained = owner.GetComponent<MeshRenderer>().sharedMaterials;
                for (int i = 0; i < 6; i++)
                {
                    Check(retained[i] == materials[i], "individual face materials retained");
                }

                planet.Generate();
                Vector3[] repeated = mesh.vertices;
                for (int i = 0; i < repeated.Length; i++)
                {
                    Check(repeated[i].Equals(vertices[i]), "deterministic complete mesh");
                }

            }

            planet.noiseLayers = new List<PlanetNoiseLayer>
            {
                new PlanetNoiseLayer
                {
                    strength = float.MaxValue,
                    frequency = float.PositiveInfinity,
                    offset = new Vector3(float.NaN, float.MaxValue, float.NegativeInfinity),
                    octaves = 100,
                    lacunarity = 100
                }
            };
            planet.Generate();
            foreach (Vector3 v in reused.vertices)
            {
                Check(Finite(v.x) && v.magnitude >= CubeSphereGenerator.Radius * 0.649f && v.magnitude <= CubeSphereGenerator.Radius * 1.351f, "extreme geometry stays valid");
            }

            foreach (PlanetNoiseLayer layer in planet.noiseLayers)
            {
                layer.enabled = false;
            }

            planet.Generate();
            foreach (Vector3 v in reused.vertices)
            {
                Near(v.magnitude, CubeSphereGenerator.Radius, 0.0001f, "disabled returns original sphere");
            }

            for (int i = 0; i < 10; i++)
            {
                planet.seed++;
                planet.Generate();
                Check(owner.GetComponent<MeshFilter>().sharedMesh == reused, "repeat generation reuses mesh");
            }

            int before = planet.GenerationCount;
            planet.seed++;
            Call(planet, "OnValidate");
            planet.EnsureGenerated();
            Check(planet.GenerationCount == before, "settings edits and EnsureGenerated do not rebuild existing terrain");
            planet.Generate();
            Check(planet.GenerationCount == before + 1, "explicit Generate rebuilds once");
            owner.SetActive(false);
            Check(reused == null && owner.GetComponent<MeshCollider>().sharedMesh == null, "disable releases generated mesh and collider");
            owner.SetActive(true);
            Check(planet.GenerationCount == before + 2 && owner.GetComponent<MeshFilter>().sharedMesh != null, "reactivation restores nonserialized terrain");
            reused = owner.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(owner);
            Check(reused == null, "owned mesh released on disable/destroy");
            Check(externalMesh != null, "external mesh never destroyed by generator");
        }
        finally
        {
            if (owner != null)
            {
                Object.DestroyImmediate(owner);
            }

            Object.DestroyImmediate(externalMesh);
            foreach (Material material in materials)
            {
                if (material != null)
                {
                    Object.DestroyImmediate(material);
                }
            }
        }
    }

    private static void ValidateEditor()
    {
        var owner = new GameObject("Planet validation editor");
        var planet = owner.AddComponent<CubeSphereGenerator>();
        string prefabPath = "Assets/PlanetValidation_" + Guid.NewGuid().ToString("N") + ".prefab";
        try
        {
            Undo.IncrementCurrentGroup();
            Undo.RegisterCompleteObjectUndo(planet, "Validate planet seed");
            int seed = planet.seed;
            using (var serialized = new SerializedObject(planet))
            {
                serialized.FindProperty("seed").intValue = seed + 10;
                serialized.ApplyModifiedProperties();
            }

            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Check(planet.seed == seed, "Undo seed");
            Undo.PerformRedo();
            Check(planet.seed == seed + 10, "Redo seed");
            using (var serialized = new SerializedObject(planet))
            {
                SerializedProperty list = serialized.FindProperty("noiseLayers");
                list.InsertArrayElementAtIndex(1);
                serialized.ApplyModifiedProperties();
                Check(planet.noiseLayers.Count == 4 && planet.noiseLayers[1].frequency == planet.noiseLayers[2].frequency, "serialized duplicate");
                list.DeleteArrayElementAtIndex(1);
                serialized.ApplyModifiedProperties();
                Check(planet.noiseLayers.Count == 3, "serialized remove");
            }

            planet.noiseLayers[1].enabled = false;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(owner, prefabPath);
            CubeSphereGenerator saved = prefab.GetComponent<CubeSphereGenerator>();
            Check(saved.seed == planet.seed && saved.noiseLayers.Count == 3 && !saved.noiseLayers[1].enabled, "settings survive actual prefab serialization");
        }
        finally
        {
            Undo.ClearUndo(planet);
            Object.DestroyImmediate(owner);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null)
            {
                AssetDatabase.DeleteAsset(prefabPath);
            }
        }
    }

    private static void ValidateGameplay(int enemyCount)
    {
        GameObject world = new GameObject("Terrain gameplay validation");
        CubeSphereGenerator planet = world.AddComponent<CubeSphereGenerator>();
        planet.enableWater = false;
        const float radius = CubeSphereGenerator.Radius;
        const int resolution = CubeSphereGenerator.Resolution;
        planet.Generate();
        GameObject player = new GameObject("Validation player");
        player.SetActive(false);
        Rigidbody body = player.AddComponent<Rigidbody>();
        Transform shape = new GameObject("Physics").transform;
        shape.SetParent(player.transform, false);
        shape.localPosition = Vector3.up;
        CapsuleCollider capsule = shape.gameObject.AddComponent<CapsuleCollider>();
        capsule.height = 2;
        capsule.radius = 0.5f;
        PlayerHealth health = player.AddComponent<PlayerHealth>();
        health.maxHealth = 10000;
        PlayerMovement move = player.AddComponent<PlayerMovement>();
        move.enabled = false;
        move.planet = world.transform;
        move.bodyCollider = capsule;
        move.jumpForce = 10;
        player.SetActive(true);
        Call(move, "Start");
        body.interpolation = RigidbodyInterpolation.None;
        GameObject spawning = null;
        List<GameObject> enemies = null;
        try
        {
            Set(move, "jumpRequested", true);
            Call(move, "FixedUpdate");
            Physics.Simulate(Time.fixedDeltaTime);
            Check((bool)Get(move, "jumpConsumed"), "jump immediately after terrain spawn");
            foreach (Vector2 input in new[]
            {
                Vector2.up,
                Vector2.down,
                Vector2.left,
                Vector2.right
            }

            )
            {
                for (int stance = 0; stance < 2; stance++)
                {
                    Check((bool)Call(move, "TryRespawn"), "terrain respawn");
                    body.interpolation = RigidbodyInterpolation.None;
                    Set(move, "moveInput", Vector2.zero);
                    Set(move, "sprintHeld", stance == 1);
                    for (int settle = 0; settle < 45; settle++)
                    {
                        Call(move, "FixedUpdate");
                        Physics.Simulate(Time.fixedDeltaTime);
                    }

                    Check((bool)Get(move, "groundedLastStep"), "standing on terrain before movement");
                    Set(move, "moveInput", input);
                    int airborne = 0;
                    int longest = 0;
                    string groundDetails = "";
                    int steps = Mathf.CeilToInt(radius / ((stance == 1 ? 15 : 10) * Time.fixedDeltaTime));
                    for (int i = 0; i < steps; i++)
                    {
                        Call(move, "FixedUpdate");
                        Physics.Simulate(Time.fixedDeltaTime);
                        airborne = (bool)Get(move, "groundedLastStep") ? 0 : airborne + 1;
                        longest = Mathf.Max(longest, airborne);
                        if (airborne == 3)
                        {
                            Vector3 up = (body.position - world.transform.position).normalized;
                            object[] args =
                            {
                                up,
                                body.rotation,
                                default(RaycastHit),
                                0f
                            };
                            bool found = (bool)typeof(PlayerMovement).GetMethod("TryGetGround", Private).Invoke(move, args);
                            RaycastHit sample = (RaycastHit)args[2];
                            groundDetails = " step=" + i + " found=" + found + " gap=" + args[3] + " dot=" + Vector3.Dot(sample.normal, up) + " consumed=" + Get(move, "jumpConsumed") + " pos=" + body.position + " velocity=" + body.linearVelocity;
                        }
                    }

                    Check(longest <= 2, "terrain contact radius=" + radius + " stance=" + stance + " input=" + input + " air=" + longest + groundDetails);
                    Set(move, "jumpRequested", true);
                    Call(move, "FixedUpdate");
                    Physics.Simulate(Time.fixedDeltaTime);
                    Check((bool)Get(move, "jumpConsumed") && Vector3.Dot(body.linearVelocity, (body.position - world.transform.position).normalized) > 8, "terrain moving jump");
                    Set(move, "moveInput", Vector2.zero);
                    bool landed = false;
                    for (int i = 0; i < 180; i++)
                    {
                        Call(move, "FixedUpdate");
                        Physics.Simulate(Time.fixedDeltaTime);
                        if ((bool)Get(move, "groundedLastStep"))
                        {
                            landed = true;
                            break;
                        }
                    }

                    Check(landed, "terrain jump lands");
                }
            }

            Check((bool)Call(move, "TryRespawn"), "respawn before enemy tests");
            spawning = new GameObject("Validation enemy spawner");
            EnemySpawner spawner = spawning.AddComponent<EnemySpawner>();
            spawner.enabled = false;
            spawner.planet = world.transform;
            spawner.player = health;
            spawner.enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemy.prefab")?.GetComponent<EnemyMovement>();
            Check(spawner.enemyPrefab != null, "actual Enemy prefab available");
            spawner.maxEnemies = enemyCount;
            spawner.minSpawnDistance = 8;
            spawner.maxSpawnDistance = 25;
            Call(spawner, "Start");
            enemies = (List<GameObject>)Get(spawner, "spawnedEnemies");
            UnityEngine.Random.State randomState = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(4567);
                for (int i = 0; i < enemyCount * 4 && spawner.ActiveEnemyCount < enemyCount; i++)
                {
                    Call(spawner, "TrySpawnEnemy");
                }
            }
            finally
            {
                UnityEngine.Random.state = randomState;
            }

            Check(spawner.ActiveEnemyCount == enemyCount && !(bool)Call(spawner, "TrySpawnEnemy"), "spawn count/limit on terrain");
            var distances = new Dictionary<EnemyMovement, float>();
            foreach (GameObject enemy in enemies)
            {
                EnemyMovement ai = enemy.GetComponent<EnemyMovement>();
                ai.enabled = false;
                ai.detectionRange = 100;
                ai.attackDamage = 0;
                Call(ai, "Start");
                Check(Vector3.Dot(ai.transform.up, (ai.transform.position - world.transform.position).normalized) > 0.999f, "enemy starts radially aligned");
                Check(!Physics.ComputePenetration(enemy.GetComponent<CapsuleCollider>(), enemy.transform.position, enemy.transform.rotation, world.GetComponent<MeshCollider>(), world.transform.position, world.transform.rotation, out _, out float depth) || depth <= 0.001f, "enemy not inside terrain");
                distances.Add(ai, Vector3.Distance(enemy.transform.position, player.transform.position));
            }

            for (int i = 0; i < 180; i++)
            {
                foreach (EnemyMovement ai in distances.Keys)
                {
                    Call(ai, "TickMovement", 0.02f);
                }
            }

            int closer = 0;
            foreach (var entry in distances)
            {
                if (Vector3.Distance(entry.Key.transform.position, player.transform.position) < entry.Value - 1)
                {
                    closer++;
                }
            }

            Check(closer >= enemyCount * 0.5f, "majority of enemies approach despite allowed queues: " + closer + "/" + enemyCount);
        }
        finally
        {
            if (enemies != null)
            {
                foreach (GameObject enemy in enemies)
                {
                    if (enemy != null)
                    {
                        Object.DestroyImmediate(enemy);
                    }
                }
            }

            if (spawning != null)
            {
                Object.DestroyImmediate(spawning);
            }

            Object.DestroyImmediate(player);
            Object.DestroyImmediate(world);
        }
    }

    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    private static object Get(object target, string field) => target.GetType().GetField(field, Private).GetValue(target);
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, Private).SetValue(target, value);
    private static object Call(object target, string method, params object[] args) => target.GetType().GetMethod(method, Private).Invoke(target, args);
    private static void Near(float a, float b, float tolerance, string message)
    {
        Check(Mathf.Abs(a - b) <= tolerance, message + ": " + a + " vs " + b);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

}
