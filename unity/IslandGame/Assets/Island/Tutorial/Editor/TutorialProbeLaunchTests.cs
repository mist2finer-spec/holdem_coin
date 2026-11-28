using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace IslandGame.Tests
{
    // Probe launch detection of the tutorial start flow. The generated Unity activity puts a "unity" extra on every
    // launch, so only the probe keys may count (BlueStacks Development APK, 2026-11-24).
    public sealed class TutorialProbeLaunchTests
    {
        static bool Launch(params (string key, string value)[] extras)
        {
            var map = extras.ToDictionary(e => e.key, e => e.value);
            return TutorialProbeLaunch.IsProbeLaunch(key => map.TryGetValue(key, out var value) ? value : null);
        }

        [Test]
        public void UnityCommandLineExtraAloneIsAPlayerLaunch()
        {
            Assert.IsFalse(Launch(("unity", "-some -args")));
        }

        [Test]
        public void NoExtrasIsAPlayerLaunch()
        {
            Assert.IsFalse(Launch());
            Assert.IsFalse(TutorialProbeLaunch.IsProbeLaunch(null));
        }

        [Test]
        public void EachProbeKeyIsAProbeLaunch()
        {
            foreach (var key in TutorialProbeLaunch.ProbeExtraKeys)
            {
                Assert.IsTrue(Launch(("unity", ""), (key, "1")), key);
            }

            Assert.IsTrue(Launch(("environment_probe", "motion")));
        }

        [Test]
        public void ProbeKeysMatchTheProbeSources()
        {
            // The start guard of each probe: getStringExtra","<key>")!=... (parameters such as mount_server do not start one).
            var pattern = new Regex(@"getStringExtra""\s*,\s*""([a-z_]+)""\)\s*!=");
            var fromSources = new SortedSet<string>();
            foreach (var path in Directory.GetFiles("Assets/Island/Runtime", "*Probe.cs"))
            {
                foreach (Match match in pattern.Matches(File.ReadAllText(path)))
                {
                    fromSources.Add(match.Groups[1].Value);
                }
            }

            CollectionAssert.IsNotEmpty(fromSources);
            CollectionAssert.AreEquivalent(fromSources, TutorialProbeLaunch.ProbeExtraKeys);
        }
    }
}
