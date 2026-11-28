namespace IslandGame
{
    // Pure decisions of the tutorial start flow (no Unity calls, covered by EditMode tests):
    // which scene a launch should continue in, when the hero has reached the end of the stage, the skip confirm steps and
    // when the tutorial run has ended without completion.
    public static class TutorialFlowRules
    {
        public const string CompletedKey = "island.tutorial.school.v1";
        public const float EndToleranceCm = 30;

        public enum LaunchDecision
        {
            StayInScene,
            LoadTutorial,
        }

        // Only the first scene of the game (Island) redirects, only once per process, never after the tutorial was
        // completed, and never on a development automation launch (Android intent extras of the validation probes).
        public static LaunchDecision DecideLaunch(bool tutorialCompleted, bool inEntryScene, bool alreadyRedirected,
            bool automationLaunch)
        {
            if (tutorialCompleted || !inEntryScene || alreadyRedirected || automationLaunch)
            {
                return LaunchDecision.StayInScene;
            }

            return LaunchDecision.LoadTutorial;
        }

        // The kernel works in centimetres and clamps the hero at the stage end; the stage end anchor is in metres.
        public static bool ReachedEnd(float heroXCm, float endXMetres)
        {
            return heroXCm >= endXMetres * 100 - EndToleranceCm;
        }

        public enum SkipStep
        {
            Idle,
            Confirming,
            Leaving,
        }

        public enum SkipInput
        {
            Press,
            Confirm,
            Cancel,
        }

        // Skip button (maintenance/tutorial-skip-20261125): one confirm before leaving; "계속" goes back to the stage.
        // Once the scene is leaving (skip confirmed or the end reached) nothing else changes the step.
        public static SkipStep NextSkipStep(SkipStep step, SkipInput input, bool sceneLeaving)
        {
            if (sceneLeaving || step == SkipStep.Leaving)
            {
                return SkipStep.Leaving;
            }

            if (step == SkipStep.Idle)
            {
                return input == SkipInput.Press ? SkipStep.Confirming : SkipStep.Idle;
            }

            if (input == SkipInput.Confirm)
            {
                return SkipStep.Leaving;
            }

            return input == SkipInput.Cancel ? SkipStep.Idle : SkipStep.Confirming;
        }

        public enum RunCheck
        {
            Waiting,
            OnTutorial,
            Left,
        }

        // Session guard: after the tutorial run was on screen, leaving the battle page (lobby, tavern, ...) or loading another
        // map (retry, practice) means the run ended without completion. A run that is still opening (no map yet) is not a
        // decision.
        public static RunCheck CheckRun(bool tutorialSeen, bool onBattlePage, bool mapLoaded, bool tutorialMap)
        {
            if (onBattlePage && mapLoaded && tutorialMap)
            {
                return RunCheck.OnTutorial;
            }

            if (!tutorialSeen || onBattlePage && !mapLoaded)
            {
                return RunCheck.Waiting;
            }

            return RunCheck.Left;
        }
    }
}
