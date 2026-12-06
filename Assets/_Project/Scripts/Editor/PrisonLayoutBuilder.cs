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
    public static class PrisonLayoutBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/PrisonLayout.unity";
        public const string ReflectionPath = "Assets/_Project/Art/LayoutBlockout/Layout_Reflection.exr";
        private const float WallHeight = 3.2f;
        private const float WallThickness = 0.28f;
        private static Material wallMaterial, floorMaterial, lampMaterial;

        [MenuItem("Glist Prison/Create Bare Wall Layout")]
        public static void Create()
        {
            if (File.Exists(ScenePath))
            {
                Debug.Log("PrisonLayout already exists; existing scene was preserved.");
                return;
            }
            if (!Application.isBatchMode && string.IsNullOrEmpty(SceneManager.GetActiveScene().path))
                throw new InvalidOperationException("Save the current untitled scene first.");
            Directory.CreateDirectory("Assets/_Project/Art/LayoutBlockout");
            AssetDatabase.Refresh();
            wallMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/LayoutBlockout/Layout_Wall.mat");
            if (wallMaterial == null)
            {
                wallMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Layout_Wall" };
                wallMaterial.SetColor("_BaseColor", new Color(0.5f, 0.49f, 0.46f));
                wallMaterial.SetFloat("_Smoothness", 0.2f);
                AssetDatabase.CreateAsset(wallMaterial, "Assets/_Project/Art/LayoutBlockout/Layout_Wall.mat");
            }
            floorMaterial = AssetDatabase.LoadAssetAtPath<Material>(ConcreteFloorTools.MaterialPath);
            lampMaterial = AssetDatabase.LoadAssetAtPath<Material>(ConcreteFloorTools.DirectoryPath + "/ReflectionLamp_Emissive.mat");
            if (floorMaterial == null || lampMaterial == null)
                throw new BuildFailedException("Prepare the polished concrete assets first.");

            var previousScene = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                Application.isBatchMode ? NewSceneMode.Single : NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.34f, 0.37f, 0.42f);
            RenderSettings.fog = false;
            var level = new GameObject("Prison Layout — Walls Only").transform;
            var floors = Group("Floors", level);
            Box("Floor", floors, new Vector3(0,-0.15f,0), new Vector3(44,0.3f,28), floorMaterial);
            Box("Floor Bathroom Extension", floors, new Vector3(7,-0.15f,16), new Vector3(8,0.3f,4), floorMaterial);
            var shell = Group("Walls — Outer Shell", level);
            // Main block 44 x 28 m, with a bathroom projection at the north side.
            WallX(shell, -14, -22, 22, new Vector2(4,6));
            WallZ(shell, -22, -14, 14);
            WallZ(shell, 22, -14, 14);
            WallX(shell, 14, -22, 3);
            WallX(shell, 14, 11, 22);
            WallZ(shell, 3, 14, 18);
            WallZ(shell, 11, 14, 18);
            WallX(shell, 18, 3, 11);
            AddCeiling(scene);

            // Left wing: lounge, library/office, then opposing cell rows and guard room.
            var lounge = Group("Walls — Lounge", level);
            WallX(lounge, -7, -22, 3);
            WallZ(lounge, 3, -14, -7, new Vector2(-10.6f,-8.6f));
            var library = Group("Walls — Library and Office", level);
            WallX(library, 1, -22, 3);
            WallZ(library, 3, -7, 1, new Vector2(-3.4f,-1.4f));
            var cells = Group("Walls — Cell Block", level);
            WallZ(cells, 3, 1, 10, new Vector2(6,9));
            // Three cells in each row; front walls have open passages, no bars or doors.
            float cellWidth = 16f / 3;
            for (int i = 0; i < 3; i++)
            {
                float minX = -13 + i * cellWidth;
                float maxX = minX + cellWidth;
                float centerX = (minX + maxX) / 2;
                var room = Group("Cell " + (i + 1), cells);
                WallX(room, 9, minX, maxX, new Vector2(centerX - 0.8f, centerX + 0.8f));
                var opposite = Group("Cell " + (i + 4), cells);
                WallX(opposite, 6, minX, maxX, new Vector2(centerX - 0.8f, centerX + 0.8f));
                if (i > 0)
                {
                    WallZ(room, minX, 9, 14);
                    WallZ(opposite, minX, 1, 6);
                }
            }
            WallZ(cells, -13, 9, 14);
            WallZ(cells, -13, 1, 6);
            var guard = Group("Walls — Guard Room", level);
            WallX(guard, 9, -22, -13, new Vector2(-16.8f,-14.8f));
            var holding = Group("Walls — Holding Cell", level);
            WallZ(holding, -18, 1, 9, new Vector2(6.4f,8.2f));

            // Right wing: workshop below, one open kitchen/dining room above.
            var workshop = Group("Walls — Workshop", level);
            WallX(workshop, -1, 7, 22);
            WallZ(workshop, 7, -14, -1, new Vector2(-6.5f,-4.5f));
            var dining = Group("Walls — Kitchen and Dining", level);
            WallZ(dining, 7, -1, 10, new Vector2(3.5f,5.5f));

            var bathroom = Group("Walls — Bathroom", level);
            WallX(bathroom, 10, 3, 11, new Vector2(4.2f,6.2f));
            WallZ(bathroom, 3, 10, 14);
            WallZ(bathroom, 11, 10, 14);
            for (int i = 0; i < 4; i++)
            {
                float start = 10 + i * 2;
                WallZ(bathroom, 8.5f, start, start + 2, new Vector2(start + 0.4f,start + 1.6f), 2.1f);
                if (i > 0) WallX(bathroom, start, 8.5f, 11, height: 2.1f);
            }

            var lighting = Group("Lighting", level);
            Lamp(lighting, new Vector3(5,3.05f,-11));
            Lamp(lighting, new Vector3(5,3.05f,-4));
            Lamp(lighting, new Vector3(5,3.05f,4));
            Lamp(lighting, new Vector3(-5,3.05f,7.5f));
            Lamp(lighting, new Vector3(-17.5f,3.05f,11.5f));
            Lamp(lighting, new Vector3(-10,3.05f,-3));
            Lamp(lighting, new Vector3(-10,3.05f,-10.5f));
            Lamp(lighting, new Vector3(15,3.05f,6));
            Lamp(lighting, new Vector3(15,3.05f,-7));
            Lamp(lighting, new Vector3(6,3.05f,14));
            var skyLight = new GameObject("Soft Ambient Directional Light").AddComponent<Light>();
            skyLight.transform.SetParent(lighting);
            skyLight.transform.rotation = Quaternion.Euler(55,-25,0);
            skyLight.type = LightType.Directional;
            skyLight.color = new Color(0.78f,0.85f,1);
            skyLight.intensity = 0.65f;
            skyLight.shadows = LightShadows.Soft;
            skyLight.gameObject.AddComponent<UniversalAdditionalLightData>();
            RenderSettings.sun = skyLight;

            var networkRoot = new GameObject("Network Session");
            var transport = networkRoot.AddComponent<UnityTransport>();
            var manager = networkRoot.AddComponent<NetworkManager>();
            manager.NetworkConfig ??= new NetworkConfig();
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.ConnectionApproval = true;
            manager.NetworkConfig.TickRate = 30;
            var networkPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FirstPersonPrototypeBuilder.OnlinePrefabPath);
            manager.NetworkConfig.PlayerPrefab = networkPrefab;
            manager.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = networkPrefab });
            var session = networkRoot.AddComponent<NetworkSession>();
            var spawns = Group("Player Spawn Points", networkRoot.transform);
            var spawnPositions = new[] { new Vector3(4.2f,0.1f,-12), new Vector3(5.8f,0.1f,-12),
                new Vector3(4.2f,0.1f,-10.3f), new Vector3(5.8f,0.1f,-10.3f), new Vector3(5,0.1f,-8.6f) };
            var sessionSettings = new SerializedObject(session);
            var spawnArray = sessionSettings.FindProperty("spawnPoints");
            spawnArray.arraySize = spawnPositions.Length;
            for (int i = 0; i < spawnPositions.Length; i++)
            {
                var point = Group("Player " + (i + 1), spawns);
                point.position = spawnPositions[i];
                spawnArray.GetArrayElementAtIndex(i).objectReferenceValue = point;
            }
            sessionSettings.ApplyModifiedPropertiesWithoutUndo();
            var offlinePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/OfflinePrisoner.prefab");
            var player = (GameObject)PrefabUtility.InstantiatePrefab(offlinePrefab, scene);
            player.name = "Offline First Person Preview";
            player.transform.position = new Vector3(5,0.1f,-12);
            var entry = new GameObject("Prototype Entry").AddComponent<PrototypeEntry>();
            var entrySettings = new SerializedObject(entry);
            entrySettings.FindProperty("offlinePlayer").objectReferenceValue = player.GetComponent<FirstPersonController>();
            entrySettings.ApplyModifiedPropertiesWithoutUndo();

            WidenCellCorridorGeometry(scene);
            AddCellBlockExitGeometry(scene);

            var probe = new GameObject("Concrete Floor Reflection Probe").AddComponent<ReflectionProbe>();
            probe.transform.position = new Vector3(0,2,5);
            probe.size = new Vector3(44,7,38);
            probe.resolution = 256;
            probe.hdr = true;
            probe.boxProjection = true;
            probe.blendDistance = 1;
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            EditorSceneManager.SaveScene(scene, ScenePath);
            if (Application.isBatchMode)
            {
                player.SetActive(false);
                probe.mode = ReflectionProbeMode.Baked;
                try
                {
                    if (!Lightmapping.BakeReflectionProbe(probe, ReflectionPath))
                        throw new BuildFailedException("Layout reflection capture failed.");
                }
                finally { player.SetActive(true); }
                AssetDatabase.ImportAsset(ReflectionPath, ImportAssetOptions.ForceSynchronousImport);
                probe.mode = ReflectionProbeMode.Custom;
                probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionPath);
                if (probe.customBakedTexture == null) throw new BuildFailedException("Layout reflection cubemap missing.");
            }
            EditorSceneManager.SaveScene(scene);
            ProjectSetup.SetBuildScenes();
            AssetDatabase.SaveAssets();
            Validate();
            if (!Application.isBatchMode)
            {
                if (previousScene.IsValid() && previousScene.isLoaded) SceneManager.SetActiveScene(previousScene);
                EditorSceneManager.CloseScene(scene, true);
            }
            Debug.Log("GLIST_BARE_LAYOUT_CREATED: walls, open passages, floor and ten lamps.");
        }

        [MenuItem("Glist Prison/Add Ceiling to Layout")]
        public static void ApplyCeiling()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            var scene = Application.isBatchMode
                ? EditorSceneManager.OpenScene(ScenePath) : SceneManager.GetActiveScene();
            if (scene.path != ScenePath) throw new InvalidOperationException("Open PrisonLayout first.");
            bool wasDirty = scene.isDirty;
            AddCeiling(scene);
            RefreshReflections(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) EditorSceneManager.SaveScene(scene);
            Debug.Log("GLIST_CEILING_ADDED: main block and bathroom covered; reflections refreshed.");
        }

        [MenuItem("Glist Prison/Widen Cell Corridor to 9m")]
        public static void ApplyWideCellCorridor()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            var scene = Application.isBatchMode
                ? EditorSceneManager.OpenScene(ScenePath) : SceneManager.GetActiveScene();
            if (scene.path != ScenePath) throw new InvalidOperationException("Open PrisonLayout first.");
            bool wasDirty = scene.isDirty;
            // Work on the loaded scene; never replace it with a generated copy from disk.
            if (!Application.isBatchMode)
            {
                const string backup = "Assets/_Project/Scenes/Archive/PrisonLayout_BeforeWideCorridor.unity";
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                if (!File.Exists(backup)) EditorSceneManager.SaveScene(scene, backup, true);
            }
            AddCeiling(scene);
            WidenCellCorridorGeometry(scene);
            RefreshReflections(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) EditorSceneManager.SaveScene(scene);
            Debug.Log("GLIST_CELL_CORRIDOR_WIDENED: 3m to 9m; upper cells preserved; floor, ceiling and reflections extended.");
        }

        [MenuItem("Glist Prison/Add Cell Block Exit Wall")]
        public static void ApplyCellBlockExit()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            var scene = Application.isBatchMode
                ? EditorSceneManager.OpenScene(ScenePath) : SceneManager.GetActiveScene();
            if (scene.path != ScenePath) throw new InvalidOperationException("Open PrisonLayout first.");
            bool wasDirty = scene.isDirty;
            if (!Application.isBatchMode)
            {
                const string backup = "Assets/_Project/Scenes/Archive/PrisonLayout_BeforeExitWall.unity";
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                if (!File.Exists(backup)) EditorSceneManager.SaveScene(scene, backup, true);
            }
            AddCellBlockExitGeometry(scene);
            RefreshReflections(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) EditorSceneManager.SaveScene(scene);
            Debug.Log("GLIST_CELL_EXIT_ADDED: end wall, 4m open gate passage, left to bathroom and right to main corridor.");
        }

        private static void AddCellBlockExitGeometry(Scene scene)
        {
            var level = scene.GetRootGameObjects().Single(r => r.name == "Prison Layout — Walls Only").transform;
            if (level.Find("Walls — Cell Block Exit") != null) return;
            if (level.Find("Wide Cell Corridor (9 m)") == null)
                throw new InvalidOperationException("Widen the cell corridor first.");
            var exit = Group("Walls — Cell Block Exit", level);
            Undo.RegisterCreatedObjectUndo(exit.gameObject, "Add cell block exit wall");
            wallMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/LayoutBlockout/Layout_Wall.mat");
            // Close the nine-metre end of the cell hall around a centred four-metre
            // opening. Beyond it, the existing four-metre main corridor forms a T:
            // north (left when leaving the cells) to bathrooms, south (right) to entry.
            WallZ(exit, 3, 6, 15, new Vector2(8.5f,12.5f));
        }

        private static void WidenCellCorridorGeometry(Scene scene)
        {
            var level = scene.GetRootGameObjects().Single(r => r.name == "Prison Layout — Walls Only").transform;
            const string markerName = "Wide Cell Corridor (9 m)";
            if (level.Find(markerName) != null) return;
            // Insert six metres between the two rows. Rooms north of the corridor move
            // together; meshes crossing the inserted strip extend to keep the shell closed.
            foreach (var renderer in level.GetComponentsInChildren<MeshRenderer>(true))
            {
                var target = renderer.transform;
                Undo.RecordObject(target, "Widen cell corridor");
                Vector3 position = target.localPosition;
                Vector3 size = target.localScale;
                if (size.z > 0.5f)
                {
                    float min = ExpandCellCorridorZ(position.z - size.z / 2);
                    float max = ExpandCellCorridorZ(position.z + size.z / 2);
                    position.z = (min + max) / 2;
                    size.z = max - min;
                }
                else position.z = ExpandCellCorridorZ(position.z);
                target.localPosition = position;
                target.localScale = size;
            }
            foreach (var light in level.GetComponentsInChildren<Light>(true))
            {
                Undo.RecordObject(light.transform, "Move corridor lighting");
                var position = light.transform.localPosition;
                position.z = ExpandCellCorridorZ(position.z);
                light.transform.localPosition = position;
            }
            var marker = Group(markerName, level);
            Undo.RegisterCreatedObjectUndo(marker.gameObject, "Widen cell corridor");
        }

        private static float ExpandCellCorridorZ(float z) => z <= 6 ? z : z >= 9 ? z + 6 : 6 + (z - 6) * 3;

        private static void RefreshReflections(Scene scene)
        {
            var probe = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ReflectionProbe>()).Single();
            Undo.RecordObject(probe, "Update layout reflections");
            var floors = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshRenderer>())
                .Where(r => r.name == "Floor" || r.name.StartsWith("Floor ")).ToArray();
            var bounds = floors[0].bounds;
            foreach (var floor in floors.Skip(1)) bounds.Encapsulate(floor.bounds);
            probe.transform.position = new Vector3(bounds.center.x, 2, bounds.center.z);
            probe.size = new Vector3(bounds.size.x, 7, bounds.size.z);
            var previews = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<FirstPersonController>())
                .Select(p => p.gameObject).ToArray();
            var active = previews.Select(p => p.activeSelf).ToArray();
            foreach (var preview in previews) preview.SetActive(false);
            try
            {
                probe.mode = ReflectionProbeMode.Baked;
                if (!Lightmapping.BakeReflectionProbe(probe, ReflectionPath))
                    throw new BuildFailedException("Ceiling reflection capture failed.");
                AssetDatabase.ImportAsset(ReflectionPath, ImportAssetOptions.ForceSynchronousImport);
                probe.mode = ReflectionProbeMode.Custom;
                probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionPath);
            }
            finally { for (int i = 0; i < previews.Length; i++) previews[i].SetActive(active[i]); }
        }

        private static void AddCeiling(Scene scene)
        {
            var level = scene.GetRootGameObjects().Single(r => r.name == "Prison Layout — Walls Only").transform;
            if (level.Find("Ceilings") != null) return;
            var ceiling = Group("Ceilings", level);
            Undo.RegisterCreatedObjectUndo(ceiling.gameObject, "Add layout ceiling");
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/LayoutBlockout/Layout_Wall.mat");
            // Underside meets the wall tops; solid cubes are visible from below and block light.
            Box("Ceiling Main Block", ceiling, new Vector3(0,3.35f,0), new Vector3(44.28f,0.3f,28.28f), material);
            Box("Ceiling Bathroom Extension", ceiling, new Vector3(7,3.35f,16), new Vector3(8.28f,0.3f,4.28f), material);
        }

        [MenuItem("Glist Prison/Validate Bare Wall Layout")]
        public static void Validate()
        {
            var existing = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !existing.IsValid() || !existing.isLoaded;
            var scene = opened ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive) : existing;
            try
            {
                var roots = scene.GetRootGameObjects();
                if (roots.SelectMany(r => r.GetComponentsInChildren<PrisonDoor>(true)).Any() ||
                    roots.SelectMany(r => r.GetComponentsInChildren<EmergencyDuck>(true)).Any() ||
                    roots.SelectMany(r => r.GetComponentsInChildren<TextMesh>(true)).Any())
                    throw new BuildFailedException("Bare layout contains props or signs.");
                var geometry = roots.Single(r => r.name == "Prison Layout — Walls Only");
                var renderers = geometry.GetComponentsInChildren<MeshRenderer>();
                if (renderers.Any(r => r.name.Contains("Bars") || r.name.Contains("Door")))
                    throw new BuildFailedException("Bare layout contains doors or bars.");
                if (renderers.Count(r => r.name == "Bare Wall") < 40)
                    throw new BuildFailedException("Wall layout is incomplete.");
                var manager = roots.SelectMany(r => r.GetComponentsInChildren<NetworkManager>()).Single();
                if (manager.NetworkConfig.PlayerPrefab == null) throw new BuildFailedException("Network player missing.");
                var serialized = new SerializedObject(manager.GetComponent<NetworkSession>());
                if (serialized.FindProperty("spawnPoints").arraySize != 5)
                    throw new BuildFailedException("Five corridor spawn points are required.");
                Debug.Log("GLIST_BARE_LAYOUT_VALIDATED: no doors, bars, furniture or labels; five spawn points.");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        private static Transform Group(string name, Transform parent)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            return obj.transform;
        }

        private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = size;
            obj.GetComponent<MeshRenderer>().sharedMaterial = material;
            obj.isStatic = true;
            return obj;
        }

        private static void WallX(Transform parent, float z, float min, float max, Vector2? gap = null, float height = WallHeight)
        {
            if (gap.HasValue)
            {
                WallX(parent,z,min,gap.Value.x,height:height);
                WallX(parent,z,gap.Value.y,max,height:height);
                return;
            }
            if (max - min < 0.01f) return;
            Box("Bare Wall",parent,new Vector3((min+max)/2,height/2,z),new Vector3(max-min,height,WallThickness),wallMaterial);
        }

        private static void WallZ(Transform parent, float x, float min, float max, Vector2? gap = null, float height = WallHeight)
        {
            if (gap.HasValue)
            {
                WallZ(parent,x,min,gap.Value.x,height:height);
                WallZ(parent,x,gap.Value.y,max,height:height);
                return;
            }
            if (max - min < 0.01f) return;
            Box("Bare Wall",parent,new Vector3(x,height/2,(min+max)/2),new Vector3(WallThickness,height,max-min),wallMaterial);
        }

        private static void Lamp(Transform parent, Vector3 position)
        {
            var fixture = Box("Ceiling Lamp",parent,position,new Vector3(1.4f,0.08f,0.2f),lampMaterial);
            UnityEngine.Object.DestroyImmediate(fixture.GetComponent<Collider>());
            var light = Group("Warm Ceiling Light",parent).gameObject.AddComponent<Light>();
            light.transform.position = position - Vector3.up * 0.15f;
            light.type = LightType.Point;
            light.range = 10;
            light.intensity = 5;
            light.color = new Color(1,0.83f,0.62f);
            light.gameObject.AddComponent<UniversalAdditionalLightData>();
        }
    }
}
