using UnityEngine;

namespace IslandGame
{
    // Scene entry of a tutorial stage. Starts the existing game client (IslandApp) on the local tutorial boot,
    // hides the combat HUD controls, turns the kit slash effect off for this scene only, and joins the stage
    // environment to the battle view each time the battle world is (re)built.
    // Story events and dialogue are not part of this component; reaching the end is TutorialStageExit, the skip button is
    // TutorialSkipControl. All three leave through Leave. The session guard (TutorialFlowRules.CheckRun) sends the player back
    // to Island without the flag when the tutorial run ends some other way, so the school map never stays under another page.
    [DisallowMultipleComponent]
    public sealed class TutorialStageEntry : MonoBehaviour
    {
        [SerializeField] IslandApp app;
        [SerializeField] TutorialStageEnvironment environment;
        [SerializeField] bool disableSlashVfx = true;

        bool slashVfxBefore;
        bool started;
        bool tutorialSeen;

        public IslandApp App => app;
        public TutorialStageEnvironment Environment => environment;
        public int HiddenHudControls { get; private set; }
        public int HiddenSceneExits { get; private set; }
        public bool Leaving { get; private set; }

        public void Configure(IslandApp client, TutorialStageEnvironment stage)
        {
            app = client;
            environment = stage;
        }

        void Start()
        {
            if (!app || !environment)
            {
                Debug.LogError("TutorialStageEntry needs an IslandApp and a TutorialStageEnvironment.");
                return;
            }

            slashVfxBefore = IaiBladeVfx.Enabled;
            if (disableSlashVfx)
            {
                IaiBladeVfx.Enabled = false;
            }

            app.StartTutorial(TutorialStageBoot.Build(environment));
            HiddenHudControls = TutorialHudFilter.HideCombatControls(app);
            HiddenSceneExits = TutorialHudFilter.HideSceneExits(app);
            TutorialSkipControl.Ensure(this).Show(app);
            started = true;
        }

        void LateUpdate()
        {
            if (!started || GuardRun())
            {
                return;
            }

            var battle = app.HudBattle;
            var view = battle ? battle.GetComponent<Battle3DView>() : null;
            var diorama = view ? view.Diorama : null;
            if (!diorama || !diorama.Active || environment.IsBound(diorama))
            {
                return;
            }

            environment.Bind(battle.BattleCamera, diorama);
        }

        // True when the tutorial run ended without completion and the scene is leaving.
        bool GuardRun()
        {
            var session = app.HudSession;
            var map = session != null ? session.Map : null;
            var run = TutorialFlowRules.CheckRun(tutorialSeen, app.HudPage, map != null, TutorialStageMap.IsActive(map));
            tutorialSeen |= run == TutorialFlowRules.RunCheck.OnTutorial;
            if (run != TutorialFlowRules.RunCheck.Left)
            {
                return false;
            }

            Debug.LogWarning("Tutorial run ended without completion; back to " + TutorialFlow.EntrySceneName + " (flag not set).");
            Leave(false);
            return true;
        }

        // The one way out of the scene. completed: the end or the skip (flag + Island, TutorialFlow.Complete); otherwise the
        // session guard (Island without the flag). Puts the scene overrides back first. Only the first call acts.
        public void Leave(bool completed)
        {
            if (Leaving)
            {
                return;
            }

            Leaving = true;
            RestoreSceneOverrides();
            if (completed)
            {
                TutorialFlow.Complete();
            }
            else
            {
                TutorialFlow.ReturnWithoutCompleting();
            }
        }

        // Puts back the global state this scene changed (the slash effect switch). Safe to call more than once.
        public void RestoreSceneOverrides()
        {
            if (started && disableSlashVfx)
            {
                IaiBladeVfx.Enabled = slashVfxBefore;
            }

            started = false;
        }

        void OnDestroy()
        {
            RestoreSceneOverrides();
        }
    }
}
