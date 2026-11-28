using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace IslandGame
{
    // Builds the ceiling boxes described by a TutorialCeilingLayout as children of this object, in Awake, so they exist
    // before TutorialStageEnvironment.Bind puts the stage on the battle layer and through the game material path.
    // The boxes neither cast nor receive shadows: the look and the window light on the floor stay as they were.
    // The ceiling slab gets its own light probe (the layout's underside ambient) so its down-facing side reads as a lit
    // ceiling; this needs no extra shader keyword and leaves the materials (and the game conversion) untouched.
    [DisallowMultipleComponent]
    public sealed class TutorialCeiling : MonoBehaviour
    {
        [SerializeField] TutorialCeilingLayout layout;

        readonly List<GameObject> built = new List<GameObject>();
        readonly List<Mesh> meshes = new List<Mesh>();
        Mesh box;

        public TutorialCeilingLayout Layout => layout;
        public int PieceCount => built.Count;

        public void Configure(TutorialCeilingLayout ceilingLayout)
        {
            layout = ceilingLayout;
        }

        void Awake()
        {
            Build();
        }

        public void Build()
        {
            Clear();
            if (!layout)
            {
                return;
            }

            box = TutorialBoxMesh.Create();
            foreach (var span in layout.spans)
            {
                BuildSpan(span);
            }
        }

        void BuildSpan(TutorialCeilingLayout.Span span)
        {
            float width = span.endX - span.startX;
            float centerX = (span.startX + span.endX) * .5f;
            float frontFace = layout.frontZ - layout.headerDepth;

            float slabFront = span.slabFrontZ < frontFace ? span.slabFrontZ : frontFace;
            var slabMin = new Vector3(span.startX, span.height, slabFront);
            var slabMax = new Vector3(span.endX, span.height + layout.slabThickness, layout.backZ + layout.backWallDepth);
            Piece(span.name + " ceiling", slabMin, slabMax, layout.ceilingMaterial);
            BuildGrid(span, slabFront);

            if (span.backWallBottom < span.height)
            {
                var backMin = new Vector3(span.startX, span.backWallBottom, layout.backZ);
                var backMax = new Vector3(span.endX, span.height + layout.slabThickness, layout.backZ + layout.backWallDepth);
                var backMaterial = layout.backWallMaterial ? layout.backWallMaterial : layout.headerMaterial;
                Piece(span.name + " upper back wall", backMin, backMax, backMaterial);
            }

            if (span.headerTop <= span.height || width <= 0)
            {
                return;
            }

            float headerBottom = span.height;
            if (layout.trimHeight > 0 && layout.trimMaterial)
            {
                var trimMin = new Vector3(span.startX, span.height, frontFace - .01f);
                var trimMax = new Vector3(span.endX, span.height + layout.trimHeight, layout.frontZ);
                Piece(span.name + " header trim", trimMin, trimMax, layout.trimMaterial);
                headerBottom = span.height + layout.trimHeight;
            }

            var headerMin = new Vector3(span.startX, headerBottom, frontFace);
            var headerMax = new Vector3(span.endX, span.headerTop, layout.frontZ);
            Piece(span.name + " front header", headerMin, headerMax, layout.headerMaterial);
        }

        // One combined mesh per span: strips toward the camera every gridSpacingX, strips along the hall every gridSpacingZ.
        void BuildGrid(TutorialCeilingLayout.Span span, float slabFront)
        {
            if (!layout.gridMaterial)
            {
                return;
            }

            var strips = new List<CombineInstance>();
            float top = span.height;
            float bottom = span.height - layout.gridDrop;
            float back = layout.backZ;
            float half = layout.gridWidth * .5f;
            if (layout.gridSpacingX > 0)
            {
                for (float x = span.startX + layout.gridSpacingX; x < span.endX - half; x += layout.gridSpacingX)
                {
                    AddStrip(strips, new Vector3(x - half, bottom, slabFront), new Vector3(x + half, top, back));
                }
            }

            if (layout.gridSpacingZ > 0)
            {
                for (float z = layout.frontZ; z > slabFront + half; z -= layout.gridSpacingZ)
                {
                    AddStrip(strips, new Vector3(span.startX, bottom, z - half), new Vector3(span.endX, top, z + half));
                }

                for (float z = layout.frontZ + layout.gridSpacingZ; z < back - half; z += layout.gridSpacingZ)
                {
                    AddStrip(strips, new Vector3(span.startX, bottom, z - half), new Vector3(span.endX, top, z + half));
                }
            }

            if (strips.Count == 0)
            {
                return;
            }

            var mesh = new Mesh { name = span.name + " ceiling grid" };
            mesh.CombineMeshes(strips.ToArray(), true, true);
            meshes.Add(mesh);
            Piece(span.name + " ceiling grid", mesh, Vector3.zero, Vector3.one, layout.gridMaterial);
        }

        void AddStrip(List<CombineInstance> strips, Vector3 min, Vector3 max)
        {
            var matrix = Matrix4x4.TRS((min + max) * .5f, Quaternion.identity, max - min);
            strips.Add(new CombineInstance { mesh = box, transform = matrix });
        }

        void Piece(string pieceName, Vector3 min, Vector3 max, Material material)
        {
            Piece(pieceName, box, (min + max) * .5f, max - min, material);
        }

        void Piece(string pieceName, Mesh mesh, Vector3 position, Vector3 scale, Material material)
        {
            var go = new GameObject(pieceName, typeof(MeshFilter), typeof(MeshRenderer));
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;

            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (material && material == layout.ceilingMaterial)
            {
                GiveOwnAmbient(renderer, layout.undersideAmbient);
            }

            built.Add(go);
        }

        static void GiveOwnAmbient(MeshRenderer renderer, Color ambient)
        {
            if (ambient.maxColorComponent <= 0)
            {
                return;
            }

            var probe = new SphericalHarmonicsL2();
            probe.AddAmbientLight(ambient);
            var block = new MaterialPropertyBlock();
            block.CopySHCoefficientArraysFrom(new[] { probe });
            renderer.lightProbeUsage = LightProbeUsage.CustomProvided;
            renderer.SetPropertyBlock(block);
        }

        void Clear()
        {
            foreach (var go in built)
            {
                if (go)
                {
                    Destroy(go);
                }
            }

            built.Clear();
            foreach (var mesh in meshes)
            {
                if (mesh)
                {
                    Destroy(mesh);
                }
            }

            meshes.Clear();
            if (box)
            {
                Destroy(box);
            }

            box = null;
        }

        void OnDestroy()
        {
            Clear();
        }
    }
}
