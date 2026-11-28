using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace IslandGame
{
    // Builds the black end caps of a TutorialEndCapsLayout as children of this object, on the battle layer.
    // Keep this object outside the stage root: TutorialStageEnvironment.Bind converts every material under the stage root
    // to the lit game material, which would turn the black into a lit grey.
    [DisallowMultipleComponent]
    public sealed class TutorialStageEndCaps : MonoBehaviour
    {
        [SerializeField] TutorialEndCapsLayout layout;

        readonly List<GameObject> built = new List<GameObject>();
        Mesh box;

        public TutorialEndCapsLayout Layout => layout;
        public int PieceCount => built.Count;

        public void Configure(TutorialEndCapsLayout capsLayout)
        {
            layout = capsLayout;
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
            foreach (var cap in layout.caps)
            {
                float back = cap.faceX + Mathf.Sign(cap.side == 0 ? -1 : cap.side) * layout.thickness;
                var min = new Vector3(Mathf.Min(cap.faceX, back), layout.minY, layout.minZ);
                var max = new Vector3(Mathf.Max(cap.faceX, back), layout.maxY, layout.maxZ);
                Piece(cap.name + " end cap", min, max);
            }
        }

        void Piece(string pieceName, Vector3 min, Vector3 max)
        {
            var go = new GameObject(pieceName, typeof(MeshFilter), typeof(MeshRenderer));
            go.layer = TutorialStageEnvironment.BattleLayer;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = (min + max) * .5f;
            go.transform.localScale = max - min;
            go.GetComponent<MeshFilter>().sharedMesh = box;

            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = layout.material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            built.Add(go);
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
