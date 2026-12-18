using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class PlanetUpgradeValidation
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static PlanetUpgradeValidation()
    {
        EditorApplication.update += Tick;
    }

    public static void RunBatch()
    {
        try
        {
            PlanetTerrainValidation.ValidateEditMode();
            RunFunctionalBatch();
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorApplication.Exit(1);
        }
    }

    public static void RunFunctionalBatch()
    {
        try
        {
            CheckWaterEditing();
            CheckSmallPlanetNormals();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool("PlanetUpgradeChecks", true);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorApplication.Exit(1);
        }
    }

    static void CheckSmallPlanetNormals()
    {
        Mesh mesh = new Mesh();
        try
        {
            CubeSphereMeshBuilder.Fill(mesh, 256, 1f, new PlanetNoiseSampler(1337, 1f, new List<PlanetNoiseLayer>()));
            foreach (Vector3 normal in mesh.normals)
            {
                Check(normal.sqrMagnitude > 0.99f && normal.sqrMagnitude < 1.01f, "unit normals on small dense sphere");
            }

        }
        finally
        {
            Object.DestroyImmediate(mesh);
        }
    }

    static void Tick()
    {
        if (!SessionState.GetBool("PlanetUpgradeChecks", false) || !EditorApplication.isPlaying || Time.deltaTime <= 0)
        {
            return;
        }

        SessionState.SetBool("PlanetUpgradeChecks", false);
        try
        {
            Physics.simulationMode = SimulationMode.Script;
            CheckWaterMovement();
            CheckSteepSlopes();
            typeof(PlanetTerrainValidation).GetMethod("ValidateGameplay", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { 20 });
            typeof(PlanetTerrainValidation).GetMethod("ValidateGameplay", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { 50 });
            typeof(PlanetTerrainValidation).GetMethod("ValidateGameplay", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { 100 });
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorApplication.Exit(1);
        }
    }

    static void CheckWaterEditing()
    {
        GameObject owner = new GameObject("Water edit checks");
        CubeSphereGenerator generator = owner.AddComponent<CubeSphereGenerator>();
        try
        {
            generator.Generate();
            Mesh terrain = owner.GetComponent<MeshFilter>().sharedMesh;
            MeshCollider collider = owner.GetComponent<MeshCollider>();
            int count = generator.GenerationCount;
            PlanetWater water = generator.WaterSurface;
            Mesh waterMesh = water.SurfaceMesh;
            Check(water.GetComponentsInChildren<Collider>().Length == 0, "no water colliders");
            Check(water.transform.localPosition == Vector3.zero && water.transform.localScale == Vector3.one * 50, "concentric water sphere");
            int[] indices = waterMesh.triangles;
            Vector3[] vertices = waterMesh.vertices;
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 a = vertices[indices[i]];
                Vector3 b = vertices[indices[i + 1]];
                Vector3 c = vertices[indices[i + 2]];
                Check(Vector3.Dot(Vector3.Cross(b - a, c - a), a) > 0, "water triangles finite/nondegenerate/outward");
            }

            generator.waterLevel = 2;
            generator.RefreshAppearance();
            Check(generator.GenerationCount == count && collider.sharedMesh == terrain, "water-only edit preserves terrain and collider");
            Check(generator.WaterSurface.SurfaceMesh == waterMesh && water.transform.localScale.x == 52, "water mesh reused for level change");
            generator.waterLevel = -1;
            generator.RefreshAppearance();
            Check(water.transform.localScale.x == 49 && generator.GenerationCount == count, "water level updates appearance without terrain generation");
            generator.enableWater = false;
            generator.RefreshAppearance();
            Check(generator.WaterSurface == null && waterMesh == null, "disable water disposes its mesh");
        }
        finally
        {
            Object.DestroyImmediate(owner);
        }
    }

    static void CheckWaterMovement()
    {
        GameObject world = new GameObject("Water movement world");
        CubeSphereGenerator generator = world.AddComponent<CubeSphereGenerator>();
        generator.noiseLayers.Clear();
        generator.waterLevel = 1;
        generator.Generate();
        GameObject player = new GameObject("Water player");
        player.SetActive(false);
        Rigidbody rb = player.AddComponent<Rigidbody>();
        Transform shape = new GameObject("Collider").transform;
        shape.SetParent(player.transform, false);
        shape.localPosition = Vector3.up;
        CapsuleCollider capsule = shape.gameObject.AddComponent<CapsuleCollider>();
        capsule.height = 2;
        capsule.radius = 0.5f;
        Transform pivot = new GameObject("Camera pivot").transform;
        pivot.SetParent(player.transform, false);
        pivot.localPosition = Vector3.up * 1.5f;
        Camera camera = new GameObject("Camera").AddComponent<Camera>();
        camera.transform.SetParent(pivot, false);
        camera.transform.localPosition = new Vector3(0, 1, -6);
        PlayerMovement move = player.AddComponent<PlayerMovement>();
        move.enabled = false;
        move.planet = world.transform;
        move.bodyCollider = capsule;
        move.jumpForce = 10;
        move.cameraPivot = pivot;
        move.playerCamera = camera;
        player.SetActive(true);
        Call(move, "Start");
        rb.interpolation = RigidbodyInterpolation.None;
        try
        {
            foreach (Vector3 up in new[]
            {
                Vector3.up,
                Vector3.down,
                Vector3.right,
                Vector3.forward
            }

            )
            {
                Pose(player.transform, rb, up * (CubeSphereGenerator.Radius + 0.04f), up);
                generator.waterLevel = 1;
                Set(move, "sprintHeld", false);
                Set(move, "moveInput", Vector2.zero);
                Call(move, "ResetGrounding");
                Step(move, rb, 10);
                Check(move.IsInWater, "feet below water enter state " + up);
                foreach (int stance in new[]
                {
                    0,
                    1
                }

                )
                {
                    Set(move, "sprintHeld", stance == 1);
                    Step(move, rb, 45);
                    Set(move, "moveInput", Vector2.up);
                    Call(move, "FixedUpdate");
                    Near(rb.linearVelocity.magnitude, stance == 1 ? 7.5f : 5f, 0.01f, "underwater movement coefficients");
                    Physics.Simulate(Time.fixedDeltaTime);
                    Set(move, "moveInput", Vector2.zero);
                }

                Set(move, "sprintHeld", false);
                Step(move, rb, 45);
                Set(move, "jumpRequested", true);
                Call(move, "FixedUpdate");
                Physics.Simulate(Time.fixedDeltaTime);
                Vector3 radialUp = rb.position.normalized;
                Check(Vector3.Dot(rb.linearVelocity, radialUp) > 4.5f && Vector3.Dot(rb.linearVelocity, radialUp) < 5.1f, "bottom jump uses fixed 0.5 initial speed");
                float before = Vector3.Dot(rb.linearVelocity, radialUp);
                Set(move, "jumpRequested", true);
                Step(move, rb, 1);
                Check(Vector3.Dot(rb.linearVelocity, rb.position.normalized) < before, "no underwater double jump");
                Step(move, rb, 80);
                Check((bool)Get(move, "groundedLastStep"), "underwater jump lands on bottom");
                Pose(player.transform, rb, up * (generator.WaterRadius + 0.06f), up);
                Call(move, "UpdateWaterState", rb.rotation);
                Check(!move.IsInWater, "exit restores dry state");
                for (int i = 0; i < 20; i++)
                {
                    Pose(player.transform, rb, up * (generator.WaterRadius + (i % 2 == 0 ? 0.01f : -0.01f)), up);
                    Call(move, "UpdateWaterState", rb.rotation);
                    Check(!move.IsInWater, "dry boundary hysteresis");
                }

                Pose(player.transform, rb, up * (generator.WaterRadius - 0.06f), up);
                Call(move, "UpdateWaterState", rb.rotation);
                Check(move.IsInWater, "enter below hysteresis");
                for (int i = 0; i < 20; i++)
                {
                    Pose(player.transform, rb, up * (generator.WaterRadius + (i % 2 == 0 ? 0.01f : -0.01f)), up);
                    Call(move, "UpdateWaterState", rb.rotation);
                    Check(move.IsInWater, "wet boundary hysteresis");
                }

                generator.enableWater = false;
                Pose(player.transform, rb, up * (CubeSphereGenerator.Radius + 0.04f), up);
                Call(move, "ResetGrounding");
                Step(move, rb, 10);
                Check(!move.IsInWater, "disabling water restores normal state");
                foreach (int stance in new[]
                {
                    0,
                    1
                }

                )
                {
                    Set(move, "sprintHeld", stance == 1);
                    Step(move, rb, 45);
                    Set(move, "moveInput", Vector2.up);
                    Call(move, "FixedUpdate");
                    Near(rb.linearVelocity.magnitude, stance == 1 ? 15f : 10f, 0.01f, "dry speed restored");
                    Physics.Simulate(Time.fixedDeltaTime);
                    Set(move, "moveInput", Vector2.zero);
                }

                Step(move, rb, 10);
                Set(move, "jumpRequested", true);
                Step(move, rb, 1);
                Check(Vector3.Dot(rb.linearVelocity, rb.position.normalized) > 9f, "dry jump restored");
                generator.enableWater = true;
            }

            generator.noiseLayers = PlanetNoiseLayer.CreateDefaults();
            generator.waterLevel = 0;
            generator.Generate();
            Check((bool)Call(move, "TryRespawn"), "shoreline spawn");
            Set(move, "moveInput", Vector2.up);
            Set(move, "sprintHeld", false);
            bool previous = move.IsInWater;
            int entered = 0;
            int exited = 0;
            for (int i = 0; i < 1200; i++)
            {
                Step(move, rb, 1);
                if (move.IsInWater && !previous)
                {
                    entered++;
                }

                if (!move.IsInWater && previous)
                {
                    exited++;
                }

                previous = move.IsInWater;
            }

            Check(entered > 0 && exited > 0, "physical shoreline entry/exit entered=" + entered + " exited=" + exited);
            PlayerShooting shooting = player.AddComponent<PlayerShooting>();
            shooting.shootingCamera = camera;
            foreach (float pitch in new[]
            {
                -90f,
                90f
            }

            )
            {
                Set(move, "verticalRotation", pitch);
                Call(move, "LateUpdate");
                Ray ray = camera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
                GameObject target = new GameObject("Water crosshair target");
                target.transform.position = ray.GetPoint(2);
                target.AddComponent<SphereCollider>().radius = 0.1f;
                EnemyHealth health = target.AddComponent<EnemyHealth>();
                Physics.SyncTransforms();
                Set(shooting, "nextFireTime", 0f);
                Check(shooting.TryShoot() && health.CurrentHealth == 75, "camera/crosshair shooting ignores water at pitch=" + pitch);
                Object.DestroyImmediate(target);
            }

        }
        finally
        {
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(world);
        }
    }

    static void CheckSteepSlopes()
    {
        foreach (float angle in new[]
        {
            30f,
            55f,
            75f,
            85f
        }

        )
        {
            foreach (Vector3 up in new[]
            {
                Vector3.up,
                Vector3.right,
                Vector3.down
            }

            )
            {
                GameObject planet = new GameObject("Steep test surface");
                GameObject player = new GameObject("Steep target");
                player.SetActive(false);
                PlayerHealth target = player.AddComponent<PlayerHealth>();
                target.maxHealth = 10000;
                CapsuleCollider targetCapsule = player.AddComponent<CapsuleCollider>();
                targetCapsule.height = 2f;
                targetCapsule.radius = 0.5f;
                GameObject enemy = new GameObject("Steep enemy");
                enemy.SetActive(false);
                EnemyMovement ai = enemy.AddComponent<EnemyMovement>();
                ai.enabled = false;
                ai.planet = planet.transform;
                ai.player = target;
                ai.attackDamage = 0;
                Quaternion orientation = Quaternion.FromToRotation(Vector3.up, up);
                Quaternion slopeRotation = orientation * Quaternion.Euler(0, 0, angle);
                Vector3 surface = up * 10000f;
                Mesh mesh = new Mesh();
                Vector3[] local =
                {
                    new Vector3(-20, 0, -20),
                    new Vector3(-20, 0, 20),
                    new Vector3(20, 0, 20),
                    new Vector3(20, 0, -20)
                };
                for (int i = 0; i < local.Length; i++)
                {
                    local[i] = surface + slopeRotation * local[i];
                }

                mesh.vertices = local;
                mesh.triangles = new[]
                {
                    0,
                    1,
                    2,
                    0,
                    2,
                    3
                };
                mesh.RecalculateBounds();
                planet.AddComponent<MeshCollider>().sharedMesh = mesh;
                CapsuleCollider capsule = enemy.GetComponent<CapsuleCollider>();
                capsule.height = 2;
                capsule.radius = 0.5f;
                enemy.transform.SetPositionAndRotation(surface + up * 8f, orientation);
                Vector3 uphill = slopeRotation * Vector3.right;
                player.transform.position = surface + uphill * 12f + up * 1f;
                player.SetActive(true);
                enemy.SetActive(true);
                Physics.SyncTransforms();
                try
                {
                    Call(ai, "Start");
                    if (angle > 60f)
                    {
                        Vector3 blockedPosition = enemy.transform.position;
                        Call(ai, "TickMovement", 0.02f);
                        Check(Vector3.Distance(blockedPosition, enemy.transform.position) < 0.001f, "reject steep surface");
                        continue;
                    }

                    Check(Vector3.Distance(enemy.transform.position, surface) < 8f, "initial placement on supported slope " + angle);
                    Vector3 initial = enemy.transform.position;
                    float maxStep = 0f;
                    for (int i = 0; i < 150; i++)
                    {
                        Vector3 before = enemy.transform.position;
                        Call(ai, "TickMovement", 0.02f);
                        maxStep = Mathf.Max(maxStep, Vector3.Distance(before, enemy.transform.position));
                        Check(!Physics.ComputePenetration(capsule, enemy.transform.position, enemy.transform.rotation, planet.GetComponent<MeshCollider>(), Vector3.zero, Quaternion.identity, out _, out float depth) || depth < 0.002f, "no steep terrain penetration");
                    }

                    float moved = Vector3.Dot(enemy.transform.position - initial, uphill);
                    Check(moved > 0.5f, "climbs slope " + angle + " up=" + up + " moved=" + moved);
                    Check(maxStep <= 0.066f, "no steep teleport/hop " + angle + " max=" + maxStep);
                }
                finally
                {
                    Object.DestroyImmediate(enemy);
                    Object.DestroyImmediate(player);
                    Object.DestroyImmediate(planet);
                    Object.DestroyImmediate(mesh);
                }
            }
        }
    }

    public static void RunBenchmarks()
    {
        try
        {
            long previousAllocatedDelta = 0;
            foreach (int resolution in new[]
            {
                128,
                256,
                512,
                1024
            }

            )
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                EditorUtility.UnloadUnusedAssetsImmediate();
                ulong available = AvailableMemory();
                long estimate = CubeSphereMeshBuilder.EstimatedPeakBytes(resolution);
                if (resolution == 512 && previousAllocatedDelta > 0)
                {
                    estimate = Math.Min(estimate, previousAllocatedDelta * 6);
                }

                long safety = resolution >= 1024 ? 1024L * 1024 * 1024 : 128L * 1024 * 1024;
                if (resolution >= 512 && (available == 0 || available < (ulong)(estimate + safety)))
                {
                    continue;
                }

                GameObject owner = new GameObject("Resolution benchmark");
                Mesh mesh = new Mesh();
                MeshCollider collider = owner.AddComponent<MeshCollider>();
                PlanetNoiseSampler sampler = new PlanetNoiseSampler(1337, CubeSphereGenerator.Radius, PlanetNoiseLayer.CreateDefaults());
                long before = Profiler.GetTotalAllocatedMemoryLong();
                CubeSphereMeshBuilder.Fill(mesh, resolution, CubeSphereGenerator.Radius, sampler);
                collider.sharedMesh = mesh;
                Check(mesh.vertexCount == CubeSphereMeshBuilder.VertexCount(resolution), "high resolution vertex count");
                long triangles = 0;
                for (int face = 0; face < 6; face++)
                {
                    triangles += mesh.GetIndexCount(face) / 3;
                }

                Check(triangles == CubeSphereMeshBuilder.TriangleCount(resolution), "high resolution triangle count");
                Check(mesh.indexFormat == UnityEngine.Rendering.IndexFormat.UInt32, "32 bit high resolution indices");
                CheckHighResolutionSeams(mesh, resolution);
                foreach (Vector3 direction in new[]
                {
                    Vector3.up,
                    Vector3.down,
                    Vector3.left,
                    Vector3.right,
                    Vector3.forward,
                    Vector3.back,
                    new Vector3(1, 1, 0).normalized,
                    new Vector3(1, 0, 1).normalized,
                    new Vector3(0, 1, 1).normalized
                }

                )
                {
                    Check(owner.GetComponent<MeshCollider>().Raycast(new Ray(direction * 80, -direction), out _, 80), "high resolution collider surface");
                }

                for (int zeroAxis = 0; zeroAxis < 3; zeroAxis++)
                {
                    for (int a = -1; a <= 1; a += 2)
                    {
                        for (int b = -1; b <= 1; b += 2)
                        {
                            Vector3 edge = Vector3.zero;
                            edge[(zeroAxis + 1) % 3] = a;
                            edge[(zeroAxis + 2) % 3] = b;
                            edge.Normalize();
                            Check(owner.GetComponent<MeshCollider>().Raycast(new Ray(edge * 80, -edge), out _, 80), "all twelve collider seams");
                        }
                    }
                }

                long allocatedDelta = Profiler.GetTotalAllocatedMemoryLong() - before;
                previousAllocatedDelta = Math.Max(1, allocatedDelta);
                Object.DestroyImmediate(owner);
                Object.DestroyImmediate(mesh);
            }

            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorApplication.Exit(1);
        }
    }

    static void CheckHighResolutionSeams(Mesh mesh, int resolution)
    {
        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;
        var first = new Dictionary<Vector3Int, int>();
        Vector3[] faces =
        {
            Vector3.up,
            Vector3.down,
            Vector3.left,
            Vector3.right,
            Vector3.forward,
            Vector3.back
        };
        int stride = resolution + 1;
        for (int face = 0; face < 6; face++)
        {
            Vector3 n = faces[face];
            Vector3 a = new Vector3(n.y, n.z, n.x);
            Vector3 b = Vector3.Cross(n, a);
            for (int t = 0; t <= resolution; t++)
            {
                for (int side = 0; side < 4; side++)
                {
                    int x = t;
                    int y = t;
                    if (side == 0)
                    {
                        y = 0;
                    }
                    else if (side == 1)
                    {
                        y = resolution;
                    }
                    else if (side == 2)
                    {
                        x = 0;
                    }
                    else
                    {
                        x = resolution;
                    }

                    int index = face * stride * stride + y * stride + x;
                    Vector3Int key = Vector3Int.RoundToInt(n) * resolution + Vector3Int.RoundToInt(a) * (2 * x - resolution) + Vector3Int.RoundToInt(b) * (2 * y - resolution);
                    if (first.TryGetValue(key, out int previous))
                    {
                        Check(vertices[index].Equals(vertices[previous]), "high resolution exact seam position");
                        Check(normals[index].Equals(normals[previous]), "high resolution exact seam normal");
                    }
                    else
                    {
                        first.Add(key, index);
                    }
                }
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    sealed class MemoryStatus
    {
        public uint length = (uint)Marshal.SizeOf(typeof(MemoryStatus)), load;
        public ulong totalPhysical, availablePhysical, totalPage, availablePage, totalVirtual, availableVirtual, availableExtended;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatus memory);
    static ulong AvailableMemory()
    {
        try
        {
            var m = new MemoryStatus();
            return GlobalMemoryStatusEx(m) ? m.availablePhysical : 0;
        }
        catch
        {
            return 0;
        }
    }

    static void Pose(Transform t, Rigidbody body, Vector3 position, Vector3 up)
    {
        Quaternion r = Quaternion.FromToRotation(Vector3.up, up);
        t.SetPositionAndRotation(position, r);
        body.position = position;
        body.rotation = r;
        body.linearVelocity = Vector3.zero;
        Physics.SyncTransforms();
    }

    static void Step(PlayerMovement move, Rigidbody rb, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Call(move, "FixedUpdate");
            Physics.Simulate(Time.fixedDeltaTime);
        }
    }

    static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Private).Invoke(target, args);
    static object Get(object target, string name) => target.GetType().GetField(name, Private).GetValue(target);
    static void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
    static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    static void Near(float a, float b, float tolerance, string message) => Check(Mathf.Abs(a - b) <= tolerance, message + ": " + a + " vs " + b);
}
