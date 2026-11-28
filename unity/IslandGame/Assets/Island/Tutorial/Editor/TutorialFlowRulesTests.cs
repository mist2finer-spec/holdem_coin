using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace IslandGame.Tests
{
    // Tutorial start flow (maintenance/haeeon-tutorial-map-20261124): launch decision, end-of-stage detection and the
    // build scene list the flow depends on.
    public sealed class TutorialFlowRulesTests
    {
        const string IslandScene = "Assets/Island/Scenes/Island.unity";
        const string TutorialScene = "Assets/Island/Tutorial/TutorialSchool.unity";

        [Test]
        public void FirstLaunchInIslandLoadsTheTutorial()
        {
            var decision = TutorialFlowRules.DecideLaunch(false, true, false, false);
            Assert.AreEqual(TutorialFlowRules.LaunchDecision.LoadTutorial, decision);
        }

        [Test]
        public void CompletedTutorialStartsInIslandAsBefore()
        {
            var decision = TutorialFlowRules.DecideLaunch(true, true, false, false);
            Assert.AreEqual(TutorialFlowRules.LaunchDecision.StayInScene, decision);
        }

        [Test]
        public void TheTutorialSceneItselfNeverRedirects()
        {
            var decision = TutorialFlowRules.DecideLaunch(false, false, false, false);
            Assert.AreEqual(TutorialFlowRules.LaunchDecision.StayInScene, decision);
        }

        [Test]
        public void RedirectsOnlyOncePerProcess()
        {
            var decision = TutorialFlowRules.DecideLaunch(false, true, true, false);
            Assert.AreEqual(TutorialFlowRules.LaunchDecision.StayInScene, decision);
        }

        [Test]
        public void AutomationLaunchKeepsTheGameScene()
        {
            var decision = TutorialFlowRules.DecideLaunch(false, true, false, true);
            Assert.AreEqual(TutorialFlowRules.LaunchDecision.StayInScene, decision);
        }

        [Test]
        public void EndIsReachedAtTheKernelClampOnly()
        {
            // Stage end anchor 59.2 m; the kernel clamps the hero at 5920 cm.
            Assert.IsTrue(TutorialFlowRules.ReachedEnd(5920, 59.2f));
            Assert.IsTrue(TutorialFlowRules.ReachedEnd(5895, 59.2f));
            Assert.IsFalse(TutorialFlowRules.ReachedEnd(5880, 59.2f));
            Assert.IsFalse(TutorialFlowRules.ReachedEnd(80, 59.2f));
        }

        [Test]
        public void CompletionFlagKeyIsStable()
        {
            Assert.AreEqual("island.tutorial.school.v1", TutorialFlowRules.CompletedKey);
        }

        [Test]
        public void BuildStartsInIslandAndIncludesTheTutorialButNotTheKitDemo()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToList();
            Assert.AreEqual(IslandScene, scenes[0], "Island stays the first scene; it redirects to the tutorial.");
            Assert.Contains(TutorialScene, scenes);
            Assert.IsFalse(scenes.Any(p => p.StartsWith("Assets/HaeeonSchool/")), "kit demo scenes stay out of the build");
        }
    }
}
