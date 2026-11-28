using UnityEngine;
using UnityEngine.SceneManagement;

namespace IslandGame
{
    // Unity side of the tutorial start flow: the completion flag (one PlayerPrefs key), the launch redirect from the first
    // scene (Island) to the tutorial scene, and the return to Island when the tutorial is completed (end or skip) or its run
    // ended without completion.
    // The decisions themselves live in TutorialFlowRules.
    public static class TutorialFlow
    {
        public const string EntrySceneName = "Island";
        public const string TutorialSceneName = "TutorialSchool";

        static bool redirected;

        public static bool Completed => PlayerPrefs.GetInt(TutorialFlowRules.CompletedKey, 0) == 1;

        // Play mode without a domain reload keeps statics; start each run unredirected.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            redirected = false;
        }

        // Called first in IslandApp.Awake. When it returns true the caller stops its own start-up: the client is disabled
        // (no Update/OnGUI, no server connection) and the tutorial scene replaces this one on the next frame.
        public static bool RedirectAtLaunch(MonoBehaviour client)
        {
            bool inEntry = client && client.gameObject.scene.name == EntrySceneName;
            var decision = TutorialFlowRules.DecideLaunch(Completed, inEntry, redirected, TutorialLaunchContext.IsAutomationLaunch());
            if (decision != TutorialFlowRules.LaunchDecision.LoadTutorial)
            {
                return false;
            }

            redirected = true;
            client.enabled = false;
            SceneManager.LoadScene(TutorialSceneName, LoadSceneMode.Single);
            return true;
        }

        public static void Complete()
        {
            PlayerPrefs.SetInt(TutorialFlowRules.CompletedKey, 1);
            PlayerPrefs.Save();
            SceneManager.LoadScene(EntrySceneName, LoadSceneMode.Single);
        }

        // Session guard (TutorialFlowRules.CheckRun): the tutorial run ended without completion. Back to Island with no flag,
        // so the next launch shows the tutorial again; this process does not redirect a second time.
        public static void ReturnWithoutCompleting()
        {
            redirected = true;
            SceneManager.LoadScene(EntrySceneName, LoadSceneMode.Single);
        }

        // Development helper (tests, editor checks, QA): forget the completion so the next launch starts the tutorial.
        public static void ResetForNextLaunch()
        {
            PlayerPrefs.DeleteKey(TutorialFlowRules.CompletedKey);
            PlayerPrefs.Save();
            redirected = false;
        }
    }
}
