using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// Builds a 240m x 240m Four-Seasons Open World Terrain under a dark-fantasy moonlit sky:
    /// Spring (SW) | Summer (SE) | Autumn (NW) | Winter (NE)
    /// meeting at a central Bonfire shrine with seasonal forests.
    /// </summary>
    public static class SceneBuilder
    {
        private const string SceneDir = "Assets/_Game/Scenes";
        private const string EnvDir = "Assets/_Game/Environment";
        private const string TexDir = "Assets/_Game/Environment/Textures";
        private const string SwordFbx = "Assets/_Game/Weapons/Weapon_Longsword.fbx";
        private const string FallbackSwordFbx = "Assets/_Vendors/KayKit_DungeonPack/Models/sword_rare.fbx";
        private const string MatDir = "Assets/_Game/Materials";
        private const string PrefabDir = "Assets/_Game/Prefabs";

        private static Material _matBrick;
        private static Material _matSoftFlame;
        private static Material _matSoftEmber;
        private static Material _matSoftSmoke;

        private static Material _matBark;
        private static Material _matSpringLeaf;
        private static Material _matSummerLeaf;
        private static Material _matAutumnLeaf;
        private static Material _matWinterLeaf;

        [MenuItem("Game/M1/5. Build Scenes")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(SceneDir);
            Directory.CreateDirectory(EnvDir);
            Directory.CreateDirectory(TexDir);

            PrepareMaterials();
            BuildGameplayLab($"{SceneDir}/GameplayLab.unity");
            BuildArtLab($"{SceneDir}/ArtLab.unity");
            BuildGameplayLab($"{SceneDir}/VerticalSlice.unity");
            SetBuildScenes();

            AssetDatabase.SaveAssets();
        }

        private static void SetBuildScenes()
        {
            var list = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene($"{SceneDir}/GameplayLab.unity", true),
                new EditorBuildSettingsScene($"{SceneDir}/VerticalSlice.unity", true),
                new EditorBuildSettingsScene($"{SceneDir}/ArtLab.unity", false),
            };
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static void PrepareMaterials()
        {
            _matBrick = LoadMat("CastleBrickBroken");

            Directory.CreateDirectory($"{MatDir}/Generated");

            Texture2D softGlowTex = EnsureSoftRadialTexture($"{TexDir}/VFX_SoftGlow_128.png", 128, power: 2.2f);
            Texture2D softSmokeTex = EnsureSoftRadialTexture($"{TexDir}/VFX_SoftSmoke_128.png", 128, power: 1.5f);

            _matSoftFlame = CreateParticleMaterial("VFX_SoftFlame", softGlowTex, new Color(3.2f, 1.25f, 0.25f, 0.9f), additive: true);
            _matSoftEmber = CreateParticleMaterial("VFX_SoftEmber", softGlowTex, new Color(4.5f, 1.8f, 0.35f, 1.0f), additive: true);
            _matSoftSmoke = CreateParticleMaterial("VFX_SoftSmoke", softSmokeTex, new Color(0.14f, 0.13f, 0.15f, 0.30f), additive: false);

            _matBark = CreateLitMat("Tree_Bark", new Color(0.18f, 0.12f, 0.08f), 0.12f);
            _matSpringLeaf = CreateLitMat("Tree_Spring", new Color(0.24f, 0.50f, 0.18f), 0.22f);
            _matSummerLeaf = CreateLitMat("Tree_Summer", new Color(0.12f, 0.32f, 0.14f), 0.18f);
            _matAutumnLeaf = CreateLitMat("Tree_Autumn", new Color(0.68f, 0.28f, 0.07f), 0.20f);
            _matWinterLeaf = CreateLitMat("Tree_Winter", new Color(0.74f, 0.80f, 0.86f), 0.35f);
        }

        private static Material CreateLitMat(string name, Color col, float smoothness)
        {
            var m = new Material(Shader.Find("HDRP/Lit")) { name = name };
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            string p = $"{MatDir}/Generated/{name}.mat";
            AssetDatabase.DeleteAsset(p);
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        // ---------------------------------------------------------------- gameplay scene

        private static void BuildGameplayLab(string path)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var worldRoot = new GameObject("FourSeasonsRealm");

            // 1. Massive 240m x 240m Four-Seasons Terrain
            Terrain terrain = BuildFourSeasonsTerrain(worldRoot.transform);
            float GroundY(float x, float z) => terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;

            // 2. Central Bonfire Sanctuary + Seasonal Forests
            BuildBonfireShrine(worldRoot.transform, new Vector3(0f, GroundY(0f, 0f), 0f));
            BuildSeasonalForests(worldRoot.transform, GroundY);
            BuildAtmosphereParticles(worldRoot.transform);

            // 3. Dark-Fantasy Moonlit Night (no harsh sunlight, no blown-out whites)
            var moonLightGo = new GameObject("Moonlight");
            var moonLight = moonLightGo.AddComponent<Light>();
            moonLight.type = LightType.Directional;
            moonLight.color = new Color(0.55f, 0.70f, 0.98f);
            moonLight.intensity = 2200f;
            moonLight.shadows = LightShadows.Soft;
            moonLightGo.transform.rotation = Quaternion.Euler(32f, 205f, 0f);

            // Glowing Full Moon in the night sky
            var moonDisc = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            moonDisc.name = "FullMoon";
            moonDisc.transform.SetParent(worldRoot.transform, false);
            moonDisc.transform.position = new Vector3(-75f, 115f, -150f);
            moonDisc.transform.localScale = Vector3.one * 22f;
            Object.DestroyImmediate(moonDisc.GetComponent<Collider>());
            var moonMat = new Material(Shader.Find("HDRP/Unlit")) { name = "FullMoonMat" };
            moonMat.SetColor("_UnlitColor", new Color(2.2f, 2.5f, 3.2f, 1f));
            string moonMatPath = $"{MatDir}/Generated/FullMoonMat.mat";
            AssetDatabase.DeleteAsset(moonMatPath);
            AssetDatabase.CreateAsset(moonMat, moonMatPath);
            moonDisc.GetComponent<MeshRenderer>().sharedMaterial = moonMat;

            SetupGlobalVolumeAndSky();

            // 4. Game systems
            var systems = new GameObject("GameSystems");
            systems.AddComponent<Game.Player.GameInput>();
            var restart = systems.AddComponent<Game.World.RestartManager>();

            // 5. Player spawned south of the central Bonfire
            var playerPrefab = LoadPrefab($"{PrefabDir}/Player/PlayerKnight.prefab");
            if (playerPrefab != null)
            {
                float py = GroundY(0f, 16f);
                var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
                player.transform.position = new Vector3(0f, py + 0.08f, 16f);
                player.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                player.name = "Player";

                var spawn = new GameObject("PlayerSpawn");
                spawn.transform.position = player.transform.position;
                SetPrivateObj(restart, "player", player);
                SetPrivateObj(restart, "spawnPoint", spawn.transform);
            }

            // 6. Camera
            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 55f;
            cam.farClipPlane = 450f;
            camGo.AddComponent<AudioListener>();
            var orbit = camGo.AddComponent<Game.Player.ThirdPersonOrbitCamera>();
            var playerT = GameObject.Find("Player");
            if (playerT != null) orbit.SetFollowTarget(playerT.transform);
            SetPrivate(orbit, "collisionMask", LayerMask.GetMask("Default"));
            SetPrivate(orbit, "distance", 4.6f);
            camGo.transform.position = new Vector3(0f, GroundY(0f, 20f) + 2.4f, 20.5f);

            // 7. Enemies patrolling each of the 4 seasonal biomes
            var enemyPrefab = LoadPrefab($"{PrefabDir}/Enemies/EnemyGoblin.prefab");
            if (enemyPrefab != null)
            {
                var spawns = new[]
                {
                    ("SpringRaider", -18f, 18f, 45f),
                    ("SummerRaider",  18f, 18f, -45f),
                    ("AutumnWarden", -20f, -20f, 135f),
                    ("WinterWarden",  20f, -20f, -135f),
                    ("CrossroadsGuard", 0f, -14f, 0f),
                };

                foreach (var (enemyName, ex, ez, rotY) in spawns)
                {
                    var enemy = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab);
                    enemy.transform.position = new Vector3(ex, GroundY(ex, ez) + 0.05f, ez);
                    enemy.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
                    enemy.name = enemyName;
                }
            }

            BuildHUD();

            var ambGo = new GameObject("AmbienceAudio");
            var amb = ambGo.AddComponent<AudioSource>();
            amb.spatialBlend = 0f; amb.loop = true; amb.volume = 0.45f;
            var dungeonAmb = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Vendors/OGA_Sounds/ambience/dungeon_ambient.ogg");
            if (dungeonAmb != null) amb.clip = dungeonAmb;

            var windGo = new GameObject("WindAudio");
            var wind = windGo.AddComponent<AudioSource>();
            wind.spatialBlend = 0f; wind.loop = true; wind.volume = 0.4f;
            var windClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Vendors/OGA_Sounds/ambience/wind_0.ogg");
            if (windClip != null) wind.clip = windClip;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, path);

