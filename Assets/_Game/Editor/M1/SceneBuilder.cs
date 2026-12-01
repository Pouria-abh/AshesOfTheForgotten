using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// Builds the M1 scenes deterministically:
    ///  - GameplayLab: ruined chapel courtyard encounter (full M1 scene)
    ///  - ArtLab: asset audition line-up
    ///  - VerticalSlice: gameplay clone staged for the review gate
    /// Materials already exist from MaterialLibraryBuilder; prefabs from PrefabBuilder.
    /// </summary>
    public static class SceneBuilder
    {
        private const string SceneDir = "Assets/_Game/Scenes";
        private const string KayKitModels = "Assets/_Vendors/KayKit_DungeonPack/Models";
        private const string MatDir = "Assets/_Game/Materials";
        private const string PrefabDir = "Assets/_Game/Prefabs";

        [MenuItem("Game/M1/5. Build Scenes")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(SceneDir);
            BuildGameplayLab($"{SceneDir}/GameplayLab.unity");
            BuildArtLab($"{SceneDir}/ArtLab.unity");
            BuildGameplayLab($"{SceneDir}/VerticalSlice.unity");
            SetBuildScenes();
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

        // ---------------------------------------------------------------- gameplay scene

        private static void BuildGameplayLab(string path)
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
                UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
                UnityEditor.SceneManagement.NewSceneMode.Single);

            // --- Environment
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Ground";
            floor.transform.localScale = new Vector3(4f, 1f, 3.4f); // ~40m x 34m plane
            floor.isStatic = true;
            var floorMat = LoadMat("MossyCobblestone");
            if (floorMat != null) floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            var courtyard = new GameObject("RuinedCourtyard");
            BuildPerimeter(courtyard.transform);
            BuildProps(courtyard.transform);
            BuildTorches(courtyard.transform);

            // --- Lighting
            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.72f, 0.78f, 0.92f);   // cold blue-grey key
            sun.intensity = 9500f;   // HDRP directional lights use lux; 2.6 was near-black
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(38f, 210f, 0f);

            SetupGlobalVolumeAndSky();

            // --- Game systems root
            var systems = new GameObject("GameSystems");
            var input = systems.AddComponent<Game.Player.GameInput>();
            var restart = systems.AddComponent<Game.World.RestartManager>();

            // --- Player
            var playerPrefab = LoadPrefab($"{PrefabDir}/Player/PlayerKnight.prefab");
            if (playerPrefab != null)
            {
                var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
                player.transform.position = new Vector3(0f, 0.05f, 6f);
                player.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                player.name = "Player";

                // Spawn point for restart
                var spawn = new GameObject("PlayerSpawn");
                spawn.transform.position = player.transform.position;
                SetPrivateObj(restart, "player", player);
                SetPrivateObj(restart, "spawnPoint", spawn.transform);
            }

            // --- Camera
            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            var orbit = camGo.AddComponent<Game.Player.ThirdPersonOrbitCamera>();
            var playerT = GameObject.Find("Player");
            if (playerT != null) orbit.SetFollowTarget(playerT.transform);
            SetPrivate(orbit, "collisionMask", LayerMask.GetMask("Default"));
            SetPrivate(orbit, "distance", 4.4f);
            camGo.transform.position = new Vector3(0f, 2f, 10f);

            // --- Enemies
            var enemyPrefab = LoadPrefab($"{PrefabDir}/Enemies/EnemyGoblin.prefab");
            if (enemyPrefab != null)
            {
                foreach (var pos in new[]
                {
                    new Vector3(-5.5f, 0.05f, -3.5f),
                    new Vector3(5.8f, 0.05f, -6.5f),
                })
                {
                    var enemy = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab);
                    enemy.transform.position = pos;
                    enemy.name = "CursedGuardian_" + pos.x.ToString("F1");
                }
            }

            // --- HUD
            BuildHUD();

            // --- Ambient audio (2D loops)
            var ambGo = new GameObject("AmbienceAudio");
            var amb = ambGo.AddComponent<AudioSource>();
            amb.spatialBlend = 0f;
            amb.loop = true;
            amb.volume = 0.5f;
            var dungeonAmb = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Vendors/OGA_Sounds/ambience/dungeon_ambient.ogg");
            if (dungeonAmb != null) amb.clip = dungeonAmb;

            var windGo = new GameObject("WindAudio");
            var wind = windGo.AddComponent<AudioSource>();
            wind.spatialBlend = 0f;
            wind.loop = true;
            wind.volume = 0.35f;
            var windClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Vendors/OGA_Sounds/ambience/wind_0.ogg");
            if (windClip != null) wind.clip = windClip;

            // --- Save + bake navmesh
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, path);

            MarkGroundAndWallsStatic();
            NavMeshBuilder.BuildNavMesh();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, path);

            Debug.Log($"[Scenes] Built {path}");
        }

        // ---------------------------------------------------------------- courtyard construction

        private static void BuildPerimeter(Transform parent)
        {
            var wallGo = InstantiateKayKit("wall");
            if (wallGo == null) return;

            // Measure wall bounds (world) to tile the perimeter.
            var renderers = wallGo.GetComponentsInChildren<Renderer>(true);
            Bounds b = renderers[0].bounds;
            foreach (var r in renderers.Skip(1)) b.Encapsulate(r.bounds);
            float wallLen = Mathf.Max(1f, b.size.x);
            float wallHeight = b.size.y;
            float wallThickness = Mathf.Max(0.5f, b.size.z);
            Object.DestroyImmediate(wallGo);

            // Courtyard: 24m x 16m rectangle centered at origin.
            float halfX = 12f, halfZ = 8f;
            int nX = Mathf.Max(1, Mathf.RoundToInt((halfX * 2f) / wallLen));
            int nZ = Mathf.Max(1, Mathf.RoundToInt((halfZ * 2f) / wallLen));
            float stepX = (halfX * 2f) / nX;
            float stepZ = (halfZ * 2f) / nZ;

            void Place(string piece, Vector3 pos, float rotY, Transform t)
            {
                var go = InstantiateKayKit(piece);
                if (go == null) return;
                ApplyStone(go);
                go.transform.SetParent(t, false);
                go.transform.position = pos;
                go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
                go.isStatic = true;
                // Box collider covering the wall footprint.
                var col = go.AddComponent<BoxCollider>();
                col.size = new Vector3(stepX, wallHeight, wallThickness);
                col.center = new Vector3(0f, wallHeight * 0.5f, 0f);
            }

            int placed = 0;
            for (int i = 0; i < nX; i++)
            {
                bool hasGate = i == nX / 2; // leave one gate gap on the south side
                float x = -halfX + stepX * (i + 0.5f);
                if (!hasGate) Place("wall_broken", new Vector3(x, 0f, -halfZ), 0f, parent);
                placed++;
            }
            for (int i = 0; i < nX; i++)
            {
                float x = -halfX + stepX * (i + 0.5f);
                Place("wall", new Vector3(x, 0f, halfZ), 180f, parent);
            }
            for (int i = 0; i < nZ; i++)
            {
                float z = -halfZ + stepZ * (i + 0.5f);
                Place("wall", new Vector3(-halfX, 0f, z), 90f, parent);
                Place("wall_end_broken", new Vector3(halfX, 0f, z), 270f, parent);
            }

            // Broken corner pillars for silhouette variety.
            foreach (var (pos, rot) in new[]
            {
                (new Vector3(-halfX, 0f, -halfZ), 0f), (new Vector3(halfX, 0f, -halfZ), 90f),
                (new Vector3(-halfX, 0f, halfZ), 270f), (new Vector3(halfX, 0f, halfZ), 180f),
            })
            {
                var pillar = InstantiateKayKit("pillar_broken");
                if (pillar != null)
                {
                    ApplyStone(pillar);
                    pillar.transform.SetParent(parent, false);
                    pillar.transform.position = pos;
                    pillar.transform.rotation = Quaternion.Euler(0f, rot, 0f);
                    pillar.isStatic = true;
                    var col = pillar.AddComponent<BoxCollider>();
                    var rs = pillar.GetComponentsInChildren<Renderer>();
                    Bounds pb = rs[0].bounds;
                    foreach (var r in rs.Skip(1)) pb.Encapsulate(r.bounds);
                    col.size = new Vector3(Mathf.Max(0.8f, pb.size.x), pb.size.y, Mathf.Max(0.8f, pb.size.z));
                    col.center = new Vector3(0f, pb.size.y * 0.5f, 0f);
                }
            }

            // Stone gate doorframes on the south gate gap.
            var gate = InstantiateKayKit("wall_gate");
            if (gate != null)
            {
                gate.transform.SetParent(parent, false);
                gate.transform.position = new Vector3(0f, 0f, -halfZ);
                gate.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
                gate.isStatic = true;
                var col = gate.AddComponent<BoxCollider>();
                col.size = new Vector3(stepX * 0.35f, wallHeight, wallThickness);
                col.center = new Vector3(-stepX * 0.33f, wallHeight * 0.5f, 0f);
            }
        }

        private static void BuildProps(Transform parent)
        {
            void PlaceProp(string piece, Vector3 pos, float rot, Vector3 scale, Transform t)
            {
                var go = InstantiateKayKit(piece);
                if (go == null) return;
                if (piece.StartsWith("pillar") || piece.StartsWith("stairs") || piece.StartsWith("tileBrick") || piece.StartsWith("floorDecoration"))
                    ApplyStone(go, piece.StartsWith("tileBrick") || piece.StartsWith("floorDecoration"));
                go.transform.SetParent(t, false);
                go.transform.position = pos;
                go.transform.rotation = Quaternion.Euler(0f, rot, 0f);
                go.transform.localScale = scale;
                go.isStatic = true;
            }

            // Interior pillars along the nave.
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -5f : 5f;
                PlaceProp("pillar", new Vector3(x, 0f, 1.5f), 0f, Vector3.one, parent);
                PlaceProp("pillar_broken", new Vector3(x, 0f, -2.5f), 20f * i, Vector3.one, parent);
            }

            // Debris and dressing.
            PlaceProp("floorDecoration_shatteredBricks", new Vector3(2.5f, 0.02f, 2f), 15f, Vector3.one, parent);
            PlaceProp("floorDecoration_shatteredBricks", new Vector3(-3.2f, 0.02f, -4f), 74f, Vector3.one, parent);
            PlaceProp("tileBrickB_largeCrackedA", new Vector3(0f, 0.012f, -5.5f), 0f, Vector3.one, parent);
            PlaceProp("barrel", new Vector3(-9.5f, 0.1f, 3.2f), 35f, Vector3.one, parent);
            PlaceProp("barrel", new Vector3(-9.1f, 0.1f, 2.6f), 120f, Vector3.one, parent);
            PlaceProp("crateDark", new Vector3(9.4f, 0.1f, 3.0f), 55f, Vector3.one, parent);
            PlaceProp("potA", new Vector3(7.8f, 0.05f, -5.9f), 0f, Vector3.one, parent);
            PlaceProp("potB", new Vector3(-7.9f, 0.05f, -5.5f), 40f, Vector3.one, parent);
            PlaceProp("bookcaseFilled_broken", new Vector3(10.5f, 0.05f, -2.2f), 270f, Vector3.one, parent);
            PlaceProp("weaponRack", new Vector3(-10.4f, 0.05f, -1.8f), 90f, Vector3.one, parent);
            PlaceProp("banner", new Vector3(-2.6f, 0f, 7.2f), 180f, Vector3.one, parent);
            PlaceProp("chest_rare", new Vector3(3.1f, 0.05f, -6.8f), 200f, Vector3.one, parent);
            PlaceProp("stairs", new Vector3(0f, 0f, 7.0f), 0f, Vector3.one, parent);

            // Colliders on solid props (approximate boxes).
            foreach (Transform child in parent)
            {
                var rs = child.GetComponentsInChildren<Renderer>();
                if (rs == null || rs.Length == 0) continue;
                Bounds b = rs[0].bounds;
                foreach (var r in rs.Skip(1)) b.Encapsulate(r.bounds);
                if (b.size.y < 0.35f || child.name.StartsWith("floorDecoration") || child.name.StartsWith("tileBrick")) continue;

                var col = child.gameObject.AddComponent<BoxCollider>();
                col.size = new Vector3(b.size.x / child.lossyScale.x, b.size.y / child.lossyScale.y, b.size.z / child.lossyScale.z);
                Vector3 worldCenter = b.center;
                col.center = child.transform.InverseTransformPoint(worldCenter);
            }
        }

        private static void BuildTorches(Transform parent)
        {
            var torchPrefab = LoadPrefab($"{PrefabDir}/Environment/Torch.prefab");
            if (torchPrefab == null)
            {
                Debug.LogWarning("[Scenes] Torch prefab missing — skipping torches.");
                return;
            }
            foreach (var (pos, rot) in new[]
            {
                (new Vector3(-4.8f, 1.35f, -7.6f), 0f), (new Vector3(4.8f, 1.35f, -7.6f), 0f),
                (new Vector3(-11.6f, 1.35f, 2.0f), 90f), (new Vector3(11.6f, 1.35f, 2.0f), 270f),
                (new Vector3(-2.4f, 1.35f, 7.6f), 180f), (new Vector3(2.4f, 1.35f, 7.6f), 180f),
            })
            {
                var torch = (GameObject)PrefabUtility.InstantiatePrefab(torchPrefab);
                torch.transform.SetParent(parent, false);
                torch.transform.position = pos;
                torch.transform.rotation = Quaternion.Euler(0f, rot, 0f);
            }
        }

        // ---------------------------------------------------------------- sky / volume

        private static void SetupGlobalVolumeAndSky()
        {
            var volumeGo = new GameObject("GlobalVolume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile = profile;

            // HDRI sky — misty dawn (imported as equirectangular cubemap).
            var cube = EnsureHdriAsCubemap("Assets/_Vendors/PolyHaven/hdri/misty_dawn_2k.hdr");
            var visual = profile.Add<VisualEnvironment>(false);
            visual.skyType.Override(1);
            var sky = profile.Add<HDRISky>(true);
            if (cube != null) sky.hdriSky.value = cube;
            sky.hdriSky.overrideState = true;
            sky.skyIntensityMode.value = SkyIntensityMode.Multiplier;
            sky.skyIntensityMode.overrideState = true;
            sky.multiplier.value = 2.8f;
            sky.multiplier.overrideState = true;
            sky.rotation.value = 210f;
            sky.rotation.overrideState = true;

            // Cold grey fog with readable gameplay distance.
            var fog = profile.Add<Fog>(true);
            fog.enabled.value = true;
            fog.enabled.overrideState = true;
            fog.maxFogDistance.value = 90f;
            fog.maxFogDistance.overrideState = true;
            fog.baseHeight.value = -2f;
            fog.baseHeight.overrideState = true;
            fog.maximumHeight.value = 18f;
            fog.maximumHeight.overrideState = true;
            fog.meanFreePath.value = 120f;
            fog.meanFreePath.overrideState = true;
            fog.color.value = new Color(0.52f, 0.58f, 0.66f);
            fog.color.overrideState = true;

            // Fixed exposure keeps the scene readable.
            var exposure = profile.Add<Exposure>(true);
            exposure.mode.value = ExposureMode.Fixed;
            exposure.mode.overrideState = true;
            exposure.fixedExposure.value = 12.4f;
            exposure.fixedExposure.overrideState = true;

            // Persist components as sub-assets, and retain the existing profile GUID.
            const string profilePath = "Assets/Settings/GameplayVolumeProfile.asset";
            var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (existing == null)
                AssetDatabase.CreateAsset(profile, profilePath);
            else
            {
                // Preserve prior objects rather than invalidating external references.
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

        private static Cubemap EnsureHdriAsCubemap(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer != null && importer.textureShape != TextureImporterShape.TextureCube)
            {
                // Unity 6 auto-detects equirectangular sources for cube-shaped HDR imports.
                importer.textureShape = TextureImporterShape.TextureCube;
                importer.sRGBTexture = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Cubemap>(path);
        }

        // ---------------------------------------------------------------- HUD

        private static void BuildHUD()
        {
            var canvasGo = new GameObject("HUD");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            Image MakeBar(string name, Vector2 anchor, Vector2 size, Color color)
            {
                var bg = new GameObject(name + "BG", typeof(RectTransform), typeof(Image));
                bg.transform.SetParent(canvasGo.transform, false);
                var bgImg = bg.GetComponent<Image>();
                bgImg.color = new Color(0f, 0f, 0f, 0.55f);
                var bgRect = bg.GetComponent<RectTransform>();
                bgRect.anchorMin = anchor; bgRect.anchorMax = anchor;
                bgRect.pivot = new Vector2(0.5f, 0.5f);
                bgRect.anchoredPosition = new Vector2(0f, 0f);
                bgRect.sizeDelta = size + new Vector2(8f, 8f);

                var fill = new GameObject(name, typeof(RectTransform), typeof(Image));
                fill.transform.SetParent(bg.transform, false);
                var img = fill.GetComponent<Image>();
                img.color = color;
                var rect = fill.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(3f, 3f); rect.offsetMax = new Vector2(-3f, -3f);
                img.type = Image.Type.Filled;
                img.fillMethod = Image.FillMethod.Horizontal;
                return img;
            }

            var healthFill = MakeBar("HealthFill", new Vector2(0.5f, 0.02f), new Vector2(360f, 18f), new Color(0.78f, 0.15f, 0.12f, 0.95f));
            healthFill.transform.parent.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 26f);
            var staminaFill = MakeBar("StaminaFill", new Vector2(0.5f, 0.02f), new Vector2(300f, 12f), new Color(0.25f, 0.6f, 0.3f, 0.95f));
            staminaFill.transform.parent.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 8f);

            // Death panel + hint text.
            var deathGo = new GameObject("DeathPanel", typeof(RectTransform), typeof(CanvasGroup));
            deathGo.transform.SetParent(canvasGo.transform, false);
            var group = deathGo.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            var deathRect = deathGo.GetComponent<RectTransform>();
            deathRect.anchorMin = Vector2.zero; deathRect.anchorMax = Vector2.one;

            var hintGo = new GameObject("HintText", typeof(RectTransform), typeof(Text));
            hintGo.transform.SetParent(deathGo.transform, false);
            var hint = hintGo.GetComponent<Text>();
            hint.font = font;
            hint.fontSize = 28;
            hint.alignment = TextAnchor.MiddleCenter;
            hint.color = new Color(0.9f, 0.85f, 0.8f);
            hint.text = "You have fallen. Press R to rise again.";
            var hintRect = hint.GetComponent<RectTransform>();
            hintRect.anchorMin = new Vector2(0.5f, 0.35f); hintRect.anchorMax = new Vector2(0.5f, 0.35f);
            hintRect.sizeDelta = new Vector2(600f, 60f);

            var controlsGo = new GameObject("ControlsText", typeof(RectTransform), typeof(Text));
            controlsGo.transform.SetParent(canvasGo.transform, false);
            var controls = controlsGo.GetComponent<Text>();
            controls.font = font;
            controls.fontSize = 13;
            controls.alignment = TextAnchor.UpperLeft;
            controls.color = new Color(1f, 1f, 1f, 0.55f);
            controls.text = "WASD move · Shift sprint · Space dodge · LMB attack · Esc pause · R restart after death";
            var ctrlRect = controls.GetComponent<RectTransform>();
            ctrlRect.anchorMin = new Vector2(0.02f, 0.97f); ctrlRect.anchorMax = new Vector2(0.02f, 0.97f);
            ctrlRect.pivot = new Vector2(0f, 1f);
            ctrlRect.sizeDelta = new Vector2(520f, 30f);

            // Bind to HUD component.
            var hudGo = new GameObject("HUDComponent", typeof(Game.UI.HUD));
            var hud = hudGo.GetComponent<Game.UI.HUD>();
            SetPrivateObj(hud, "healthFill", healthFill);
            SetPrivateObj(hud, "staminaFill", staminaFill);
            SetPrivateObj(hud, "deathPanel", group);
            SetPrivateObj(hud, "infoText", hint);

            var player = GameObject.Find("Player");
            if (player != null) hud.BindPlayer(player);
        }

        // ---------------------------------------------------------------- art lab

        private static void BuildArtLab(string path)
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
                UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
                UnityEditor.SceneManagement.NewSceneMode.Single);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Ground";
            floor.transform.localScale = new Vector3(4f, 1f, 4f);
            var floorMat = LoadMat("MossyCobblestone");
            if (floorMat != null) floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Color.white;
            sun.intensity = 12000f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(45f, 30f, 0f);
            SetupGlobalVolumeAndSky();

            float x = 0f;
            void Line(string label, string[] pieces)
            {
                foreach (string p in pieces)
                {
                    var go = InstantiateKayKit(p);
                    if (go == null) continue;
                    go.transform.position = new Vector3(x, 0f, 0f);
                    x += 2.5f;
                }
            }

            Line("env", new[] { "wall", "wall_broken", "wallSingle", "wallSingle_window", "pillar", "pillar_broken", "torchWall", "stairs" });
            Line("props", new[] { "barrel", "crateDark", "potA", "banner", "weaponRack", "bookcaseFilled_broken", "chest_rare" });
            Line("weapons", new[] { "sword_common", "sword_uncommon", "sword_rare" });

            foreach (string name in new[] { "PlayerKnight", "EnemyGoblin" })
            {
                string sub = name == "PlayerKnight" ? "Player" : "Enemies";
                var prefab = LoadPrefab($"{PrefabDir}/{sub}/{name}.prefab");
                if (prefab != null)
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    go.transform.position = new Vector3(x, 0f, 0f);
                    x += 3f;
                }
            }

            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(x * 0.5f, 3.5f, 9f);
            camGo.transform.rotation = Quaternion.Euler(-15f, 0f, 0f);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, path);
            Debug.Log($"[Scenes] Built {path}");
        }

        // ---------------------------------------------------------------- helpers

        private static GameObject InstantiateKayKit(string piece)
        {
            string path = $"{KayKitModels}/{piece}.fbx";
            if (!File.Exists(path))
            {
                Debug.LogWarning($"[Scenes] Missing KayKit piece: {piece}");
                return null;
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabBuilder.FixRenderersPublic(go);
            return go;
        }


        private static void ApplyStone(GameObject go, bool mossy = false)
        {
            string matName = mossy ? "MossyStoneWall" : "CastleBrickBroken";
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{matName}.mat");
            if (mat == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
        }

        private static Material LoadMat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{name}.mat");

        private static GameObject LoadPrefab(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);

        private static void SetPrivate(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) { Debug.LogWarning($"[Scenes] Field '{field}' not found on {target.GetType().Name}."); return; }
            if (value is float f && prop.propertyType == SerializedPropertyType.Float) prop.floatValue = f;
            else if (value is int i && prop.propertyType == SerializedPropertyType.Integer) prop.intValue = i;
            else if (value is Object o && prop.propertyType == SerializedPropertyType.ObjectReference) prop.objectReferenceValue = o;
            so.ApplyModifiedProperties();
        }

        private static void SetPrivateObj(Object target, string field, Object value)
        {
            SetPrivate(target, field, value);
        }

        private static void MarkGroundAndWallsStatic()
        {
            // The plane + courtyard pieces are already flagged static at creation.
            // Re-flag to be safe after material assignment.
            var ground = GameObject.Find("Ground");
            if (ground != null) ground.isStatic = true;
        }
    }
}
