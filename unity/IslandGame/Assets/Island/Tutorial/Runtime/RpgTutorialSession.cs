using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame
{
    // Connection only: runs the bundled training kernel (TrainingCombatKernel.js) on a tutorial boot
    // (TutorialStageBoot), like OpenReferenceTraining but with no loadout, no AUTO and no server request.
    public sealed partial class RpgSession
    {
        public void OpenTutorial(JObject boot)
        {
            Close();
            var source = Resources.Load<TextAsset>("TrainingCombatKernel.js");
            if (!source)
            {
                Active = false;
                Failed?.Invoke("로컬 전투 데이터가 없습니다. 앱을 다시 설치해 주세요.");
                return;
            }

            mountSundayPreview = true;
            unityBossPreview = true;
            Auto = false;
            Paused = false;
            Active = true;
            localTraining = true;
            localMode = true;
            localSource = source.text;
            string stage = (string)boot?["tutorial"]?["id"] ?? "stage";
            runId = "tutorial-" + stage;
            id = runId;
            var skills = new JArray();
            localMetadata = new JObject
            {
                { "build", new JObject { { "skills", skills } } },
                { "buildRevision", "tutorial-v1" },
                { "progress", new JObject { { "level", 1 }, { "weaponType", "sword" }, { "skillEnabled", new JArray(0, 0, 0, 0, 0, 0) } } },
            };
            localCombat = new StageCombatWorker(localSource, boot.ToString(Newtonsoft.Json.Formatting.None), 20);
        }
    }
}
