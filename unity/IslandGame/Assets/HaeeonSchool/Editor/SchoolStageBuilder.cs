using System;
using System.Collections.Generic;
using System.IO;
using HaeeonSchool;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HaeeonSchool.Editor
{
    internal static class SchoolStageBuilder
    {
        private const string Root = "Assets/HaeeonSchool";
        private const string Source = Root + "/Source";
        private const string Output = Root + "/Generated";

        // Long school (90 m) used by the tutorial scene; outputs go to Generated/Long and are rebuilt in place.
        private const string LongLayout = Source + "/CampusLayout_Long.json";
        private const string LongOutput = Output + "/Long";

        [Serializable] private class Layout
        {
            public Model[] assets;
            public Section[] sections;
            // Optional (variant layouts): stage prefab name and the walk start/end anchors.
            public string stageName;
            public float playerStartX, stageEndX;
        }
        [Serializable] private class Model
        {
            public string id, kind;
            public int offset, vertexCount, indexCount;
        }
        [Serializable] private class Section
        {
            public string id;
            public float start, length;
            // Optional: a shell composed from kit shell pieces (SchoolShellComposer) instead of a shell item.
            public SchoolShellComposer.Spec shell;
            public Placement[] items;
        }
        [Serializable] private class Placement
        {
            public string asset;
            public float x, depth, height, angle;
        }

        [MenuItem("Tools/Haeeon School/Build Stage Assets")]
        public static void Build()
        {
            Build(Source + "/CampusLayout.json", null);
        }

        // Source/CampusLayout_Long.json -> Generated/Long/HaeeonSchool_LongMap.prefab (+ modules and composed shells).
        // Props and kit meshes are shared with the kit build; the kit layout and its outputs are left as they are.
        // Rebuilt in place on every run, so asset GUIDs (and the tutorial scene's reference) stay.
        [MenuItem("Tools/Haeeon School/Build Long Stage (90 m)")]
        public static void BuildLong()
        {
            Build(LongLayout, LongOutput);
        }

        private static void Build(string layoutPath, string variantOutput)
        {
            var layoutFile = AssetDatabase.LoadAssetAtPath<TextAsset>(layoutPath);
            var baseFile = AssetDatabase.LoadAssetAtPath<TextAsset>(Source + "/CampusLayout.json");
            var modelFile = AssetDatabase.LoadAssetAtPath<TextAsset>(Source + "/CampusMeshes.bytes");
            if (!layoutFile || !baseFile || !modelFile)
                throw new FileNotFoundException("Import the complete Assets/HaeeonSchool folder before building.");
            Layout layout = JsonUtility.FromJson<Layout>(layoutFile.text);
            if (layout.assets == null || layout.assets.Length == 0)
                layout.assets = JsonUtility.FromJson<Layout>(baseFile.text).assets;
            bool variant = variantOutput != null;
            string moduleFolder = variant ? variantOutput + "/Modules" : Output + "/Modules";
            foreach (var path in new[] { Output, Output + "/Meshes", Output + "/Props", Output + "/Architecture", Output + "/Modules" })
                EnsureFolder(path);
            if (variant)
                foreach (var path in new[] { variantOutput, variantOutput + "/Meshes", variantOutput + "/Architecture", moduleFolder })
                    EnsureFolder(path);

            var material = GetMaterial();
            Scene previous = SceneManager.GetActiveScene();
            // Batchmode starts on an unsaved untitled scene, which cannot take an additive scene; use a single scratch scene then.
            bool single = string.IsNullOrEmpty(previous.path);
            Scene scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, single ? NewSceneMode.Single : NewSceneMode.Additive);
            SceneManager.SetActiveScene(scratch);
            try
            {
                var props = new Dictionary<string, GameObject>();
                using (var reader = new BinaryReader(new MemoryStream(modelFile.bytes, false)))
                {
                    foreach (var asset in layout.assets)
                    {
                        var mesh = GetMesh(asset, reader);
                        props[asset.id] = GetProp(asset, mesh, material);
                    }
                }
                var modules = new Dictionary<string, GameObject>();
                foreach (var section in layout.sections)
                {
                    var shell = SchoolShellComposer.IsSet(section.shell)
                        ? GetComposedShell(section, props[section.shell.asset], material, variantOutput) : null;
                    modules[section.id] = GetModule(section, props, shell, moduleFolder, variant);
                }
                var stage = GetStage(layout, modules, variantOutput);
                if (!variant)
                    CreateDemo(stage, props["CampusSurroundings"], scratch);
                AssetDatabase.SaveAssets();
                Selection.activeObject = stage;
                EditorGUIUtility.PingObject(stage);
                Debug.Log("Haeeon School is ready: " + AssetDatabase.GetAssetPath(stage));
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded)
                    SceneManager.SetActiveScene(previous);
                if (!single && scratch.IsValid() && scratch.isLoaded)
                    EditorSceneManager.CloseScene(scratch, true);
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }

        private static Material GetMaterial()
        {
            const string path = Output + "/CampusAtlas.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing) return existing;
            var pipeline = GraphicsSettings.currentRenderPipeline;
            string shaderName = pipeline == null ? "Standard" :
                (pipeline.GetType().Name.Contains("HDRenderPipeline") ? "HDRP/Lit" : "Universal Render Pipeline/Lit");
            var shader = Shader.Find(shaderName);
            if (!shader) throw new InvalidOperationException("Could not find the active render pipeline's Lit shader: " + shaderName);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Source + "/CampusAtlas.png");
            if (!texture) throw new FileNotFoundException("CampusAtlas.png is missing.");
            var mat = new Material(shader) { name = "CampusAtlas", enableInstancing = true };
            foreach (string name in new[] { "_BaseMap", "_BaseColorMap", "_MainTex" })
                if (mat.HasProperty(name)) mat.SetTexture(name, texture);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", .12f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", .12f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Vector3 ReadZUp(BinaryReader reader)
        {
            float x = reader.ReadSingle();
            float depth = reader.ReadSingle();
            float height = reader.ReadSingle();
            return new Vector3(x, height, depth);
        }

        private static Mesh GetMesh(Model asset, BinaryReader reader)
        {
            string path = Output + "/Meshes/" + asset.id + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) return existing;
            reader.BaseStream.Position = asset.offset;
            var vertices = new Vector3[asset.vertexCount];
            var normals = new Vector3[asset.vertexCount];
            var uv = new Vector2[asset.vertexCount];
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = ReadZUp(reader);
                normals[i] = ReadZUp(reader);
                uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            }
            var triangles = new int[asset.indexCount];
            for (int i = 0; i < triangles.Length; i += 3)
            {
                triangles[i] = reader.ReadInt32();
                triangles[i + 2] = reader.ReadInt32();
                triangles[i + 1] = reader.ReadInt32();
            }
            var mesh = new Mesh { name = asset.id };
            if (vertices.Length > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static GameObject SaveTemporary(GameObject root, string path)
        {
            try
            {
                var result = PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
                if (!success || !result) throw new IOException("Could not create " + path);
                return result;
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static GameObject GetProp(Model model, Mesh mesh, Material material)
        {
            string folder = model.kind == "PROP" ? "Props" : "Architecture";
            string path = Output + "/" + folder + "/" + model.id + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing) return existing;
            var go = new GameObject(model.id);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return SaveTemporary(go, path);
        }

        private static GameObject Child(Transform parent, string label, Vector3 local)
        {
            var result = new GameObject(label);
            result.transform.SetParent(parent, false);
            result.transform.localPosition = local;
            return result;
        }

        private static GameObject AddInstance(GameObject prefab, Transform parent, Vector3 position, float yaw)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            return go;
        }

        // A longer shell made of kit shell pieces; mesh and prefab are rewritten in place (GUIDs kept).
        private static GameObject GetComposedShell(Section section, GameObject sourceProp, Material material, string folder)
        {
            var spec = section.shell;
            if (folder == null)
                throw new InvalidOperationException(section.id + ": a composed shell needs a variant output folder.");
            float length = SchoolShellComposer.Length(spec);
            if (Mathf.Abs(length - section.length) > .001f)
                throw new InvalidOperationException(section.id + ": shell pieces add up to " + length + " m, section is " + section.length);
            string name = string.IsNullOrEmpty(spec.name) ? spec.asset + "_" + section.id : spec.name;
            string meshPath = folder + "/Meshes/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            bool created = !mesh;
            if (created) mesh = new Mesh();
            SchoolShellComposer.Compose(sourceProp.GetComponent<MeshFilter>().sharedMesh, spec, mesh);
            if (created) AssetDatabase.CreateAsset(mesh, meshPath);
            else EditorUtility.SetDirty(mesh);
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return SaveTemporary(go, folder + "/Architecture/" + name + ".prefab");
        }

        private static GameObject GetModule(Section section, Dictionary<string, GameObject> props, GameObject shell,
            string folder, bool rebuild)
        {
            string path = folder + "/" + section.id + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing && !rebuild) return existing;
            var root = new GameObject(section.id);
            if (shell)
                AddInstance(shell, root.transform, Vector3.zero, 0f);
            foreach (var item in section.items)
                AddInstance(props[item.asset], root.transform, new Vector3(item.x, item.height, item.depth), -item.angle);
            // With local pivot at Entry, the next module starts exactly at Exit.
            var sockets = Child(root.transform, "Anchors", Vector3.zero);
            Child(sockets.transform, "Entry", Vector3.zero);
            Child(sockets.transform, "Encounter", Vector3.right * section.length * .5f);
            Child(sockets.transform, "Exit", Vector3.right * section.length);
            var ground = Child(root.transform, "Ground_3D", new Vector3(section.length * .5f, -.185f, 1.35f));
            ground.AddComponent<BoxCollider>().size = new Vector3(section.length, .37f, 7.2f);
            return SaveTemporary(root, path);
        }

        private static GameObject GetStage(Layout layout, Dictionary<string, GameObject> modules, string variantOutput)
        {
            bool variant = variantOutput != null;
            string name = variant && !string.IsNullOrEmpty(layout.stageName) ? layout.stageName : "HaeeonSchool_FullMap";
            string path = (variant ? variantOutput : Output) + "/" + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing && !variant) return existing;
            var root = new GameObject(name);
            foreach (var section in layout.sections)
                AddInstance(modules[section.id], root.transform, Vector3.right * section.start, 0f);
            float startX = layout.stageEndX > 0 ? layout.playerStartX : .8f;
            float endX = layout.stageEndX > 0 ? layout.stageEndX : 59.2f;
            Child(root.transform, "PlayerStart", new Vector3(startX, .02f, 0f));
            Child(root.transform, "StageEnd", new Vector3(endX, .02f, 0f));
            return SaveTemporary(root, path);
        }

        private static void CreateDemo(GameObject stage, GameObject surroundings, Scene scene)
        {
            const string path = Output + "/CampusTour.unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path)) return;
            PrefabUtility.InstantiatePrefab(stage, scene);
            PrefabUtility.InstantiatePrefab(surroundings, scene);
            var key = new GameObject("Afternoon Sun").AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1f, .91f, .78f);
            key.intensity = 1.22f;
            key.shadows = LightShadows.Soft;
            key.transform.rotation = Quaternion.LookRotation(new Vector3(.55f, -1f, .75f));
            var camera = new GameObject("Campus Tour Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.82f, .82f, .73f);
            camera.farClipPlane = 100f;
            camera.gameObject.AddComponent<SchoolTourCamera>();
            SchoolTourCamera.PlaceCamera(camera, 3.2f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.78f, .85f, .91f);
            RenderSettings.ambientEquatorColor = new Color(.65f, .67f, .61f);
            RenderSettings.ambientGroundColor = new Color(.43f, .37f, .30f);
            if (!EditorSceneManager.SaveScene(scene, path))
                throw new IOException("Could not save the CampusTour demo scene.");
        }
    }
}
