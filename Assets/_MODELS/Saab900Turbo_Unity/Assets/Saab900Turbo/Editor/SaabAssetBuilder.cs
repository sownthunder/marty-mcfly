using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Saab900Turbo.Editor
{
    internal sealed class SaabModelImport : AssetPostprocessor
    {
        internal const string ModelPath = "Assets/Saab900Turbo/Models/Saab900Turbo.fbx";

        private void OnPreprocessModel()
        {
            if (assetPath != ModelPath)
                return;
            var importer = (ModelImporter)assetImporter;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.preserveHierarchy = true;
            importer.isReadable = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        }
    }

    internal static class SaabAssetBuilder
    {
        private const string Folder = "Assets/Saab900Turbo";
        private const string PrefabPath = Folder + "/Saab900Turbo.prefab";
        private const string ScenePath = Folder + "/SaabShowroom.unity";
        private const string MaterialFolder = Folder + "/Materials";

        [Serializable]
        private sealed class MaterialDefinition
        {
            public string name;
            public float r, g, b, a, metallic, roughness;
        }

        [Serializable]
        private sealed class Palette
        {
            public MaterialDefinition[] entries;
        }

        [InitializeOnLoadMethod]
        private static void Initialize()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode ||
                    !File.Exists("ProjectSettings/Saab900TurboDemo.txt") ||
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
                    return;

                try
                {
                    BuildAssets();
                    Scene scene = SceneManager.GetActiveScene();
                    if (scene.IsValid() && string.IsNullOrEmpty(scene.path) && !scene.isDirty)
                        EditorSceneManager.OpenScene(ScenePath);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            };
        }

        [MenuItem("Tools/Saab 900 Turbo/Build Prefab and Open Showroom")]
        private static void BuildAndOpen()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            BuildAssets();
            EditorSceneManager.OpenScene(ScenePath);
        }

        private static void BuildAssets()
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(SaabModelImport.ModelPath);
            if (!model)
                throw new InvalidOperationException("Saab900Turbo.fbx could not be loaded. Check that the model is in Assets/Saab900Turbo/Models.");

            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder(Folder, "Materials");

            TextAsset paletteFile = AssetDatabase.LoadAssetAtPath<TextAsset>(Folder + "/Models/SaabMaterials.json");
            if (!paletteFile)
                throw new InvalidOperationException("SaabMaterials.json could not be loaded from the Models folder.");
            Palette palette = JsonUtility.FromJson<Palette>(paletteFile.text);
            foreach (MaterialDefinition definition in palette.entries)
                MakeMaterial(definition);

            Scene previous = SceneManager.GetActiveScene();
            Scene level = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(level);
                GameObject vehicle = CreatePrefab(model, palette);
                CreateShowroom(vehicle);
                if (!EditorSceneManager.SaveScene(level, ScenePath))
                    throw new IOException("The Saab showroom could not be saved.");
            }
            finally
            {
                if (previous.IsValid())
                    SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(level, true);
            }

            var scenes = EditorBuildSettings.scenes;
            if (File.Exists("ProjectSettings/Saab900TurboDemo.txt") &&
                scenes.All(s => s.path != ScenePath))
            {
                EditorBuildSettings.scenes = scenes.Concat(new[] { new EditorBuildSettingsScene(ScenePath, true) }).ToArray();
            }

            AssetDatabase.SaveAssets();
        }

        private static GameObject CreatePrefab(GameObject model, Palette palette)
        {
            GameObject vehicle = new GameObject("Saab 900 Turbo");
            GameObject imported = (GameObject)PrefabUtility.InstantiatePrefab(model);
            imported.transform.SetParent(vehicle.transform, false);
            PrefabUtility.UnpackPrefabInstance(imported, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            Transform driver = Find(imported, "Driver_Door_Hinge");
            Transform passenger = Find(imported, "Passenger_Door_Hinge");
            Transform hatch = Find(imported, "Rear_Hatch_Hinge");
            Vector3 doorMidpoint = (driver.position + passenger.position) * .5f;
            Vector3 forward = Vector3.ProjectOnPlane(doorMidpoint - hatch.position, Vector3.up).normalized;
            if (forward.sqrMagnitude < .5f)
                throw new InvalidOperationException("Could not determine the vehicle forward axis from the hinge positions.");

            // Normalize FBX axis conventions and units at the assembly root.
            imported.transform.rotation = Quaternion.FromToRotation(forward, Vector3.forward) * imported.transform.rotation;
            float units = Vector3.Distance(driver.position, passenger.position) / 1.648f;
            if (units < .00001f)
                throw new InvalidOperationException("Door hinge positions overlap.");
            imported.transform.localScale /= units;
            forward = Vector3.forward;
            Vector3 left = Vector3.ProjectOnPlane(driver.position - passenger.position, Vector3.up).normalized;

            foreach (MeshRenderer renderer in imported.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] old = renderer.sharedMaterials;
                for (int i = 0; i < old.Length; ++i)
                {
                    string key = old[i] ? Clean(old[i].name) : "";
                    MaterialDefinition definition = palette.entries.FirstOrDefault(m => Clean(m.name) == key)
                        ?? palette.entries.FirstOrDefault(m => Clean(renderer.name).EndsWith(Clean(m.name), StringComparison.Ordinal));
                    if (definition != null)
                        old[i] = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(definition.name));
                }
                renderer.sharedMaterials = old;
            }

            AddDoor(driver, "driver door", left, forward, 67f);
            AddDoor(passenger, "passenger door", -left, forward, 67f);
            Vector3 rear = -forward;
            Vector3 hatchAxis = Vector3.Cross(rear, Vector3.up).normalized;
            hatch.gameObject.AddComponent<SaabDoor>().Configure("rear hatch", hatchAxis, 70f, 101f);
            AddCollider(hatch, "Hatch release", hatch.position + rear * 1.13f - Vector3.up * .58f,
                Quaternion.LookRotation(forward), new Vector3(1.34f, .15f, .20f));
            Quaternion hatchPlane = Quaternion.LookRotation(forward + Vector3.up * .53f);
            AddCollider(hatch, "Liftback glass and deck", hatch.position + rear * .56f - Vector3.up * .30f,
                hatchPlane, new Vector3(1.30f, .065f, 1.18f));

            GameObject asset = PrefabUtility.SaveAsPrefabAsset(vehicle, PrefabPath);
            UnityEngine.Object.DestroyImmediate(vehicle);
            if (!asset)
                throw new IOException("The Saab prefab could not be saved.");
            return (GameObject)PrefabUtility.InstantiatePrefab(asset);
        }

        private static string Clean(string value) =>
            new string(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

        private static Transform Find(GameObject root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name)
                ?? throw new InvalidOperationException("FBX hinge was not found: " + name);

        private static void AddDoor(Transform hinge, string label, Vector3 exterior, Vector3 forward, float angle)
        {
            float sign = Mathf.Sign(Vector3.Dot(Vector3.Cross(Vector3.up, -forward), exterior));
            hinge.gameObject.AddComponent<SaabDoor>().Configure(label, Vector3.up * sign, angle, 135f);
            Quaternion align = Quaternion.LookRotation(forward, Vector3.up);
            AddCollider(hinge, "Door skin interaction", hinge.position - forward * .723f - Vector3.up * .129f
                - exterior * .026f, align, new Vector3(.144f, .730f, 1.430f));
            AddCollider(hinge, "Door window interaction", hinge.position - forward * .887f + Vector3.up * .421f
                - exterior * .075f, align, new Vector3(.143f, .375f, .995f));
        }

        private static void AddCollider(Transform hinge, string label, Vector3 position, Quaternion rotation, Vector3 size)
        {
            GameObject hit = new GameObject(label);
            hit.transform.SetPositionAndRotation(position, rotation);
            hit.transform.SetParent(hinge, true);
            BoxCollider collider = hit.AddComponent<BoxCollider>();
            collider.size = size;
            collider.isTrigger = true;
        }

        private static string MaterialPath(string name) => MaterialFolder + "/" + name + ".mat";

        private static Shader FindLitShader()
        {
            var pipeline = GraphicsSettings.currentRenderPipeline;
            if (pipeline)
            {
                string name = pipeline.GetType().Name;
                if (name.Contains("Universal"))
                    return Shader.Find("Universal Render Pipeline/Lit");
                if (name.Contains("HDRender"))
                    return Shader.Find("HDRP/Lit");
            }
            return Shader.Find("Standard");
        }

        private static void MakeMaterial(MaterialDefinition definition)
        {
            string path = MaterialPath(definition.name);
            Shader shader = FindLitShader();
            if (!shader)
                throw new InvalidOperationException("The lit shader for this render pipeline could not be loaded.");

            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader) { name = definition.name };
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
            }

            Color color = new Color(definition.r, definition.g, definition.b, definition.a).gamma;
            color.a = definition.a;
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", definition.metallic);
            if (material.HasProperty("_Glossiness"))
                material.SetFloat("_Glossiness", 1f - definition.roughness);
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", 1f - definition.roughness);

            if (definition.a < 1f)
            {
                if (material.HasProperty("_Mode")) material.SetFloat("_Mode", 3f);
                if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
                if (material.HasProperty("_SurfaceType")) material.SetFloat("_SurfaceType", 1f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.SetInt("_SrcBlend", (int)BlendMode.One);
                material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                if (material.HasProperty("_SrcBlendAlpha")) material.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
                if (material.HasProperty("_DstBlendAlpha")) material.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0);
                material.DisableKeyword("_ALPHATEST_ON");
                material.DisableKeyword("_ALPHABLEND_ON");
                material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)RenderQueue.Transparent;
                material.SetShaderPassEnabled("ShadowCaster", false);
            }
            EditorUtility.SetDirty(material);
        }

        private static void CreateShowroom(GameObject vehicle)
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Studio floor";
            ground.transform.localScale = new Vector3(4f, 1f, 4f);
            string floorPath = MaterialFolder + "/Studio Floor.mat";
            Material floor = AssetDatabase.LoadAssetAtPath<Material>(floorPath);
            if (!floor)
            {
                floor = new Material(FindLitShader()) { color = new Color(.28f, .32f, .37f) };
                AssetDatabase.CreateAsset(floor, floorPath);
            }
            ground.GetComponent<Renderer>().sharedMaterial = floor;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.72f, .77f, .84f);
            RenderSettings.ambientEquatorColor = new Color(.44f, .46f, .49f);
            RenderSettings.ambientGroundColor = new Color(.28f, .28f, .29f);

            Light key = Directional("Key light", new Vector3(40f, -35f, 0f), new Color(1f, .95f, .87f), 1.48f);
            key.shadows = LightShadows.Soft;
            Directional("Fill light", new Vector3(24f, 139f, 0f), new Color(.75f, .85f, 1f), .74f);
            RenderSettings.sun = key;

            Transform driver = Find(vehicle, "Driver_Door_Hinge");
            Transform passenger = Find(vehicle, "Passenger_Door_Hinge");
            Transform hatch = Find(vehicle, "Rear_Hatch_Hinge");
            Vector3 forward = Vector3.forward;
            Vector3 left = Vector3.ProjectOnPlane(driver.position - passenger.position, Vector3.up).normalized;
            GameObject cameraObject = new GameObject("Showroom camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(-3.5f, 2.45f, 4.9f);
            cameraObject.transform.LookAt(Vector3.up * .72f);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 49f;
            camera.nearClipPlane = .043f;
            camera.farClipPlane = 70f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.19f, .22f, .27f);
            cameraObject.AddComponent<SaabShowroom>().Configure(vehicle.transform, forward, left,
                new[] { driver.GetComponent<SaabDoor>(), passenger.GetComponent<SaabDoor>(), hatch.GetComponent<SaabDoor>() });
        }

        private static Light Directional(string name, Vector3 angles, Color color, float intensity)
        {
            GameObject obj = new GameObject(name);
            obj.transform.rotation = Quaternion.Euler(angles);
            Light light = obj.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            return light;
        }
    }
}
