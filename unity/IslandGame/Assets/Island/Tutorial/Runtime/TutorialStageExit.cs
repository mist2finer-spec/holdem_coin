using UnityEngine;

namespace IslandGame
{
    // Watches the kernel hero position; when it reaches the stage end (TutorialFlowRules.ReachedEnd) it waits a moment,
    // then completes the tutorial through TutorialStageEntry.Leave (overrides back, flag + return to Island).
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TutorialStageEntry))]
    public sealed class TutorialStageExit : MonoBehaviour
    {
        [SerializeField] float exitDelay = .6f;

        TutorialStageEntry entry;
        float reachedAt = -1;

        public bool Reached => reachedAt >= 0;

        void Awake()
        {
            entry = GetComponent<TutorialStageEntry>();
        }

        void Update()
        {
            if (!entry || entry.Leaving || !entry.App || !entry.Environment)
            {
                return;
            }

            if (!Reached)
            {
                if (TutorialFlowRules.ReachedEnd(HeroXCm(), entry.Environment.EndPoint.x))
                {
                    reachedAt = Time.unscaledTime;
                }

                return;
            }

            if (Time.unscaledTime - reachedAt < exitDelay)
            {
                return;
            }

            entry.Leave(true);
        }

        float HeroXCm()
        {
            var session = entry.App.HudSession;
            var hero = session != null && session.Active ? session.State?["hero"] : null;
            var x = hero?["x"];
            return x != null ? (float)x : float.MinValue;
        }
    }
}
