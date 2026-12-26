using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Game.EditorTools
{
    /// <summary>One-time scene creation. Original art scene, shared vendor assets and baked NavMesh are not edited.</summary>
    public static class VisualPass012
    {
        const string Source = "Assets/DarkFantasy_ArtPass.unity";
        const string Destination = "Assets/_Game/Scenes/RuinedSanctuary.unity";
        const string Root = "Assets/_Game/VisualPass012";
        const string Materials = "Assets/_Game/Materials/";
        const string Vendor = "Assets/_Vendors/KayKit_DungeonPack/Models/";

        [MenuItem("Game/Art Pass/Create 0.1.2 Ruined Sanctuary")]
        public static void Create()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Destination) != null)
            {
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(Destination);
                Debug.Log("[0.1.2] Sanctuary already exists; opened without overwriting your work. If generation previously failed, review the Console and back up the partial scene before retrying.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string source = AssetDatabase.LoadAssetAtPath<SceneAsset>(Source) != null ? Source : "Assets/_Game/Scenes/VerticalSlice.unity";
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/_Vendors/PolyHaven/hdri/misty_dawn_2k.hdr");
            var wall = AssetDatabase.LoadAssetAtPath<Material>(Materials + "MossyStoneWall.mat");
            var brick = AssetDatabase.LoadAssetAtPath<Material>(Materials + "CastleBrickBroken.mat");
            var floor = AssetDatabase.LoadAssetAtPath<Material>(Materials + "MossyCobblestone.mat");
            var ember = AssetDatabase.LoadAssetAtPath<Material>(Materials + "VFX_Ember.mat");
            if (cube == null || wall == null || brick == null || floor == null || ember == null)
            { Debug.LogError("[0.1.2] Required original sky/stone/ember assets missing. No scene changes made."); return; }
            if (AssetDatabase.IsValidFolder(Root))
            { Debug.LogError("[0.1.2] A previous partial generation exists at " + Root + ". Back it up and rename it before retrying; no assets were overwritten."); return; }
            var original = EditorSceneManager.OpenScene(source);
            var objects = original.GetRootGameObjects();
            if (!objects.Any(x => x.name == "Sun" && x.GetComponent<Light>() != null) ||
                !objects.Any(x => x.name == "GlobalVolume" && x.GetComponent<Volume>() != null) ||
                !objects.Any(x => x.name == "Ground" && x.GetComponent<Renderer>() != null) ||
                !objects.Any(x => x.name == "RuinedCourtyard") || !objects.Any(x => x.name == "GameSystems"))
            { Debug.LogError("[0.1.2] Source scene roots do not match expected layout. Aborted."); return; }
            if (!EditorSceneManager.SaveScene(original, Destination, true)) { Debug.LogError("Cannot copy scene."); return; }
            var scene = EditorSceneManager.OpenScene(Destination);
            AssetDatabase.CreateFolder("Assets/_Game", "VisualPass012");
            try
            {
                var roots = scene.GetRootGameObjects();
                GameObject Find(string name) => roots.FirstOrDefault(x => x.name == name);
                var stone = Stone(wall, "Stone", 0.8f, new Color(.75f,.76f,.76f), .45f);
                var masonry = Stone(brick, "Masonry", 0.85f, new Color(.74f,.75f,.78f), .40f);
                var pavement = Stone(floor, "Pavement", 0.68f, new Color(.78f,.79f,.78f), .48f);
                Find("Ground").GetComponent<Renderer>().sharedMaterial = pavement;
                var courtyard = Find("RuinedCourtyard");
                int replaced = 0;
                foreach (var renderer in courtyard.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = renderer.sharedMaterials;
                    // Scope replacement to architectural pieces; do not paint torches, banners or chests as stone.
                    string ancestry = "";
                    for (var t = renderer.transform; t != null && t != courtyard.transform; t = t.parent) ancestry += "/" + t.name.ToLowerInvariant();
                    bool structure = ancestry.Contains("wall") || ancestry.Contains("pillar") || ancestry.Contains("stairs") || ancestry.Contains("tilebrick") || ancestry.Contains("floordecoration");
                    if (ancestry.Contains("torch")) structure = false;
                    if (!structure) continue;
                    for (int i = 0; i < mats.Length; i++) mats[i] = ancestry.Contains("tile") || ancestry.Contains("floor") || ancestry.Contains("stairs") ? pavement : stone;
                    renderer.sharedMaterials = mats;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    replaced++;
                }
                ConfigureAtmosphere(Find("Sun").GetComponent<Light>(), Find("GlobalVolume").GetComponent<Volume>(), cube);
                var background = new GameObject("Sanctuary_Backdrop_012");
                // All new large geometry is beyond the original 40x34m ground, so no change to the existing walkable NavMesh.
                var large = GothicFrame("GreatArch", 3.8f, 4.8f, .82f, 1.05f, 13);
                var small = GothicFrame("SideArch", 2.15f, 3.5f, .65f, .78f, 10);
                PlaceFrame(background.transform, "Great chapel portal", large, masonry, new Vector3(0,0,-19.5f));
                PlaceFrame(background.transform, "West aisle", small, stone, new Vector3(-7.3f,0,-20f));
                PlaceFrame(background.transform, "East aisle", small, stone, new Vector3(7.3f,0,-20f));
                PlaceFrame(background.transform, "Distant nave", large, stone, new Vector3(0,0,-25f));
                // Flanking silhouettes with repeated pointed architecture, outside the arena.
                PlaceFrame(background.transform, "West outer buttress", small, masonry, new Vector3(-14f,0,-20.5f), 12f);
                PlaceFrame(background.transform, "East outer buttress", small, masonry, new Vector3(14f,0,-20.5f), -12f);
                // Small ground stones near boundary only; existing FBX with original licensed textures replaced by local stone.
                int props = Dress(courtyard.transform, stone);
                var hot = Emission(ember, "FlameCore", new Color(90f,26f,3.8f,1f));
                var warm = Emission(ember, "Embers", new Color(35f,6f,.55f,1f));
                var particleMesh = EmberMesh();
                int torches = 0;
                foreach (var flicker in courtyard.GetComponentsInChildren<Game.World.TorchFlicker>(true))
                {
                    var light = flicker.GetComponentInChildren<Light>(true);
                    if (light == null) continue;
                    // Existing prefab already positions its light near the torch head.
                    light.color = new Color(1f,.50f,.19f);
                    light.range = 7f;
                    light.intensity = 500f;
                    light.shadows = torches < 2 ? LightShadows.Soft : LightShadows.None;
                    var so = new SerializedObject(flicker);
                    so.FindProperty("baseIntensity").floatValue = 500f;
                    so.FindProperty("flickerAmplitude").floatValue = 85f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    var flame = new GameObject("Fire_012");
                    flame.transform.SetParent(light.transform, false);
                    Particles(flame.transform, "Flame", hot, particleMesh, 22f, .25f, .14f, .95f, false);
                    Particles(flame.transform, "Sparks", warm, particleMesh, 8f, .75f, .035f, 1.35f, true);
                    // Wind is not fire audio; remove repeated wind playback from individual torches only.
                    foreach (var audio in flicker.GetComponentsInChildren<AudioSource>(true)) if (audio.clip != null && audio.clip.name.Contains("wind")) audio.enabled = false;
                    torches++;
                }
                var impact = new GameObject("ImpactSparks_012");
                Particles(impact.transform, "Burst", warm, particleMesh, 0f, .32f, .055f, 3.2f, true);
                var burst = impact.GetComponentInChildren<ParticleSystem>();
                var burstMain = burst.main; burstMain.loop = false; burstMain.duration = .5f;
                var burstEmission = burst.emission; burstEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, 16) });
                var burstShape = burst.shape; burstShape.shapeType = ParticleSystemShapeType.Sphere; burstShape.radius = .06f;
                var impactPrefab = PrefabUtility.SaveAsPrefabAsset(impact, Root + "/ImpactSparks.prefab");
                Object.DestroyImmediate(impact);
                var player = Find("Player");
                if (player != null && impactPrefab != null)
                {
                    foreach (var weapon in player.GetComponentsInChildren<Game.Combat.MeleeWeapon>(true))
                    {
                        var so = new SerializedObject(weapon); var field = so.FindProperty("impactVfxPrefab");
                        if (field != null && field.objectReferenceValue == null) { field.objectReferenceValue = impactPrefab; so.ApplyModifiedPropertiesWithoutUndo(); }
                    }
                }
                var systems = Find("GameSystems");
                if (systems.GetComponent<Game.World.PauseController>() == null) systems.AddComponent<Game.World.PauseController>();
                var cam = Find("MainCamera")?.GetComponent<Camera>();
                if (cam != null) { cam.fieldOfView = 58f; cam.farClipPlane = 160f; }
                var ambient = Find("AmbienceAudio")?.GetComponent<AudioSource>();
                if (ambient != null) { ambient.volume = .40f; ambient.playOnAwake = true; }
                var wind = Find("WindAudio")?.GetComponent<AudioSource>();
                if (wind != null) { wind.volume = .19f; wind.playOnAwake = true; }
                EditorSceneManager.MarkSceneDirty(scene);
                AssetDatabase.SaveAssets();
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Scene save failed.");
                EditorBuildSettings.scenes = new[] {new EditorBuildSettingsScene(Destination,true)}.Concat(EditorBuildSettings.scenes.Where(x => x.path != Destination)).ToArray();
                Debug.Log($"[0.1.2] Saved {Destination}: {replaced} stone renderers, 6 modular arches, {props} debris props, {torches} torch effects. Original NavMesh reference preserved, verify enemy movement locally. Play and inspect visuals before commit.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[0.1.2] Partial generation; original scene was not overwritten. Do not commit partial output. " + ex);
            }
        }

        static void ConfigureAtmosphere(Light sun, Volume volume, Cubemap cube)
        {
            sun.transform.rotation = Quaternion.Euler(22f, 155f, 0f);
            sun.useColorTemperature = false; sun.color = new Color(.74f,.82f,1f); sun.intensity = 3200f; sun.shadows = LightShadows.Soft;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, Root + "/Atmosphere.asset");
            Add<VisualEnvironment>(profile).skyType.Override(1);
            var sky = Add<HDRISky>(profile); sky.hdriSky.Override(cube); sky.skyIntensityMode.Override(SkyIntensityMode.Multiplier); sky.multiplier.Override(.65f); sky.rotation.Override(155f);
            var exposure = Add<Exposure>(profile); exposure.mode.Override(ExposureMode.Fixed); exposure.fixedExposure.Override(9.4f);
            var fog = Add<Fog>(profile); fog.enabled.Override(true); fog.meanFreePath.Override(52f); fog.baseHeight.Override(-1f); fog.maximumHeight.Override(15f); fog.maxFogDistance.Override(130f); fog.color.Override(new Color(.29f,.35f,.42f));
            OptionalBool(fog,"enableVolumetricFog",true);
            var fogSerialized = new SerializedObject(fog);
            var colorMode = fogSerialized.FindProperty("colorMode");
            var colorValue = colorMode?.FindPropertyRelative("m_Value");
            var colorOverride = colorMode?.FindPropertyRelative("m_OverrideState");
            if (colorValue != null && colorOverride != null && colorValue.propertyType == SerializedPropertyType.Enum)
            {
                int constant = Array.FindIndex(colorValue.enumNames, name => name.IndexOf("Constant", StringComparison.OrdinalIgnoreCase) >= 0);
                if (constant >= 0) { colorValue.enumValueIndex = constant; colorOverride.boolValue = true; fogSerialized.ApplyModifiedPropertiesWithoutUndo(); }
            }
            Add<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);
            var grade = Add<ColorAdjustments>(profile); grade.contrast.Override(13f); grade.saturation.Override(-18f);
            Add<Bloom>(profile).intensity.Override(.16f);
            Add<Vignette>(profile).intensity.Override(.16f);
            foreach (var c in profile.components) EditorUtility.SetDirty(c);
            EditorUtility.SetDirty(profile); volume.isGlobal = true; volume.weight = 1f; volume.sharedProfile = profile;
        }
        static T Add<T>(VolumeProfile p) where T : VolumeComponent
        { var c = p.Add<T>(false); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c,p); return c; }
        static void OptionalBool(VolumeComponent c, string field, bool value)
        {
            var so = new SerializedObject(c); var p = so.FindProperty(field); var v = p?.FindPropertyRelative("m_Value"); var o = p?.FindPropertyRelative("m_OverrideState");
            if (v == null || o == null) { Debug.LogWarning("Optional HDRP field unavailable: " + field); return; }
            v.boolValue = value; o.boolValue = true; so.ApplyModifiedPropertiesWithoutUndo();
        }
        static Material Stone(Material src,string name,float worldScale,Color tint,float roughnessMax)
        {
            var m = new Material(src) { name = name };
            m.SetColor("_BaseColor",tint); m.SetFloat("_Metallic",0f); m.SetFloat("_Smoothness",.28f);
            if (m.HasProperty("_SmoothnessRemapMax")) m.SetFloat("_SmoothnessRemapMax",roughnessMax);
            if (m.HasProperty("_UVBase") && m.HasProperty("_TexWorldScale"))
            {
                m.SetFloat("_UVBase",5f); m.SetFloat("_TexWorldScale",worldScale); m.SetTextureScale("_BaseColorMap",Vector2.one);
                m.DisableKeyword("_MAPPING_PLANAR"); m.EnableKeyword("_MAPPING_TRIPLANAR");
            }
            AssetDatabase.CreateAsset(m,Root + "/" + name + ".mat"); return m;
        }
        static Material Emission(Material src,string name,Color color)
        {
            var m = new Material(src) { name = name }; m.SetColor("_EmissiveColor",color);
            if(m.HasProperty("_EmissiveExposureWeight")) m.SetFloat("_EmissiveExposureWeight",0f);
            AssetDatabase.CreateAsset(m,Root + "/" + name + ".mat"); return m;
        }
        static void PlaceFrame(Transform parent,string name,Mesh mesh,Material mat,Vector3 position,float angle=0f)
        {
            var go = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer)); go.transform.SetParent(parent,false); go.transform.position=position; go.transform.rotation=Quaternion.Euler(0,angle,0);
            go.GetComponent<MeshFilter>().sharedMesh=mesh; go.GetComponent<MeshRenderer>().sharedMaterial=mat;
            // Decorative backdrop, intentionally no colliders or NavMesh changes.
        }
        static int Dress(Transform parent,Material material)
        {
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(Vendor+"floorDecoration_shatteredBricks.fbx"); if(model==null)return 0;
            var group=new GameObject("Boundary_Debris_012"); group.transform.SetParent(parent,false);
            var random=new System.Random(712); int n=0;
            foreach(float x in new[]{-10.4f,10.4f}) for(int i=0;i<5;i++)
            {
                var go=(GameObject)PrefabUtility.InstantiatePrefab(model,group.transform); go.name="Weathered masonry "+(++n);
                go.transform.localPosition=new Vector3(x,.025f,-6f+i*2.7f); go.transform.localRotation=Quaternion.Euler(0,(float)random.NextDouble()*360f,0); go.transform.localScale=Vector3.one*(.35f+(float)random.NextDouble()*.22f);
                foreach(var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterials=r.sharedMaterials.Select(_=>material).ToArray();
                foreach(var c in go.GetComponentsInChildren<Collider>()) c.enabled=false;
            }
            return n;
        }
        static void Particles(Transform parent,string name,Material material,Mesh mesh,float rate,float life,float size,float speed,bool sparks)
        {
            var go=new GameObject(name); go.transform.SetParent(parent,false); var ps=go.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main; main.loop=true; main.playOnAwake=true; main.startLifetime=new ParticleSystem.MinMaxCurve(life*.65f,life*1.25f); main.startSpeed=new ParticleSystem.MinMaxCurve(speed*.6f,speed); main.startSize=new ParticleSystem.MinMaxCurve(size*.55f,size); main.maxParticles=64; main.simulationSpace=ParticleSystemSimulationSpace.World;
            var emission=ps.emission; emission.rateOverTime=rate; var shape=ps.shape; shape.enabled=true; shape.shapeType=ParticleSystemShapeType.Cone; shape.angle=sparks ? 22f : 10f; shape.radius=sparks ? .075f : .055f; shape.rotation=new Vector3(-90,0,0);
            var sizeLife=ps.sizeOverLifetime; sizeLife.enabled=true; sizeLife.size=new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(new Keyframe(0,.35f),new Keyframe(.25f,1f),new Keyframe(1,0f)));
            var noise=ps.noise; noise.enabled=true; noise.strength=sparks ? .14f : .08f; noise.frequency=2f;
            var renderer=ps.GetComponent<ParticleSystemRenderer>(); renderer.renderMode=ParticleSystemRenderMode.Mesh; renderer.mesh=mesh; renderer.sharedMaterial=material; renderer.shadowCastingMode=ShadowCastingMode.Off; renderer.receiveShadows=false;
        }
        static Mesh EmberMesh()
        {
            var b=new MasonryMesh(); b.Solid(new[]{new Vector2(-.35f,-.5f),new Vector2(.35f,-.5f),new Vector2(.23f,.25f),new Vector2(0,1.3f),new Vector2(-.23f,.25f)},.35f,.04f);
            var mesh=b.Finish("TaperedEmber"); AssetDatabase.CreateAsset(mesh,Root+"/TaperedEmber.asset"); return mesh;
        }
        // Two circular arcs meeting at a pointed apex, individual inset voussoirs and chamfered masonry courses.
        static Mesh GothicFrame(string name,float half,float spring,float thickness,float depth,int stones)
        {
            var b=new MasonryMesh(); float inner=2*half, outer=inner+thickness;
            float endInner=Mathf.Acos(half/inner),endOuter=Mathf.Acos(half/outer);
            Vector2 Point(float side,float radius,float angle) => new Vector2(side*(radius*Mathf.Cos(angle)-half),spring+radius*Mathf.Sin(angle));
            for(int side=-1;side<=1;side+=2)
            {
                for(int i=0;i<stones;i++)
                {
                    float a=(i+.025f)/stones, z=(i+.975f)/stones;
                    b.Solid(new[]{Point(side,inner,endInner*a),Point(side,outer,endOuter*a),Point(side,outer,endOuter*z),Point(side,inner,endInner*z)},depth,.026f);
                }
                int rows=Mathf.CeilToInt(spring/.43f);
                for(int j=0;j<rows;j++)
                {
                    float lo=j*spring/rows+.009f,hi=(j+1)*spring/rows-.009f;
                    float center=side*(half+thickness*.5f), width=thickness*(j==0?1.32f:1f);
                    b.Solid(new[]{new Vector2(center-width/2,lo),new Vector2(center+width/2,lo),new Vector2(center+width/2,hi),new Vector2(center-width/2,hi)},depth*(j==0?1.25f:1f),.025f);
                }
            }
            var mesh=b.Finish(name); AssetDatabase.CreateAsset(mesh,Root+"/"+name+".asset"); return mesh;
        }
        sealed class MasonryMesh
        {
            readonly List<Vector3> v=new List<Vector3>(); readonly List<int> indices=new List<int>(); readonly List<Vector2> uv=new List<Vector2>();
            public void Solid(Vector2[] outline,float depth,float bevel)
            {
                Vector2 c=Vector2.zero; foreach(var p in outline)c+=p; c/=outline.Length;
                var center=new Vector3(c.x,c.y,0); int n=outline.Length; var rings=new Vector3[4,n];
                for(int j=0;j<n;j++)
                {
                    var p=outline[j]; var inset=Vector2.MoveTowards(p,c,bevel);
                    rings[0,j]=new Vector3(inset.x,inset.y,-depth/2); rings[1,j]=new Vector3(p.x,p.y,-depth/2+bevel);
                    rings[2,j]=new Vector3(p.x,p.y,depth/2-bevel); rings[3,j]=new Vector3(inset.x,inset.y,depth/2);
                }
                for(int k=0;k<3;k++) for(int j=0;j<n;j++) { int next=(j+1)%n; Face(new[]{rings[k,j],rings[k,next],rings[k+1,next],rings[k+1,j]},center); }
                foreach(int k in new[]{0,3}) { var face=new Vector3[n]; for(int j=0;j<n;j++)face[j]=rings[k,j]; Face(face,center); }
            }
            void Face(Vector3[] face,Vector3 center)
            {
                Vector3 normal=Vector3.Cross(face[1]-face[0],face[2]-face[0]); Vector3 avg=Vector3.zero; foreach(var p in face)avg+=p; avg/=face.Length;
                if(Vector3.Dot(normal,avg-center)<0) { Array.Reverse(face); normal=-normal; }
                int start=v.Count; var n=normal.normalized;
                foreach(var p in face) { v.Add(p); uv.Add(Mathf.Abs(n.z)>.5f?new Vector2(p.x,p.y):Mathf.Abs(n.y)>.5f?new Vector2(p.x,p.z):new Vector2(p.z,p.y)); }
                for(int i=1;i<face.Length-1;i++){indices.Add(start);indices.Add(start+i);indices.Add(start+i+1);}
            }
            public Mesh Finish(string name)
            { var mesh=new Mesh{name=name};mesh.SetVertices(v);mesh.SetTriangles(indices,0);mesh.SetUVs(0,uv);mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();return mesh; }
        }
    }
}
