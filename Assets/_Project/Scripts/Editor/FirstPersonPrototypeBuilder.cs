using System;
using System.IO;
using System.Linq;
using GlistPrison.Interactions;
using GlistPrison.Networking;
using GlistPrison.Player;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GlistPrison.Editor
{
    public static class FirstPersonPrototypeBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/PrisonPrototype.unity";
        public const string OnlinePrefabPath = "Assets/_Project/Prefabs/NetworkPrisoner.prefab";
        private const string OfflinePrefabPath = "Assets/_Project/Prefabs/OfflinePrisoner.prefab";
        private const string MaterialFolder = "Assets/_Project/Art/PrototypeMaterials";
        private static Material cream, green, dark, orange, skin, white, black, yellow, blue;

        [MenuItem("Glist Prison/Create First Person Prototype")]
        public static void Create()
        {
            if (File.Exists(ScenePath))
            {
                Debug.Log("Prototype already exists; existing scene was preserved.");
                return;
            }
            if (!Application.isBatchMode && string.IsNullOrEmpty(SceneManager.GetActiveScene().path))
                throw new InvalidOperationException("Save the current untitled scene before generating another scene.");
            Directory.CreateDirectory(MaterialFolder);
            Directory.CreateDirectory("Assets/_Project/Prefabs");
            AssetDatabase.Refresh();
            cream = Material("Warm Concrete", new Color(0.82f, 0.79f, 0.67f));
            green = Material("Institution Green", new Color(0.27f, 0.48f, 0.43f));
            dark = Material("Ink Metal", new Color(0.13f, 0.19f, 0.23f));
            orange = Material("Prison Orange", new Color(1f, 0.35f, 0.07f));
            skin = Material("Pistachio Skin", new Color(0.65f, 0.8f, 0.59f));
            white = Material("Eye White", new Color(0.97f, 0.95f, 0.82f));
            black = Material("Pupils", new Color(0.025f, 0.035f, 0.045f));
            yellow = Material("Safety Yellow", new Color(1f, 0.73f, 0.13f));
            blue = Material("Emergency Blue", new Color(0.14f, 0.57f, 0.81f));
            var online = MakePlayer(true);
            var offline = MakePlayer(false);

            var previousScene = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                Application.isBatchMode ? NewSceneMode.Single : NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.48f, 0.53f, 0.59f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.47f, 0.57f, 0.57f);
            RenderSettings.fogStartDistance = 15;
            RenderSettings.fogEndDistance = 45;

            var architecture = new GameObject("Prison Block — Greybox").transform;
            Box("Floor", architecture, new Vector3(0, -0.125f, 0), new Vector3(12, 0.25f, 24), green);
            Box("Ceiling", architecture, new Vector3(0, 3.9f, 0), new Vector3(12, 0.2f, 24), cream);
            foreach (int side in new[] { -1, 1 })
            {
                Wall(architecture, new Vector3(side * 6, 0, 0), new Vector3(0.25f, 1, 24));
                Box("Corridor Safety Stripe", architecture, new Vector3(side * 2.13f, 0.006f, 0),
                    new Vector3(0.08f, 0.01f, 23), yellow, false);
                for (int i = 0; i < 4; i++)
                    Wall(architecture, new Vector3(side * 4.15f, 0, -8 + i * 6), new Vector3(3.7f, 1, 0.2f));
                for (int i = 0; i < 3; i++) Cell(architecture, side, -5 + i * 6, i + (side < 0 ? 1 : 4));
            }
            Wall(architecture, new Vector3(0, 0, -12), new Vector3(12, 1, 0.25f));
            Wall(architecture, new Vector3(0, 0, 12), new Vector3(12, 1, 0.25f));
            Box("Welcome Sign", architecture, new Vector3(0, 2.8f, 11.8f), new Vector3(4, 1.05f, 0.1f), dark, false);
            Label("GLIST PRISON\nPLEASE PANIC QUIETLY", architecture, new Vector3(0, 2.8f, 11.73f), 0.075f);
            for (int i = 0; i < 4; i++)
            {
                float z = -9 + i * 6;
                Box("Ceiling Lamp", architecture, new Vector3(0, 3.7f, z), new Vector3(1.7f, 0.07f, 0.32f), yellow, false);
                var lamp = new GameObject("Warm Ceiling Light");
                lamp.transform.SetParent(architecture);
                lamp.transform.position = new Vector3(0, 3.35f, z);
                var light = lamp.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 9;
                light.intensity = 4;
                light.color = new Color(1, 0.88f, 0.67f);
                light.shadows = LightShadows.None;
                lamp.AddComponent<UniversalAdditionalLightData>();
            }
            CreateDuck();

            var networkRoot = new GameObject("Network Session");
            var transport = networkRoot.AddComponent<UnityTransport>();
            var manager = networkRoot.AddComponent<NetworkManager>();
            manager.NetworkConfig ??= new NetworkConfig();
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.ConnectionApproval = true;
            manager.NetworkConfig.PlayerPrefab = online;
            manager.NetworkConfig.TickRate = 30;
            manager.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = online });
            networkRoot.AddComponent<NetworkSession>();

            var local = (GameObject)PrefabUtility.InstantiatePrefab(offline, scene);
            local.name = "Offline First Person Preview";
            local.transform.position = new Vector3(0, 0.1f, -9);
            var entry = new GameObject("Prototype Entry").AddComponent<PrototypeEntry>();
            SetObject(entry, "offlinePlayer", local.GetComponent<FirstPersonController>());
            EditorSceneManager.SaveScene(scene, ScenePath);
            PlayerSettings.bundleVersion = "0.2.0";
            ProjectSetup.SetBuildScenes();
            // NGO derives identifiers from saved asset GUIDs and scene build indices.
            // New objects need validation after both are available.
            foreach (var obj in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<NetworkObject>(true)))
                obj.SendMessage("OnValidate", SendMessageOptions.DontRequireReceiver);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            if (!Application.isBatchMode)
            {
                if (previousScene.IsValid() && previousScene.isLoaded) SceneManager.SetActiveScene(previousScene);
                EditorSceneManager.CloseScene(scene, true);
            }
            Debug.Log("GLIST_FIRST_PERSON_PROTOTYPE_CREATED");
            Validate();
        }

        [MenuItem("Glist Prison/Validate First Person Prototype")]
        public static void Validate()
        {
            var existing = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !existing.IsValid() || !existing.isLoaded;
            var scene = opened ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive) : existing;
            try
            {
                var roots = scene.GetRootGameObjects();
                var session = roots.SelectMany(r => r.GetComponentsInChildren<NetworkSession>(true)).Single();
                var manager = session.GetComponent<NetworkManager>();
                if (manager.NetworkConfig.PlayerPrefab == null ||
                    manager.NetworkConfig.PlayerPrefab.GetComponent<OwnerNetworkTransform>() == null)
                    throw new BuildFailedException("Network player prefab is not configured.");
                var prefabObject = new SerializedObject(manager.NetworkConfig.PlayerPrefab.GetComponent<NetworkObject>());
                if (prefabObject.FindProperty("GlobalObjectIdHash").uintValue == 0)
                    throw new BuildFailedException("Network player prefab has no stable network identifier.");
                foreach (var obj in roots.SelectMany(r => r.GetComponentsInChildren<NetworkObject>(true)))
                {
                    var serialized = new SerializedObject(obj);
                    if (serialized.FindProperty("GlobalObjectIdHash").uintValue == 0 ||
                        !serialized.FindProperty("m_InScenePlaced").boolValue)
                        throw new BuildFailedException("Scene network identifier is not initialized: " + obj.name);
                }
                if (roots.SelectMany(r => r.GetComponentsInChildren<PrisonDoor>()).Count() != 6 ||
                    roots.SelectMany(r => r.GetComponentsInChildren<EmergencyDuck>()).Count() != 1)
                    throw new BuildFailedException("Prototype interactions are missing.");
                Debug.Log("GLIST_FIRST_PERSON_PROTOTYPE_VALIDATED");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        private static Material Material(string name, Color color)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var asset = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (asset != null) return asset;
            asset = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            asset.SetColor("_BaseColor", color);
            asset.SetFloat("_Smoothness", 0.12f);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static Transform Pivot(string name, Transform parent, Vector3 position)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            return obj.transform;
        }

        private static GameObject Shape(PrimitiveType shape, string name, Transform parent, Vector3 position,
            Vector3 scale, Material material, bool collision)
        {
            var obj = GameObject.CreatePrimitive(shape);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = scale;
            obj.GetComponent<Renderer>().sharedMaterial = material;
            if (!collision) UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
            return obj;
        }

        private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material material,
            bool collision = true) => Shape(PrimitiveType.Cube, name, parent, position, size, material, collision);
        private static GameObject Ball(string name, Transform parent, Vector3 position, Vector3 size, Material material)
            => Shape(PrimitiveType.Sphere, name, parent, position, size, material, false);

        private static void Wall(Transform parent, Vector3 position, Vector3 dimensions)
        {
            Box("Green Wainscot", parent, position + Vector3.up * 0.65f,
                new Vector3(dimensions.x, 1.3f, dimensions.z), green);
            Box("Cream Wall", parent, position + Vector3.up * 2.55f,
                new Vector3(dimensions.x, 2.5f, dimensions.z), cream);
        }

        private static void Label(string text, Transform parent, Vector3 position, float size, float yaw = 0)
        {
            var root = Pivot("Sign — " + text.Replace('\n', ' '), parent, position);
            root.localRotation = Quaternion.Euler(0, yaw, 0);
            var label = root.gameObject.AddComponent<TextMesh>();
            label.text = text;
            label.fontSize = 64;
            label.characterSize = size;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = Color.white;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            root.GetComponent<Renderer>().sharedMaterial = WorldTextMaterial();
            root.gameObject.AddComponent<WorldSign>();
        }

        public static Material WorldTextMaterial()
        {
            const string path = MaterialFolder + "/World Signs.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("GlistPrison/WorldText"));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void Cell(Transform parent, int side, float z, int number)
        {
            float x = side * 2.3f;
            foreach (int segment in new[] { -1, 1 })
                for (int i = 0; i < 5; i++)
                    Box("Cell Bars", parent, new Vector3(x, 1.4f, z + segment * (1 + i * 0.44f)),
                        new Vector3(0.1f, 2.8f, 0.08f), dark);
            Box("Cell Header", parent, new Vector3(x, 3.2f, z), new Vector3(0.18f, 1.1f, 5.8f), green);

            var hinge = Pivot("Cell " + number + " Door", null, new Vector3(x, 0, z - 0.8f));
            hinge.gameObject.AddComponent<NetworkObject>();
            var door = hinge.gameObject.AddComponent<PrisonDoor>();
            var angle = new SerializedObject(door);
            angle.FindProperty("openAngle").floatValue = side * 100;
            angle.ApplyModifiedPropertiesWithoutUndo();
            var collider = hinge.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(0, 1.4f, 0.8f);
            collider.size = new Vector3(0.16f, 2.8f, 1.6f);
            for (int i = 0; i < 5; i++)
                Box("Door Bars", hinge, new Vector3(0, 1.4f, 0.12f + i * 0.34f), new Vector3(0.1f, 2.8f, 0.08f), dark, false);
            foreach (float height in new[] { 0.15f, 1.3f, 2.7f })
                Box("Door Brace", hinge, new Vector3(0, height, 0.8f), new Vector3(0.14f, 0.1f, 1.6f), dark, false);
            Ball("Oversized Handle", hinge, new Vector3(-side * 0.18f, 1.25f, 1.35f), Vector3.one * 0.22f, yellow);

            float bedX = side * 5.1f;
            foreach (float height in new[] { 0.55f, 1.65f })
            {
                Box("Bunk Frame", parent, new Vector3(bedX, height, z + 0.7f), new Vector3(1.3f, 0.14f, 2.3f), dark);
                Box("Mattress", parent, new Vector3(bedX, height + 0.13f, z + 0.7f), new Vector3(1.2f, 0.16f, 2.15f), blue);
                Box("Pillow", parent, new Vector3(bedX, height + 0.25f, z + 1.35f), new Vector3(0.8f, 0.15f, 0.45f), white, false);
            }
            foreach (int end in new[] { -1, 1 })
                Box("Bunk Post", parent, new Vector3(bedX, 0.95f, z + 0.7f + end * 1.06f),
                    new Vector3(1.35f, 1.9f, 0.09f), dark);
            Box("Cell Plaque", parent, new Vector3(x - side * 0.11f, 3.2f, z), new Vector3(0.04f, 0.45f, 1.3f), dark, false);
            Label("CELL " + number.ToString("00"), parent, new Vector3(x - side * 0.15f, 3.2f, z), 0.075f, side * 90);
        }

        private static void CreateDuck()
        {
            var root = Pivot("Emergency Duck — E to Squeak", null, new Vector3(0, 0, 1));
            root.gameObject.AddComponent<NetworkObject>();
            var duck = root.gameObject.AddComponent<EmergencyDuck>();
            var collider = root.gameObject.AddComponent<BoxCollider>();
            collider.center = Vector3.up * 0.95f;
            collider.size = new Vector3(1, 1.9f, 1);
            Box("Pedestal", root, Vector3.up * 0.45f, new Vector3(0.9f, 0.9f, 0.9f), dark, false);
            var body = Pivot("Squeaky Duck", root, Vector3.up * 1.15f);
            Ball("Body", body, Vector3.zero, new Vector3(0.7f, 0.55f, 0.8f), yellow);
            Ball("Head", body, new Vector3(0, 0.35f, -0.2f), Vector3.one * 0.45f, yellow);
            Box("Beak", body, new Vector3(0, 0.3f, -0.46f), new Vector3(0.32f, 0.11f, 0.3f), orange, false);
            foreach (int side in new[] { -1, 1 })
            {
                Ball("Eye", body, new Vector3(side * 0.14f, 0.44f, -0.36f), Vector3.one * 0.14f, white);
                Ball("Pupil", body, new Vector3(side * 0.14f, 0.44f, -0.425f), Vector3.one * 0.065f, black);
            }
            Label("EMERGENCY DUCK", root, new Vector3(0, 0.65f, -0.46f), 0.045f);
            SetObject(duck, "duck", body);
        }

        private static GameObject MakePlayer(bool networked)
        {
            var root = new GameObject(networked ? "Network Prisoner" : "Offline Prisoner");
            var motor = root.AddComponent<CharacterController>();
            motor.height = 1.85f;
            motor.center = Vector3.up * 0.925f;
            motor.radius = 0.3f;
            motor.stepOffset = 0.25f;
            motor.skinWidth = 0.03f;
            var controller = root.AddComponent<FirstPersonController>();
            var view = Pivot("First Person Camera", root.transform, Vector3.up * 1.62f);
            var camera = view.gameObject.AddComponent<Camera>();
            camera.fieldOfView = 80;
            camera.nearClipPlane = 0.04f;
            camera.farClipPlane = 80;
            camera.enabled = false;
            view.gameObject.AddComponent<AudioListener>().enabled = false;
            var cameraData = view.gameObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.TemporalAntiAliasing;
            var hands = Pivot("First Person Hands", view, Vector3.zero);
            foreach (int side in new[] { -1, 1 })
            {
                Box("Sleeve", hands, new Vector3(side * 0.28f, -0.34f, 0.42f), new Vector3(0.17f, 0.2f, 0.42f), orange, false);
                Ball("Mitten", hands, new Vector3(side * 0.28f, -0.3f, 0.64f), new Vector3(0.17f, 0.15f, 0.19f), skin);
            }
            hands.gameObject.SetActive(false);
            var model = Pivot("Comical Prisoner", root.transform, Vector3.zero);
            var animation = model.gameObject.AddComponent<ComicalPrisoner>();
            Box("Oversized Jumpsuit", model, new Vector3(0, 1.05f, 0), new Vector3(0.65f, 0.68f, 0.37f), orange, false);
            Box("Chest Patch", model, new Vector3(0.13f, 1.18f, 0.195f), new Vector3(0.2f, 0.11f, 0.02f), cream, false);
            var head = Pivot("Big Head", model, new Vector3(0, 1.6f, 0));
            Ball("Head", head, Vector3.zero, new Vector3(0.6f, 0.63f, 0.55f), skin);
            Box("Crooked Mouth", head, new Vector3(0.025f, -0.13f, 0.263f), new Vector3(0.2f, 0.035f, 0.025f), dark, false);
            Ball("Big Nose", head, new Vector3(0, 0, 0.3f), new Vector3(0.16f, 0.17f, 0.2f), skin);
            foreach (int side in new[] { -1, 1 })
            {
                float eyeHeight = side < 0 ? 0.09f : 0.13f;
                Ball("Bulging Eye", head, new Vector3(side * 0.17f, eyeHeight, 0.245f), Vector3.one * 0.22f, white);
                Ball("Tiny Pupil", head, new Vector3(side * 0.17f, eyeHeight, 0.345f), Vector3.one * 0.085f, black);
                var brow = Box("Suspicious Eyebrow", head, new Vector3(side * 0.17f, eyeHeight + 0.13f, 0.27f),
                    new Vector3(0.22f, 0.05f, 0.05f), dark, false);
                brow.transform.localRotation = Quaternion.Euler(0, 0, side * 17);
                var arm = Pivot(side < 0 ? "Left Arm" : "Right Arm", model, new Vector3(side * 0.41f, 1.3f, 0));
                Box("Sleeve", arm, new Vector3(0, -0.22f, 0), new Vector3(0.2f, 0.5f, 0.23f), orange, false);
                Ball("Hand", arm, new Vector3(0, -0.5f, 0), new Vector3(0.2f, 0.24f, 0.22f), skin);
                var leg = Pivot(side < 0 ? "Left Leg" : "Right Leg", model, new Vector3(side * 0.2f, 0.72f, 0));
                Box("Trouser", leg, new Vector3(0, -0.23f, 0), new Vector3(0.23f, 0.5f, 0.25f), orange, false);
                Box("Oversized Shoe", leg, new Vector3(0, -0.59f, 0.1f), new Vector3(0.28f, 0.2f, 0.43f), dark, false);
                SetObject(animation, side < 0 ? "leftArm" : "rightArm", arm);
                SetObject(animation, side < 0 ? "leftLeg" : "rightLeg", leg);
            }
            SetObject(animation, "head", head);
            SetObject(controller, "viewCamera", camera);
            SetObject(controller, "hands", hands);
            SetObject(controller, "worldModel", model.gameObject);
            if (networked)
            {
                root.AddComponent<NetworkObject>();
                var sync = root.AddComponent<OwnerNetworkTransform>();
                sync.SyncRotAngleX = sync.SyncRotAngleZ = false;
                sync.SyncScaleX = sync.SyncScaleY = sync.SyncScaleZ = false;
                sync.Interpolate = true;
                root.AddComponent<NetworkPlayer>();
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, networked ? OnlinePrefabPath : OfflinePrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            if (networked)
            {
                prefab.GetComponent<NetworkObject>().SendMessage("OnValidate", SendMessageOptions.DontRequireReceiver);
                AssetDatabase.SaveAssets();
            }
            return prefab;
        }

        private static void SetObject(UnityEngine.Object target, string property, UnityEngine.Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(property).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
