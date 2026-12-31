using System;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Driftwake.Editor
{
    public static class DriftwakeBuilder
    {
        const string Root = "Assets/Driftwake";
        const string Generated = Root + "/Generated";
        public const string ScenePath = Generated + "/Driftwake.unity";

        [MenuItem("Driftwake/Build Scenes")]
        public static void BuildScenes()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AssetDatabase.Refresh();
            foreach (string character in new[] { "baldy", "jackety", "raccony", "woody" })
            {
                var importer = AssetImporter.GetAtPath(Root + "/Models/" + character + ".glb");
                if (!importer) throw new InvalidOperationException("Missing character: " + character);
                var settingsObject = new SerializedObject(importer);
                var animation = settingsObject.FindProperty("importSettings.animationMethod");
                if (animation == null) throw new InvalidOperationException("glTFast animation settings unavailable.");
                if (animation.intValue != 1)
                {
                    animation.intValue = 1;
                    settingsObject.ApplyModifiedPropertiesWithoutUndo();
                    importer.SaveAndReimport();
                }
            }
            var models = new[] { Model("milano"), Model("milano_interior") };

            if (!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder(Root,"Generated");
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Generated+"/Renderer.asset");
            if (!renderer)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer,Generated+"/Renderer.asset");
            }
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Generated+"/DriftwakeURP.asset");
            if (!urp)
            {
                urp = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(urp,Generated+"/DriftwakeURP.asset");
            }
            GraphicsSettings.defaultRenderPipeline = urp;
            QualitySettings.renderPipeline = urp;
            QualitySettings.shadowDistance = 25;
            PlayerSettings.productName = "Driftwake";
            PlayerSettings.companyName = "Driftwake";
            PlayerSettings.bundleVersion = "0.6";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.runInBackground = true;
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var input = settings.FindProperty("activeInputHandler");
            if (input != null && input.intValue != 1)
            {
                input.intValue = 1;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var gameObject = new GameObject("Driftwake session");
            gameObject.AddComponent<NetworkObject>();
            var game = gameObject.AddComponent<DriftwakeGame>();
            var netRoot = new GameObject("Network manager");
            game.transport = netRoot.AddComponent<UnityTransport>();
            game.net = netRoot.AddComponent<NetworkManager>();
            game.net.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = game.transport, EnableSceneManagement = true,
                ConnectionApproval = true, TickRate = 30, ProtocolVersion = 2
            };

            game.hull = new GameObject("Exterior • +Z forward").transform;
            var exterior = (GameObject)PrefabUtility.InstantiatePrefab(models[0], game.hull);
            var leftEngine = Required(exterior.transform,"Engine_Glow_Core_L");
            var rightEngine = Required(exterior.transform,"Engine_Glow_Core_R");
            Align(exterior.transform,leftEngine,rightEngine,leftEngine);
            foreach (Transform t in game.hull.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 9;
            game.cabin = new GameObject("Interior • layer 8").transform;
            game.cabin.position = new Vector3(0,0,480);
            var interior = (GameObject)PrefabUtility.InstantiatePrefab(models[1],game.cabin);
            // The upstream optimization merges by material and removes individual seat nodes.
            // The anchors below preserve the verified positions of the original model.
            interior.transform.localScale = new Vector3(-1,1,1);
            game.pilotSeat = CabinAnchor(game.cabin,"Seat_Pilot_L",new(-1.42f,.57f,1.34f));
            game.navigatorSeat = CabinAnchor(game.cabin,"Seat_Copilot_R",new(1.42f,.54f,1.33f));
            game.airlock = CabinAnchor(game.cabin,"Aft_Airlock_Door",new(0,1.18f,-6.42f));
            foreach (Transform t in game.cabin.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 8;
            AddCabinColliders(game.cabin,game.pilotSeat,game.navigatorSeat);

            game.effectsMaterial = Material("Effect",new Color(.64f,.87f,1));
            string particlesPath = Generated+"/Particles.mat";
            game.particleMaterial = AssetDatabase.LoadAssetAtPath<Material>(particlesPath);
            if (!game.particleMaterial)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                game.particleMaterial = new Material(shader ? shader : game.effectsMaterial.shader);
                AssetDatabase.CreateAsset(game.particleMaterial,particlesPath);
            }
            game.plasmaMaterial = BuildPlasmaMaterial();
            game.plasmaCore = AssetDatabase.LoadAssetAtPath<Material>("Assets/Houidisoft technology/Plasma Shader/Materials/plsm.mat");
            game.rockPrefabs = BuildRockPrefabs();
            game.enemyPrefabs = BuildEnemyPrefabs();
            game.crewPrefabs = new GameObject[4];
            for (int i = 0; i < game.crewPrefabs.Length; i++)
                game.crewPrefabs[i] = Crew(i);

            var cameraObject = new GameObject("Player camera");
            cameraObject.tag = "MainCamera";
            game.mainCamera = cameraObject.AddComponent<Camera>();
            game.mainCamera.clearFlags = CameraClearFlags.Skybox;
            game.mainCamera.backgroundColor = new Color(.017f,.029f,.06f);
            game.mainCamera.nearClipPlane = .055f; game.mainCamera.farClipPlane = 235;
            cameraObject.AddComponent<AudioListener>();
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.23f,.28f,.38f);
            RenderSettings.skybox = GalaxySky();
            var sun = new GameObject("Key light").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(.81f,.88f,1); sun.intensity = 1.65f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(42,-32,0);
            var engineVolume = MicroAvlMaterial("Engine Volume",new Color(.18f,.56f,1),.14f);
            game.engineVolumes = new Renderer[2];
            if (engineVolume)
            {
                game.engineVolumes[0] = MicroAvlSphere(game.hull,"Port engine volume",
                    game.hull.InverseTransformPoint(leftEngine.position) + Vector3.back*.6f,3.6f,engineVolume,9);
                game.engineVolumes[1] = MicroAvlSphere(game.hull,"Starboard engine volume",
                    game.hull.InverseTransformPoint(rightEngine.position) + Vector3.back*.6f,3.6f,engineVolume,9);
            }
            var cabinVolume = MicroAvlMaterial("Cabin Volume",new Color(.48f,.68f,1),.055f);
            for (int i = 0; i < 4; i++)
            {
                var light = new GameObject("Cabin light " + i).AddComponent<Light>();
                light.transform.SetParent(game.cabin,false);
                light.transform.localPosition = new Vector3(0,2.42f,2.3f-i*2.55f);
                light.color = i == 3 ? new Color(1,.58f,.34f) : new Color(.5f,.76f,1);
                light.type = LightType.Point; light.range = 4.5f; light.intensity = 2.6f;
                if (cabinVolume && i % 2 == 0)
                    MicroAvlSphere(game.cabin,"Cabin volumetric light " + i,
                        light.transform.localPosition + Vector3.down*.65f,2.9f,cabinVolume,8);
            }
            AddStars(game.effectsMaterial);
            AddAsteroidField(game.rockPrefabs);
            EditorSceneManager.SaveScene(scene,ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath,true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"Driftwake built. Pilot {game.pilotSeat.localPosition}, navigator {game.navigatorSeat.localPosition}, " +
                $"airlock {game.cabin.InverseTransformPoint(game.airlock.position)}, left/right engines {leftEngine.position}/{rightEngine.position}.");
        }

        public static void BuildScenesAndWindows()
        {
            BuildScenes();
            BuildWindows();
        }

        [MenuItem("Driftwake/Validate Crew Animations")]
        public static void ValidateCrewAnimations()
        {
            foreach (string role in DriftwakeGame.Roles)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Generated + "/" + role + ".prefab");
                var animation = prefab ? prefab.GetComponentInChildren<Animation>(true) : null;
                if (!animation) throw new InvalidOperationException("Missing animation component: " + role);
                bool idle = false, walk = false, shoot = false;
                foreach (AnimationState state in animation)
                {
                    string name = state.name.ToLowerInvariant();
                    idle |= name.EndsWith("_idle");
                    walk |= name.EndsWith("_walk");
                    shoot |= name.EndsWith("_shoot");
                }
                if (!idle || !walk || !shoot)
                    throw new InvalidOperationException("Missing animation clips: " + role);
            }
            Debug.Log("DRIFTWAKE_CREW_ANIMATIONS_PASS");
        }

        public static void ValidateAndBuildWindows()
        {
            ValidateWoodyTextures();
            ValidateCrewAnimations();
            BuildWindows();
        }

        public static void BuildFinalWindows()
        {
            BuildScenes();
            ValidateAndBuildWindows();
        }

        static void ValidateWoodyTextures()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Generated + "/SPROUT.prefab");
            if (!prefab) throw new InvalidOperationException("Missing Sprout prefab.");
            var found = new System.Collections.Generic.HashSet<string>();
            foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
            foreach (var material in renderer.sharedMaterials)
                if (material && material.HasProperty("_BaseMap") && material.GetTexture("_BaseMap"))
                    found.Add(material.name);
            foreach (string name in new[] { "Woody Bark", "Woody Rings", "Woody Leaves" })
                if (!found.Contains(name)) throw new InvalidOperationException("Missing textured Woody material: " + name);
            Debug.Log("DRIFTWAKE_WOODY_TEXTURES_PASS");
        }

        [MenuItem("Driftwake/Build Windows Player")]
        public static void BuildWindows()
        {
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)) BuildScenes();
            const string output = "Builds/Windows/Driftwake.exe";
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new[] { ScenePath },output,BuildTarget.StandaloneWindows64,BuildOptions.None);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new InvalidOperationException("Driftwake Windows build " + report.summary.result);
            Debug.Log("DRIFTWAKE_WINDOWS_BUILD_PASS " + report.summary.outputPath);
        }

        static GameObject Model(string name)
        {
            string path = Root + "/Models/" + name + ".glb";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!asset) throw new InvalidOperationException("glTFast did not import " + path);
            return asset;
        }

        static Transform Required(Transform root,string part) =>
            DriftwakeGame.Find(root,part) ?? throw new InvalidOperationException("Imported marker missing: "+part);

        static void Align(Transform model,Transform left,Transform right,Transform aft)
        {
            if (model.parent.InverseTransformPoint(aft.position).z > 0)
                model.localRotation = Quaternion.Euler(0,180,0);
            if (model.parent.InverseTransformPoint(left.position).x > model.parent.InverseTransformPoint(right.position).x)
                model.localScale = new Vector3(-1,1,1);
            if (model.parent.InverseTransformPoint(left.position).x >= model.parent.InverseTransformPoint(right.position).x ||
                model.parent.InverseTransformPoint(aft.position).z >= 0)
                throw new InvalidOperationException("Could not align " + model.name + " to +Z with pilot left.");
        }

        static Material BuildPlasmaMaterial()
        {
            const string preset = "Assets/Houidisoft technology/Plasma Shader/Materials/plsm2.mat";
            var imported = AssetDatabase.LoadAssetAtPath<Material>(preset);
            if (imported && imported.shader && imported.shader.isSupported)
            {
                Debug.Log("Driftwake plasma uses " + preset);
                return imported;
            }

            Shader shader = Shader.Find("Driftwake/Plasma Bolt");
            string output = Generated+"/Plasma Bolt.mat";
            var result = AssetDatabase.LoadAssetAtPath<Material>(output);
            if (!result)
            {
                result = new Material(shader);
                AssetDatabase.CreateAsset(result,output);
            }
            else if (result.shader != shader)
            {
                result.shader = shader;
                EditorUtility.SetDirty(result);
            }
            return result;
        }

        static GameObject[] BuildRockPrefabs()
        {
            var pack = (GameObject)PrefabUtility.InstantiatePrefab(Model("asteroids_pack_rocky_version"));
            var sources = pack.GetComponentsInChildren<MeshRenderer>();
            if (sources.Length == 0) throw new InvalidOperationException("The rocky asteroid pack did not import any meshes.");
            var prefabs = new GameObject[Mathf.Min(sources.Length,6)];
            for (int i = 0; i < prefabs.Length; i++)
            {
                MeshRenderer source = sources[i];
                var root = new GameObject("Chase asteroid "+(i+1));
                var model = new GameObject(source.name);
                model.transform.SetParent(root.transform,false);
                model.transform.SetPositionAndRotation(source.transform.position-source.bounds.center,source.transform.rotation);
                model.transform.localScale = source.transform.lossyScale;
                model.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
                var renderer = model.AddComponent<MeshRenderer>();
                var surfaces = source.sharedMaterials;
                for (int j = 0; j < surfaces.Length; j++)
                    surfaces[j] = BuildRockSurface(surfaces[j],i,j);
                renderer.sharedMaterials = surfaces;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                // Network size is the approximate radius of the visible mesh.
                Vector3 extents = renderer.bounds.extents;
                float radius = Mathf.Max(extents.x,Mathf.Max(extents.y,extents.z));
                model.transform.localPosition /= radius;
                model.transform.localScale /= radius;
                prefabs[i] = PrefabUtility.SaveAsPrefabAsset(root,Generated+"/Chase Asteroid "+(i+1)+".prefab");
                UnityEngine.Object.DestroyImmediate(root);
            }
            UnityEngine.Object.DestroyImmediate(pack);
            return prefabs;
        }

        static GameObject[] BuildEnemyPrefabs()
        {
            string[] names = { "enemy_crimson", "enemy_emerald", "enemy_gold" };
            var result = new GameObject[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                var root = new GameObject(names[i]);
                PrefabUtility.InstantiatePrefab(Model(names[i]),root.transform);
                result[i] = PrefabUtility.SaveAsPrefabAsset(root,Generated + "/Enemy" + i + ".prefab");
                UnityEngine.Object.DestroyImmediate(root);
            }
            return result;
        }

        static Material GalaxySky()
        {
            const string path = Generated + "/Galaxy Sky.mat";
            var shader = Shader.Find("Driftwake/Galaxy Sky");
            if (!shader || !shader.isSupported) throw new InvalidOperationException("Galaxy Sky shader did not import.");
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!sky)
            {
                sky = new Material(shader);
                AssetDatabase.CreateAsset(sky,path);
            }
            else if (sky.shader != shader) { sky.shader = shader; EditorUtility.SetDirty(sky); }
            return sky;
        }

        static Material MicroAvlMaterial(string name,Color color,float intensity)
        {
            const string source = "Assets/AkiDevCat/MicroAVL/Resources/MicroAVL/M_DefaultLight.mat";
            var imported = AssetDatabase.LoadAssetAtPath<Material>(source);
            if (!imported || !imported.shader || !imported.shader.isSupported)
            {
                Debug.LogWarning("MicroAVL is not imported; open Package Manager > My Assets and import the owned package.");
                return null;
            }
            string path = Generated + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(imported);
                AssetDatabase.CreateAsset(material,path);
            }
            material.SetColor("_Color",color);
            material.SetFloat("_Intensity",intensity);
            material.SetFloat("_Scattering",.08f);
            material.SetFloat("_RampPower",1.5f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Renderer MicroAvlSphere(Transform parent,string name,Vector3 position,float diameter,Material material,int layer)
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = name;
            sphere.layer = layer;
            sphere.transform.SetParent(parent,false);
            sphere.transform.localPosition = position;
            sphere.transform.localScale = Vector3.one * diameter;
            UnityEngine.Object.DestroyImmediate(sphere.GetComponent<Collider>());
            var renderer = sphere.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        static Material BuildRockSurface(Material source,int asteroid,int surface)
        {
            var shader = Shader.Find("Toby Fredson/The Toby Foliage Engine/(TTFE) Mesh");
            if (!source || !shader || !shader.isSupported || ShaderUtil.ShaderHasError(shader)) return source;
            string path = Generated+$"/Chase Rock {asteroid}-{surface}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material,path);
            }

            Texture albedo = source.mainTexture;
            if (!albedo && source.HasProperty("baseColorTexture")) albedo = source.GetTexture("baseColorTexture");
            if (!albedo && source.HasProperty("_BaseMap")) albedo = source.GetTexture("_BaseMap");
            Texture normal = source.HasProperty("normalTexture") ? source.GetTexture("normalTexture") : null;
            if (!normal && source.HasProperty("_BumpMap")) normal = source.GetTexture("_BumpMap");
            material.SetTexture("_AlbedoMap",albedo);
            material.SetTexture("_NormalMap",normal);
            material.SetColor("_AlbedoColor",Color.white);
            material.SetFloat("_SmoothnessAmount",.15f);
            EditorUtility.SetDirty(material);
            if (asteroid == 0 && surface == 0) Debug.Log("Driftwake chase rocks use " + shader.name);
            return material;
        }

        static Transform CabinAnchor(Transform root,string name,Vector3 localPosition)
        {
            var anchor = new GameObject(name).transform;
            anchor.SetParent(root,false);
            anchor.localPosition = localPosition;
            return anchor;
        }

        static void AddAsteroidField(GameObject[] prefabs)
        {
            var field = new GameObject("Sparse deep brown background asteroids").transform;
            var random = new System.Random(8721);
            for (int i = 0; i < 12; i++)
            {
                var rock = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[i % prefabs.Length],field);
                float side = i % 2 == 0 ? -1 : 1;
                rock.transform.position = new Vector3(side * (29 + (float)random.NextDouble() * 68),
                    -35 + (float)random.NextDouble() * 70,60 + i * 13);
                rock.transform.rotation = Quaternion.Euler(i * 37,i * 71,i * 29);
                rock.transform.localScale = Vector3.one * (4 + (float)random.NextDouble() * 8);
                foreach (var renderer in rock.GetComponentsInChildren<MeshRenderer>())
                {
                    var source = renderer.sharedMaterials;
                    for (int material = 0; material < source.Length; material++)
                    {
                        string path = Generated + "/Background Brown " + (i % prefabs.Length) + "-" + material + ".mat";
                        var brown = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (!brown)
                        {
                            brown = new Material(source[material]);
                            AssetDatabase.CreateAsset(brown,path);
                        }
                        if (brown.HasProperty("_AlbedoColor")) brown.SetColor("_AlbedoColor",new Color(.32f,.16f,.075f));
                        if (brown.HasProperty("_BaseColor")) brown.SetColor("_BaseColor",new Color(.32f,.16f,.075f));
                        EditorUtility.SetDirty(brown);
                        source[material] = brown;
                    }
                    renderer.sharedMaterials = source;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
            }
        }

        static void AddCabinColliders(Transform parent,Transform pilot,Transform navigator)
        {
            Box(parent,"Deck",new(0,-.16f,-1.72f),new(5.6f,.3f,10.1f));
            Box(parent,"Port wall",new(-2.54f,1.1f,-1.7f),new(.24f,2.5f,10.1f));
            Box(parent,"Starboard wall",new(2.54f,1.1f,-1.7f),new(.24f,2.5f,10.1f));
            Box(parent,"Forward bulkhead",new(0,1.1f,3.05f),new(5.1f,2.5f,.24f));
            Box(parent,"Aft wall",new(0,1.1f,-6.28f),new(5.1f,2.5f,.24f));
            Box(parent,"Cabin ceiling",new(0,2.45f,-1.7f),new(5.1f,.2f,10.1f));
            Box(parent,"Bulkhead port",new(-1.89f,1,-3.9f),new(1.1f,2,.24f));
            Box(parent,"Bulkhead starboard",new(1.89f,1,-3.9f),new(1.1f,2,.24f));
            Box(parent,"Tactical chair",new(0,.52f,-1.56f),new(.96f,1.05f,.92f));
            Box(parent,"Pilot chair",pilot.localPosition + new Vector3(0,0,-.14f),new(.76f,1.1f,.9f));
            Box(parent,"Navigator chair",navigator.localPosition + new Vector3(0,0,-.14f),new(.76f,1.1f,.9f));
            Box(parent,"Pilot chair back",pilot.localPosition + new Vector3(0,.45f,-.48f),new(.76f,.9f,.16f));
            Box(parent,"Navigator chair back",navigator.localPosition + new Vector3(0,.45f,-.48f),new(.76f,.9f,.16f));
            foreach (float x in new[] {-1.83f,1.83f})
            {
                var lintel = Box(parent,"Sprout service passage",new(x,.98f,-3.9f),new(1.1f,.4f,.62f));
                lintel.transform.localPosition += Vector3.forward*.35f;
                var shortcut = Box(parent,"Low service passage",new(x,.93f,.7f),new(1.05f,.55f,.53f));
                var cover = Part(PrimitiveType.Cube,shortcut.transform,"Service cover",Vector3.zero,Vector3.one,Material("Service",new(.14f,.31f,.39f)));
                cover.transform.localScale = shortcut.size;
                cover.layer = 8;
            }
        }

        static BoxCollider Box(Transform parent,string name,Vector3 p,Vector3 size)
        {
            var obj = new GameObject(name) { layer = 8 };
            obj.transform.SetParent(parent,false); obj.transform.localPosition = p;
            var box = obj.AddComponent<BoxCollider>(); box.size = size;
            return box;
        }

        static Material Material(string name,Color color)
        {
            string path = Generated+"/"+name+".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material,path);
            }
            material.color = color;
            material.SetFloat("_Smoothness",.28f);
            return material;
        }

        static GameObject Crew(int role)
        {
            string name = DriftwakeGame.Roles[role];
            Color color = DriftwakeGame.RoleColors[role];
            var root = new GameObject(name);
            var slot = new GameObject("ModelSlot").transform;
            slot.SetParent(root.transform,false);
            string[] models = { "raccony", "jackety", "baldy", "woody" };
            var model = Model(models[role]);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model,slot);
            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("Character has no renderers: " + name);
            if (role == 3) ApplyWoodyTextures(renderers);
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            float height = role == 3 ? .56f : 1.16f;
            float scale = height / Mathf.Max(.01f,bounds.size.y);
            slot.localScale = Vector3.one * scale;
            slot.localPosition = new Vector3(-bounds.center.x,-bounds.min.y,-bounds.center.z) * scale;
            root.AddComponent<CrewMotion>().shootingCharacter = role == 2;
            var tag = new GameObject("Name tag").AddComponent<TextMesh>();
            tag.transform.SetParent(root.transform,false); tag.transform.localPosition = new Vector3(0,height*1.12f,.15f);
            tag.transform.localRotation = Quaternion.Euler(0,180,0);
            tag.text = name; tag.color = color; tag.fontSize = 38; tag.characterSize = .037f;
            tag.anchor = TextAnchor.MiddleCenter; tag.alignment = TextAlignment.Center;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root,Generated+"/"+name+".prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        static void ApplyWoodyTextures(Renderer[] renderers)
        {
            Material CreateWoodyMaterial(string name, string textureName, float smoothness)
            {
                string path = Generated + "/" + name + ".mat";
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + textureName + ".png");
                if (!texture) throw new InvalidOperationException("Missing Woody texture: " + textureName);
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material)
                {
                    material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(material, path);
                }
                material.SetTexture("_BaseMap", texture);
                material.SetColor("_BaseColor", Color.white);
                material.SetFloat("_Smoothness", smoothness);
                material.SetFloat("_Metallic", 0);
                material.SetFloat("_Cull", 0);
                EditorUtility.SetDirty(material);
                return material;
            }

            var bark = CreateWoodyMaterial("Woody Bark", "WoodyBark", .22f);
            var rings = CreateWoodyMaterial("Woody Rings", "WoodyRings", .25f);
            var leaves = CreateWoodyMaterial("Woody Leaves", "WoodyLeaves", .32f);
            int assigned = 0;
            foreach (var renderer in renderers)
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (!materials[i]) continue;
                    string name = materials[i].name;
                    if (name.Contains("TreeBark")) { materials[i] = bark; assigned++; }
                    else if (name.Contains("TreeRings")) { materials[i] = rings; assigned++; }
                    else if (name.Contains("TreeLeaf")) { materials[i] = leaves; assigned++; }
                }
                renderer.sharedMaterials = materials;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            if (assigned == 0) throw new InvalidOperationException("Woody material slots were not found.");
        }

        static GameObject Part(PrimitiveType type,Transform parent,string name,Vector3 p,Vector3 size,Material material)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = name; obj.transform.SetParent(parent,false);
            obj.transform.localPosition = p; obj.transform.localScale = size;
            obj.GetComponent<MeshRenderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
            return obj;
        }

        static void AddStars(Material effect)
        {
            var random = new System.Random(731);
            const int starCount = 48;
            var vertices = new Vector3[starCount*3]; var indices = new int[starCount*3];
            for (int i = 0; i < starCount; i++)
            {
                float y = 2*(float)random.NextDouble()-1;
                float angle = 6.28318f*(float)random.NextDouble();
                float r = Mathf.Sqrt(1-y*y);
                Vector3 p = new Vector3(r*Mathf.Cos(angle),y,r*Mathf.Sin(angle)) * 194;
                Vector3 x = Vector3.Cross(p.normalized,Vector3.up).normalized * (.07f+(float)random.NextDouble()*.27f);
                Vector3 up = Vector3.Cross(p.normalized,x);
                int start = i*3;
                vertices[start] = p - x - up; vertices[start+1] = p + x - up; vertices[start+2] = p + up;
                indices[start] = start; indices[start+1] = start+2; indices[start+2] = start+1;
            }
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Generated+"/Stars.asset");
            if (!mesh) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh,Generated+"/Stars.asset"); }
            mesh.vertices = vertices; mesh.triangles = indices; mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            var material = Material("Stars",new(.67f,.78f,1));
            material.EnableKeyword("_EMISSION"); material.SetColor("_EmissionColor",new Color(.47f,.61f,.91f));
            var stars = new GameObject("Star field");
            stars.AddComponent<MeshFilter>().sharedMesh = mesh;
            stars.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}









