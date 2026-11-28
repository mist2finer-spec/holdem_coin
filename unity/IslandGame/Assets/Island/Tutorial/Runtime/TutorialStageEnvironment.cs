using UnityEngine;

namespace IslandGame
{
    // The tutorial stage placed in the scene (a kit map prefab at the origin, optional surroundings).
    // Owns: the stage anchors the kernel boot reads, and joining the battle view once it exists:
    // battle layer (the battle camera renders layer 30 only), the game material/light path
    // (BattleDioramaLook.ApplyBranch) and the per-map look (TutorialStageLookApplier).
    [DisallowMultipleComponent]
    public sealed class TutorialStageEnvironment : MonoBehaviour
    {
        public const int BattleLayer = 30;

        [SerializeField] string stageId = "school";
        [SerializeField] Transform playerStart;
        [SerializeField] Transform stageEnd;
        [SerializeField] float walkHalfWidth = .9f;
        [SerializeField] TutorialStageLook look;

        readonly TutorialStageLookApplier applier = new TutorialStageLookApplier();
        BattleDioramaLook diorama;
        Camera view;

        public string StageId => stageId;
        public float WalkHalfWidth => walkHalfWidth;
        public Vector3 StartPoint => playerStart ? playerStart.position : transform.position;
        public Vector3 EndPoint => stageEnd ? stageEnd.position : transform.position + Vector3.right * 10;
        public TutorialStageLook Look => look;
        public BattleDioramaLook BoundDiorama => diorama;
        public bool IsBound(BattleDioramaLook candidate) => diorama && diorama == candidate;

        public void Configure(string id, Transform start, Transform end, float halfWidth, TutorialStageLook stageLook)
        {
            stageId = id;
            playerStart = start;
            stageEnd = end;
            walkHalfWidth = halfWidth;
            look = stageLook;
        }

        public void Bind(Camera camera, BattleDioramaLook battleLook)
        {
            if (!battleLook || !battleLook.Active)
            {
                return;
            }

            view = camera;
            diorama = battleLook;
            SetLayer(transform, BattleLayer);
            diorama.ApplyBranch(transform);
            applier.Apply(look, view, transform);
        }

        // Swaps the per-map look while bound (review captures and later tuning).
        public void UseLook(TutorialStageLook stageLook)
        {
            look = stageLook;
            if (diorama && diorama.Active)
            {
                applier.Apply(look, view, transform);
            }
        }

        public void Unbind()
        {
            applier.Dispose();
            if (diorama && diorama.Active)
            {
                diorama.ForgetBranch(transform);
            }

            diorama = null;
            view = null;
        }

        void OnDestroy()
        {
            Unbind();
        }

        static void SetLayer(Transform root, int layer)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer = layer;
            }
        }
    }
}
