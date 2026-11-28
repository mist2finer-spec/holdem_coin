using NUnit.Framework;
using Step = IslandGame.TutorialFlowRules.SkipStep;
using SkipIn = IslandGame.TutorialFlowRules.SkipInput;
using Run = IslandGame.TutorialFlowRules.RunCheck;

namespace IslandGame.Tests
{
    // Tutorial skip button and session guard (maintenance/tutorial-skip-20261125): confirm steps, the guard decision and
    // the labels (Hangul, digits and spaces only: device fonts do not draw symbol glyphs).
    public sealed class TutorialSkipRulesTests
    {
        [Test]
        public void PressAsksFirstAndContinueGoesBack()
        {
            Assert.AreEqual(Step.Confirming, TutorialFlowRules.NextSkipStep(Step.Idle, SkipIn.Press, false));
            Assert.AreEqual(Step.Idle, TutorialFlowRules.NextSkipStep(Step.Confirming, SkipIn.Cancel, false));
            Assert.AreEqual(Step.Confirming, TutorialFlowRules.NextSkipStep(Step.Confirming, SkipIn.Press, false));
        }

        [Test]
        public void OnlyTheConfirmSkips()
        {
            Assert.AreEqual(Step.Idle, TutorialFlowRules.NextSkipStep(Step.Idle, SkipIn.Confirm, false));
            Assert.AreEqual(Step.Idle, TutorialFlowRules.NextSkipStep(Step.Idle, SkipIn.Cancel, false));
            Assert.AreEqual(Step.Leaving, TutorialFlowRules.NextSkipStep(Step.Confirming, SkipIn.Confirm, false));
        }

        [Test]
        public void LeavingIsFinal()
        {
            Assert.AreEqual(Step.Leaving, TutorialFlowRules.NextSkipStep(Step.Leaving, SkipIn.Cancel, false));
            Assert.AreEqual(Step.Leaving, TutorialFlowRules.NextSkipStep(Step.Leaving, SkipIn.Press, false));
            // The end was reached (or the guard fired) while the confirm was open: nothing reopens or cancels it.
            Assert.AreEqual(Step.Leaving, TutorialFlowRules.NextSkipStep(Step.Confirming, SkipIn.Cancel, true));
            Assert.AreEqual(Step.Leaving, TutorialFlowRules.NextSkipStep(Step.Idle, SkipIn.Press, true));
        }

        [Test]
        public void GuardWaitsUntilTheTutorialRunWasSeen()
        {
            // Scene start: the client is still on its lobby page, then the run opens with no map yet.
            Assert.AreEqual(Run.Waiting, TutorialFlowRules.CheckRun(false, false, false, false));
            Assert.AreEqual(Run.Waiting, TutorialFlowRules.CheckRun(false, true, false, false));
            Assert.AreEqual(Run.OnTutorial, TutorialFlowRules.CheckRun(false, true, true, true));
            Assert.AreEqual(Run.OnTutorial, TutorialFlowRules.CheckRun(true, true, true, true));
        }

        [Test]
        public void LeavingTheBattlePageEndsTheRun()
        {
            // Lobby, tavern (poker) or settings after the tutorial run was on screen.
            Assert.AreEqual(Run.Left, TutorialFlowRules.CheckRun(true, false, true, true));
            Assert.AreEqual(Run.Left, TutorialFlowRules.CheckRun(true, false, false, false));
        }

        [Test]
        public void AnotherMapEndsTheRunButAnOpeningRunDoesNot()
        {
            // Retry or practice opened a mount zone in the school scene.
            Assert.AreEqual(Run.Left, TutorialFlowRules.CheckRun(true, true, true, false));
            // The session reopens (map cleared until the kernel answers): not a decision yet.
            Assert.AreEqual(Run.Waiting, TutorialFlowRules.CheckRun(true, true, false, false));
        }

        [Test]
        public void LabelsAreHangulDigitsAndSpaces()
        {
            string[] labels =
            {
                TutorialSkipControl.SkipLabel,
                TutorialSkipControl.ContinueLabel,
                TutorialSkipControl.ConfirmTitle,
                TutorialSkipControl.ConfirmInfo,
            };
            foreach (var label in labels)
            {
                Assert.IsNotEmpty(label);
                foreach (char c in label)
                {
                    bool hangul = c >= '가' && c <= '힣';
                    Assert.IsTrue(hangul || char.IsDigit(c) || c == ' ', "unexpected glyph '" + c + "' in " + label);
                }
            }
        }
    }
}
