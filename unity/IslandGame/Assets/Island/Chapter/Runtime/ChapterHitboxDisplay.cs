using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame {
    // The kernel owns every hit. This display reads the locked geometry of the current swing: motion.review while the development
    // review runs, else motion.shape (the field's own cut) when the debug lines are on.
    public sealed class ChapterHitboxDisplay : System.IDisposable {
        const int Segments = 36;
        readonly Mesh mesh;
        readonly Material material;
        readonly GameObject root;
        readonly List<Vector3> vertices = new List<Vector3>(512);
        readonly List<int> indices = new List<int>(1024);
        readonly List<Color32> colors = new List<Color32>(512);
        Vector3 origin, forward, lateral;
        float near, far, width, angle0, angle1;
        public string LastSwing { get; private set; } = "";
        public bool HasGeometry => root.activeSelf;

        public ChapterHitboxDisplay(Transform parent) {
            root = new GameObject("일반 공격 판정");
            root.layer = ChapterDebugLines.Layer;
            root.transform.SetParent(parent, false);
            mesh = new Mesh { name = "일반 공격 판정" };
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(Resources.Load<Shader>("ChapterHitboxOverlay"));
            root.AddComponent<MeshRenderer>().sharedMaterial = material;
            Hide();
        }

        public void Hide() { if (root.activeSelf) root.SetActive(false); }

        public void Draw(JObject state, float laneY, bool debug) {
            var hero = state?["hero"] as JObject;
            var m = hero?["motion"] as JObject;
            var review = m?["review"] as JObject;
            var spec = review ?? m?["shape"] as JObject;
            if (spec == null) { Hide(); return; }

            string mode = (string)spec["mode"];
            bool line = mode == ChapterHitboxModes.Line;
            near = (float)spec["reach"][0] * .01f;
            far = (float)spec["reach"][1] * .01f;
            width = (float)spec["width"] * .01f;
            angle0 = (float)spec["sweep"][0];
            angle1 = (float)spec["sweep"][1];
            var window = m["timeline"]["active"][0];
            float age = (float)state["elapsed"] - (float)m["start"];
            float from = (float)window["from"] * (float)m["duration"];
            float to = (float)window["to"] * (float)m["duration"];
            bool live = age >= from && age <= to;
            // Keep the last edge briefly visible on devices whose next snapshot skips over the active window.
            // Only a review mode that hides the game slash (IaiBladeVfx) draws this edge.
            bool slash = review != null && ChapterHitboxModes.HidesGameSlash(mode) && age >= from && age <= to + .10f;
            bool showArea = debug && age <= to + .20f;
            int hits = (m["hitIds"] as JArray)?.Count ?? 0;
            LastSwing = $"{ChapterHitboxModes.Letter(mode)} · {(int)m["comboStep"]}타  {far * 100:0.#} cm  ·  {hits}명 적중";
            if (!showArea && !slash) { Hide(); return; }

            origin = new Vector3((float)hero["x"], (float)hero["elevation"], (float)hero["y"] - laneY) * .01f;
            forward = new Vector3((float)m["dir"]["x"], 0, (float)m["dir"]["y"]);
            lateral = new Vector3(-forward.z, 0, forward.x) * (forward.x >= 0 ? 1 : -1);
            vertices.Clear(); colors.Clear(); indices.Clear();
            if (showArea) {
                var tint = new Color32(50, 235, 203, (byte)(live ? 126 : 62));
                if (line) {
                    float angle = Mathf.Lerp(angle0, angle1, Mathf.InverseLerp(from, to, age));
                    Capsule(angle, tint);
                } else {
                    Band(near, far, .06f, tint);
                    Band(far, far + width, .06f, tint);
                    Band(Mathf.Max(0, near - width), near, .06f, tint);
                    Capsule(angle0, tint);
                    Capsule(angle1, tint);
                }
            }
            if (slash) {
                byte alpha = (byte)(245 * (1f - Mathf.InverseLerp(to, to + .10f, age)));
                Band(far - .045f, far + width, .20f, new Color32(248, 67, 167, alpha));
                Band(far + width - .026f, far + width, .20f, new Color32(255, 229, 244, alpha));
            }
            mesh.Clear();
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(indices, 0);
            root.SetActive(true);
        }

        Vector3 Direction(float degrees) {
            float a = degrees * Mathf.Deg2Rad;
            return forward * Mathf.Cos(a) + lateral * Mathf.Sin(a);
        }
        Vector3 Point(float angle, float radius, float lift) => origin + Direction(angle) * radius + Vector3.up * lift;
        int Vertex(Vector3 p, Color32 c) { vertices.Add(p); colors.Add(c); return vertices.Count - 1; }
        void Triangle(int a, int b, int c) { indices.Add(a); indices.Add(b); indices.Add(c); }
        void Band(float inner, float outer, float lift, Color32 color) {
            int first = vertices.Count;
            for (int i = 0; i <= Segments; i++) {
                float angle = Mathf.Lerp(angle0, angle1, (float)i / Segments);
                int a = Vertex(Point(angle, inner, lift), color);
                Vertex(Point(angle, outer, lift), color);
                if (a > first) { Triangle(a-2, a-1, a); Triangle(a, a-1, a+1); }
            }
        }
        void Capsule(float angle, Color32 color) {
            var axis = Direction(angle);
            var side = new Vector3(-axis.z, 0, axis.x);
            var start = Point(angle, near, .06f);
            var end = Point(angle, far, .06f);
            int first = Vertex(start + side * width, color);
            Vertex(end + side * width, color); Vertex(end - side * width, color); Vertex(start - side * width, color);
            Triangle(first, first+1, first+2); Triangle(first, first+2, first+3);
            Cap(start, -axis, side, color); Cap(end, axis, side, color);
        }
        void Cap(Vector3 center, Vector3 axis, Vector3 side, Color32 color) {
            int first = Vertex(center, color);
            for (int i = 0; i <= 12; i++) {
                float a = Mathf.PI * i / 12;
                int p = Vertex(center + (side * Mathf.Cos(a) + axis * Mathf.Sin(a)) * width, color);
                if (i > 0) Triangle(first, p-1, p);
            }
        }

        public void Dispose() {
            if (root) Object.Destroy(root);
            if (mesh) Object.Destroy(mesh);
            if (material) Object.Destroy(material);
        }
    }
}