#pragma warning disable 618
            NavMeshBuilder.BuildNavMesh();
#pragma warning restore 618

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, path);

            Debug.Log($"[Scenes] Built Moonlit Four-Seasons Realm at {path}");
        }

        // ---------------------------------------------------------------- 4-seasons terrain generator

        private static Terrain BuildFourSeasonsTerrain(Transform parent)
        {
            const int heightRes = 257;
            const int alphaRes = 256;
            const float sizeXZ = 240f;
            const float maxHeight = 26f;

            string dataPath = $"{EnvDir}/FourSeasonsTerrainData.asset";
            AssetDatabase.DeleteAsset(dataPath);

            var data = new TerrainData
            {
                heightmapResolution = heightRes,
                alphamapResolution = alphaRes,
                size = new Vector3(sizeXZ, maxHeight, sizeXZ)
            };

            AssetDatabase.CreateAsset(data, dataPath);

            // Exactly 4 layers (single RGBA splatmap = 100% reliable in HDRP)
            var layerSpring = CreateProceduralTerrainLayer("Layer_SpringGrass", new Color(0.24f, 0.48f, 0.16f), new Color(0.36f, 0.62f, 0.22f), 11, 8f);
            var layerSummer = CreateProceduralTerrainLayer("Layer_SummerForest", new Color(0.12f, 0.32f, 0.11f), new Color(0.20f, 0.42f, 0.15f), 22, 8f);
            var layerAutumn = CreateProceduralTerrainLayer("Layer_AutumnFloor", new Color(0.54f, 0.26f, 0.07f), new Color(0.76f, 0.42f, 0.12f), 33, 8f);
            var layerWinter = CreateProceduralTerrainLayer("Layer_WinterSnow", new Color(0.78f, 0.84f, 0.90f), new Color(0.94f, 0.97f, 1.00f), 44, 10f);

            data.terrainLayers = new[] { layerSpring, layerSummer, layerAutumn, layerWinter };

            float[,] heights = new float[heightRes, heightRes];
            for (int z = 0; z < heightRes; z++)
            {
                for (int x = 0; x < heightRes; x++)
                {
                    float wx = ((float)x / (heightRes - 1) - 0.5f) * sizeXZ;
                    float wz = ((float)z / (heightRes - 1) - 0.5f) * sizeXZ;

                    float dist = Mathf.Sqrt(wx * wx + wz * wz);
                    float centerFlat = Mathf.SmoothStep(0f, 1f, (dist - 16f) / 36f);
                    float edgeRim = Mathf.SmoothStep(0f, 1f, (dist - 82f) / 34f);

                    float n1 = Mathf.PerlinNoise((wx + 200f) * 0.022f, (wz + 200f) * 0.022f);
                    float n2 = Mathf.PerlinNoise((wx + 500f) * 0.055f, (wz + 500f) * 0.055f);
                    float hills = (n1 * 0.72f + n2 * 0.28f) * (0.28f * centerFlat + 0.55f * edgeRim);
                    float winterPeak = (wx > 20f && wz < -20f) ? n1 * 0.22f * centerFlat : 0f;

                    heights[z, x] = Mathf.Clamp01(0.04f + hills + winterPeak);
                }
            }
            data.SetHeights(0, 0, heights);

            float[,,] alphas = new float[alphaRes, alphaRes, 4];
            for (int z = 0; z < alphaRes; z++)
            {
                for (int x = 0; x < alphaRes; x++)
                {
                    float wx = ((float)x / (alphaRes - 1) - 0.5f) * sizeXZ;
                    float wz = ((float)z / (alphaRes - 1) - 0.5f) * sizeXZ;

                    float blendNoise = (Mathf.PerlinNoise(wx * 0.05f + 77f, wz * 0.05f + 77f) - 0.5f) * 18f;
                    float east = Mathf.SmoothStep(-14f, 14f, wx + blendNoise);
                    float north = Mathf.SmoothStep(-14f, 14f, -wz + blendNoise);

                    alphas[z, x, 0] = (1f - east) * (1f - north); // Spring SW
                    alphas[z, x, 1] = east * (1f - north);        // Summer SE
                    alphas[z, x, 2] = (1f - east) * north;        // Autumn NW
                    alphas[z, x, 3] = east * north;               // Winter NE
                }
            }
            data.SetAlphamaps(0, 0, alphas);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();

            var terrainGo = Terrain.CreateTerrainGameObject(data);
            terrainGo.name = "FourSeasonsTerrain";
            terrainGo.transform.SetParent(parent, false);
            terrainGo.transform.position = new Vector3(-sizeXZ * 0.5f, 0f, -sizeXZ * 0.5f);
            terrainGo.isStatic = true;

            var terrain = terrainGo.GetComponent<Terrain>();
            var hdrpTerrainShader = Shader.Find("HDRP/TerrainLit");
            if (hdrpTerrainShader != null)
            {
                var tMat = new Material(hdrpTerrainShader) { name = "FourSeasonsTerrainMat" };
                string matPath = $"{MatDir}/Generated/FourSeasonsTerrainMat.mat";
                AssetDatabase.DeleteAsset(matPath);
                AssetDatabase.CreateAsset(tMat, matPath);
                terrain.materialTemplate = tMat;
            }

            return terrain;
        }

        private static TerrainLayer CreateProceduralTerrainLayer(string name, Color darkCol, Color lightCol, int seed, float tileSize)
        {
            string texPath = $"{TexDir}/{name}.png";
            const int res = 256;
            var tex = new Texture2D(res, res, TextureFormat.RGB24, true);
            Color[] pixels = new Color[res * res];
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float n1 = Mathf.PerlinNoise((x + seed * 37) * 0.08f, (y + seed * 53) * 0.08f);
                    float n2 = Mathf.PerlinNoise((x + seed * 91) * 0.25f, (y + seed * 19) * 0.25f);
                    float t = Mathf.Clamp01(n1 * 0.65f + n2 * 0.35f);
                    pixels[y * res + x] = Color.Lerp(darkCol, lightCol, t);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);

            string layerPath = $"{EnvDir}/{name}.terrainlayer";
            AssetDatabase.DeleteAsset(layerPath);
            var layer = new TerrainLayer
            {
                tileSize = new Vector2(tileSize, tileSize),
                diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath),
                smoothness = 0.15f,
                metallic = 0f
            };
            AssetDatabase.CreateAsset(layer, layerPath);
            return layer;
        }

        // ---------------------------------------------------------------- seasonal trees & forests

        private static void BuildSeasonalForests(Transform parent, System.Func<float, float, float> groundY)
        {
            var forestRoot = new GameObject("SeasonalForests");
            forestRoot.transform.SetParent(parent, false);

            var rng = new System.Random(2026);
            int placed = 0;

            for (int attempt = 0; attempt < 280 && placed < 120; attempt++)
            {
                float x = (float)(rng.NextDouble() * 190.0 - 95.0);
                float z = (float)(rng.NextDouble() * 190.0 - 95.0);

                if (Mathf.Sqrt(x * x + z * z) < 15f) continue;
                if (Mathf.Abs(x) < 7.5f && Mathf.Abs(z) < 70f) continue;
                if (Mathf.Abs(z) < 7.5f && Mathf.Abs(x) < 70f) continue;

                float y = groundY(x, z);
                float scale = (float)(0.85 + rng.NextDouble() * 0.65);

                bool isEast = x >= 0f;
                bool isNorth = z < 0f;
                Material leafMat;
                bool pine;

                if (!isEast && !isNorth) { leafMat = _matSpringLeaf; pine = false; }
                else if (isEast && !isNorth) { leafMat = _matSummerLeaf; pine = rng.NextDouble() > 0.5; }
                else if (!isEast && isNorth) { leafMat = _matAutumnLeaf; pine = false; }
                else { leafMat = _matWinterLeaf; pine = true; }

                BuildTree(forestRoot.transform, new Vector3(x, y, z), scale, leafMat, pine, (float)(rng.NextDouble() * 360.0));
                placed++;
            }
        }

        private static void BuildTree(Transform parent, Vector3 pos, float scale, Material foliageMat, bool pine, float rotY)
        {
            var tree = new GameObject(pine ? "PineTree" : "BroadleafTree");
            tree.transform.SetParent(parent, false);
            tree.transform.position = pos;
            tree.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            tree.transform.localScale = Vector3.one * scale;
            tree.isStatic = true;

            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(tree.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            trunk.transform.localScale = new Vector3(0.42f, 2.2f, 0.42f);
            trunk.isStatic = true;
            trunk.GetComponent<MeshRenderer>().sharedMaterial = _matBark;

            if (pine)
            {
                for (int t = 0; t < 3; t++)
                {
                    var tier = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    tier.name = $"PineTier_{t}";
                    tier.transform.SetParent(tree.transform, false);
                    tier.transform.localPosition = new Vector3(0f, 3.4f + t * 1.35f, 0f);
                    float r = 2.6f - t * 0.65f;
                    tier.transform.localScale = new Vector3(r, 1.55f, r);
                    Object.DestroyImmediate(tier.GetComponent<Collider>());
                    tier.isStatic = true;
                    tier.GetComponent<MeshRenderer>().sharedMaterial = foliageMat;
                }
            }
            else
            {
                Vector3[] offsets =
                {
                    new(0f, 4.8f, 0f), new(1.1f, 4.3f, 0.6f), new(-1.1f, 4.4f, -0.5f),
                    new(0.4f, 4.2f, -1.0f), new(-0.5f, 5.4f, 0.5f)
                };
                float[] sizes = { 2.8f, 2.1f, 2.2f, 2.0f, 1.9f };
                for (int i = 0; i < offsets.Length; i++)
                {
                    var leaf = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    leaf.name = $"Canopy_{i}";
                    leaf.transform.SetParent(tree.transform, false);
                    leaf.transform.localPosition = offsets[i];
                    leaf.transform.localScale = Vector3.one * sizes[i];
                    Object.DestroyImmediate(leaf.GetComponent<Collider>());
                    leaf.isStatic = true;
                    leaf.GetComponent<MeshRenderer>().sharedMaterial = foliageMat;
                }
            }
        }

        // ---------------------------------------------------------------- central bonfire shrine

        private static void BuildBonfireShrine(Transform parent, Vector3 pos)
        {
            var bonfire = new GameObject("AshenBonfire");
            bonfire.transform.SetParent(parent, false);
            bonfire.transform.position = pos;

            int ringCount = 8;
            for (int i = 0; i < ringCount; i++)
            {
                float angle = i * (360f / ringCount) * Mathf.Deg2Rad;
                var stone = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stone.name = $"FireStone_{i}";
                stone.transform.SetParent(bonfire.transform, false);
                stone.transform.position = pos + new Vector3(Mathf.Cos(angle) * 1.05f, 0.14f, Mathf.Sin(angle) * 1.05f);
                stone.transform.rotation = Quaternion.Euler(Random.Range(-10f, 10f), -angle * Mathf.Rad2Deg, Random.Range(-10f, 10f));
                stone.transform.localScale = new Vector3(0.55f, 0.32f, 0.42f);
                stone.isStatic = true;
                if (_matBrick != null) stone.GetComponent<MeshRenderer>().sharedMaterial = _matBrick;
            }

            string swordPath = File.Exists(SwordFbx) ? SwordFbx : FallbackSwordFbx;
            if (File.Exists(swordPath))
            {
                var swordModel = AssetDatabase.LoadAssetAtPath<GameObject>(swordPath);
                var sword = (GameObject)PrefabUtility.InstantiatePrefab(swordModel);
                PrefabBuilder.FixRenderersPublic(sword);
                sword.name = "BonfireSword";
                sword.transform.SetParent(bonfire.transform, false);
                sword.transform.position = pos + new Vector3(0f, 1.05f, 0f);
                sword.transform.rotation = Quaternion.Euler(168f, 35f, 8f);
                sword.transform.localScale = Vector3.one * 1.25f;
            }

            var lightGo = new GameObject("BonfireLight");
            lightGo.transform.SetParent(bonfire.transform, false);
            lightGo.transform.position = pos + new Vector3(0f, 1.45f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.54f, 0.16f);
            light.intensity = 1500f;
            light.range = 24f;
            light.shadows = LightShadows.Soft;

            var flicker = lightGo.AddComponent<Game.World.TorchFlicker>();
            SetPrivate(flicker, "torchLight", light);
            SetPrivate(flicker, "baseIntensity", 1500f);
            SetPrivate(flicker, "flickerAmplitude", 240f);
            SetPrivate(flicker, "flickerSpeed", 6.5f);

            AddNaturalFireVFX(bonfire.transform, pos + new Vector3(0f, 0.28f, 0f), scale: 1.45f);
        }

        // ---------------------------------------------------------------- VFX / Sky / HUD

        private static void AddNaturalFireVFX(Transform parent, Vector3 worldPos, float scale)
        {
            var flameGo = new GameObject("SoftFlame");
            flameGo.transform.SetParent(parent, false);
            flameGo.transform.position = worldPos;
            var psFlame = flameGo.AddComponent<ParticleSystem>();
            var mF = psFlame.main;
            mF.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            mF.startSpeed = new ParticleSystem.MinMaxCurve(0.55f * scale, 1.25f * scale);
            mF.startSize = new ParticleSystem.MinMaxCurve(0.45f * scale, 0.85f * scale);
            mF.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.82f, 0.35f, 0.85f), new Color(1f, 0.32f, 0.05f, 0.75f));
            mF.simulationSpace = ParticleSystemSimulationSpace.World;
            mF.maxParticles = 45;
            var eF = psFlame.emission; eF.rateOverTime = 24f;
            var sF = psFlame.shape; sF.shapeType = ParticleSystemShapeType.Cone; sF.angle = 12f; sF.radius = 0.20f * scale;
            flameGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = _matSoftFlame;

            var smokeGo = new GameObject("SoftSmoke");
            smokeGo.transform.SetParent(parent, false);
            smokeGo.transform.position = worldPos + Vector3.up * (0.35f * scale);
            var psSmoke = smokeGo.AddComponent<ParticleSystem>();
            var mS = psSmoke.main;
            mS.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.0f);
            mS.startSpeed = new ParticleSystem.MinMaxCurve(0.4f * scale, 0.8f * scale);
            mS.startSize = new ParticleSystem.MinMaxCurve(0.6f * scale, 1.3f * scale);
            mS.startColor = new Color(0.18f, 0.16f, 0.18f, 0.26f);
            mS.simulationSpace = ParticleSystemSimulationSpace.World;
            var eS = psSmoke.emission; eS.rateOverTime = 7f;
            smokeGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = _matSoftSmoke;
        }

        private static void BuildAtmosphereParticles(Transform parent)
        {
            var ashGo = new GameObject("FloatingEmbers");
            ashGo.transform.SetParent(parent, false);
            ashGo.transform.position = new Vector3(0f, 5f, 0f);
            var ps = ashGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.65f, 0.25f, 0.55f), new Color(0.95f, 0.92f, 0.88f, 0.35f));
            main.gravityModifier = -0.01f;
            main.maxParticles = 160;
            main.prewarm = true;
            var em = ps.emission; em.rateOverTime = 18f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(110f, 10f, 110f);
            ashGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = _matSoftEmber;
        }

        private static Texture2D EnsureSoftRadialTexture(string assetPath, int size, float power)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half, dy = (y - half) / half;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)), power);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(pixels); tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            if (importer != null) { importer.alphaIsTransparency = true; importer.wrapMode = TextureWrapMode.Clamp; importer.sRGBTexture = true; importer.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Material CreateParticleMaterial(string name, Texture2D tex, Color color, bool additive)
        {
            var mat = new Material(Shader.Find("HDRP/Unlit")) { name = name };
            mat.SetTexture("_UnlitColorMap", tex);
            mat.SetColor("_UnlitColor", color);
            mat.SetFloat("_SurfaceType", 1f);
            mat.SetFloat("_BlendMode", additive ? 1f : 0f);
            mat.SetFloat("_DstBlend", additive ? 1f : 10f);
            mat.SetFloat("_SrcBlend", 5f);
            mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = 3000;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) mat.EnableKeyword("_BLENDMODE_ADD"); else mat.EnableKeyword("_BLENDMODE_ALPHA");
            string path = $"{MatDir}/Generated/{name}.mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static void SetupGlobalVolumeAndSky()
        {
            var volumeGo = new GameObject("GlobalVolume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile = profile;

            // Pure Dark-Fantasy Midnight Gradient Sky (zero power lines / real-world clutter)
            var visual = profile.Add<VisualEnvironment>(false);
            visual.skyType.Override((int)SkyType.Gradient);

            var sky = profile.Add<GradientSky>(true);
            sky.top.Override(new Color(0.02f, 0.03f, 0.09f));
            sky.middle.Override(new Color(0.08f, 0.13f, 0.24f));
            sky.bottom.Override(new Color(0.02f, 0.03f, 0.06f));
            sky.gradientDiffusion.Override(1.2f);
            sky.skyIntensityMode.Override(SkyIntensityMode.Multiplier);
            sky.multiplier.Override(1.8f);

            var fog = profile.Add<Fog>(true);
            fog.enabled.Override(true);
            fog.enableVolumetricFog.Override(true);
            fog.maxFogDistance.Override(180f);
            fog.baseHeight.Override(-4f);
            fog.maximumHeight.Override(35f);
            fog.meanFreePath.Override(85f);
            fog.color.Override(new Color(0.07f, 0.10f, 0.18f));
            fog.albedo.Override(new Color(0.18f, 0.24f, 0.36f));

            // Balanced night exposure (fixes white blowout on ground & armor)
            var exposure = profile.Add<Exposure>(true);
            exposure.mode.Override(ExposureMode.Fixed);
            exposure.fixedExposure.Override(11.2f);

            var tonemap = profile.Add<Tonemapping>(true);
            tonemap.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.28f);
            bloom.threshold.Override(1.0f);

            var ao = profile.Add<ScreenSpaceAmbientOcclusion>(true);
            ao.intensity.Override(1.0f);

            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(0.0f);
            colorAdj.contrast.Override(14f);
            colorAdj.saturation.Override(6f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.28f);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(new Color(0.01f, 0.02f, 0.05f));

            const string profilePath = "Assets/Settings/GameplayVolumeProfile.asset";
            var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (existing == null) AssetDatabase.CreateAsset(profile, profilePath);
            else
            {
                existing.components.Clear();
                existing.components.AddRange(profile.components);
                profile.components.Clear();
                Object.DestroyImmediate(profile);
                profile = existing;
            }
            foreach (var component in profile.components)
                if (component != null && !AssetDatabase.Contains(component))
                    AssetDatabase.AddObjectToAsset(component, profile);
            volume.sharedProfile = profile;
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        private static void BuildHUD()
        {
            var canvasGo = new GameObject("HUD");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasGo.AddComponent<GraphicRaycaster>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            Image MakeSoulsBar(string name, Vector2 posFromTopLeft, Vector2 size, Color fillColor)
            {
                var border = new GameObject(name + "Border", typeof(RectTransform), typeof(Image));
                border.transform.SetParent(canvasGo.transform, false);
                border.GetComponent<Image>().color = new Color(0.24f, 0.21f, 0.18f, 0.88f);
                var bRect = border.GetComponent<RectTransform>();
                bRect.anchorMin = new Vector2(0f, 1f); bRect.anchorMax = new Vector2(0f, 1f);
                bRect.pivot = new Vector2(0f, 1f); bRect.anchoredPosition = posFromTopLeft; bRect.sizeDelta = size + new Vector2(4f, 4f);

                var track = new GameObject(name + "Track", typeof(RectTransform), typeof(Image));
                track.transform.SetParent(border.transform, false);
                track.GetComponent<Image>().color = new Color(0.05f, 0.05f, 0.06f, 0.90f);
                var tRect = track.GetComponent<RectTransform>();
                tRect.anchorMin = Vector2.zero; tRect.anchorMax = Vector2.one;
                tRect.offsetMin = new Vector2(2f, 2f); tRect.offsetMax = new Vector2(-2f, -2f);

                var fill = new GameObject(name, typeof(RectTransform), typeof(Image));
                fill.transform.SetParent(track.transform, false);
                var img = fill.GetComponent<Image>();
                img.color = fillColor; img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Horizontal;
                var fRect = fill.GetComponent<RectTransform>();
                fRect.anchorMin = Vector2.zero; fRect.anchorMax = Vector2.one; fRect.offsetMin = Vector2.zero; fRect.offsetMax = Vector2.zero;
                return img;
            }

            var healthFill = MakeSoulsBar("HealthFill", new Vector2(28f, -26f), new Vector2(310f, 12f), new Color(0.72f, 0.12f, 0.11f, 0.96f));
            var staminaFill = MakeSoulsBar("StaminaFill", new Vector2(28f, -46f), new Vector2(240f, 8f), new Color(0.22f, 0.56f, 0.28f, 0.96f));

            var deathGo = new GameObject("DeathPanel", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            deathGo.transform.SetParent(canvasGo.transform, false);
            deathGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.65f);
            var group = deathGo.GetComponent<CanvasGroup>(); group.alpha = 0f;
            var deathRect = deathGo.GetComponent<RectTransform>();
            deathRect.anchorMin = new Vector2(0f, 0.38f); deathRect.anchorMax = new Vector2(1f, 0.62f);
            deathRect.offsetMin = Vector2.zero; deathRect.offsetMax = Vector2.zero;

            var hintGo = new GameObject("HintText", typeof(RectTransform), typeof(Text));
            hintGo.transform.SetParent(deathGo.transform, false);
            var hint = hintGo.GetComponent<Text>();
            hint.font = font; hint.fontSize = 30; hint.alignment = TextAnchor.MiddleCenter;
            hint.color = new Color(0.84f, 0.18f, 0.14f); hint.text = "YOU HAVE FALLEN  ·  PRESS R TO RISE";
            var hintRect = hint.GetComponent<RectTransform>();
            hintRect.anchorMin = Vector2.zero; hintRect.anchorMax = Vector2.one; hintRect.offsetMin = Vector2.zero; hintRect.offsetMax = Vector2.zero;

            var controlsGo = new GameObject("ControlsText", typeof(RectTransform), typeof(Text));
            controlsGo.transform.SetParent(canvasGo.transform, false);
            var controls = controlsGo.GetComponent<Text>();
            controls.font = font; controls.fontSize = 12; controls.alignment = TextAnchor.LowerRight;
            controls.color = new Color(0.92f, 0.88f, 0.82f, 0.65f);
            controls.text = "WASD Move · Shift Sprint · Space Roll · E Firebolt · Tab Weapons";
            var ctrlRect = controls.GetComponent<RectTransform>();
            ctrlRect.anchorMin = new Vector2(1f, 0f); ctrlRect.anchorMax = new Vector2(1f, 0f);
            ctrlRect.pivot = new Vector2(1f, 0f); ctrlRect.anchoredPosition = new Vector2(-24f, 16f); ctrlRect.sizeDelta = new Vector2(520f, 24f);

            var hudGo = new GameObject("HUDComponent", typeof(Game.UI.HUD));
            var hud = hudGo.GetComponent<Game.UI.HUD>();
            SetPrivateObj(hud, "healthFill", healthFill);
            SetPrivateObj(hud, "staminaFill", staminaFill);
            SetPrivateObj(hud, "deathPanel", group);
            SetPrivateObj(hud, "infoText", hint);

            var player = GameObject.Find("Player");
            if (player != null) hud.BindPlayer(player);
        }

        private static void BuildArtLab(string path)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Ground"; floor.transform.localScale = new Vector3(4f, 1f, 4f);
            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 10000f;
            sunGo.transform.rotation = Quaternion.Euler(45f, 30f, 0f);
            SetupGlobalVolumeAndSky();
            EditorSceneManager.SaveScene(scene, path);
        }

        private static Material LoadMat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{name}.mat");
        private static GameObject LoadPrefab(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);

        private static void SetPrivate(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) return;
            if (value is float f && prop.propertyType == SerializedPropertyType.Float) prop.floatValue = f;
            else if (value is int i && prop.propertyType == SerializedPropertyType.Integer) prop.intValue = i;
            else if (value is Object o && prop.propertyType == SerializedPropertyType.ObjectReference) prop.objectReferenceValue = o;
            so.ApplyModifiedProperties();
        }

        private static void SetPrivateObj(Object target, string field, Object value) => SetPrivate(target, field, value);
    }
}