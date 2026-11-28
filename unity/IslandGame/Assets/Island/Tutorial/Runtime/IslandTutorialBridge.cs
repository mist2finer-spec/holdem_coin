using Newtonsoft.Json.Linq;

namespace IslandGame
{
    // Connection only: lets a tutorial scene start the existing RPG page on a local tutorial boot,
    // the same way StartReferenceTraining starts the practice page (ReferenceTrainingSession.cs).
    public sealed partial class IslandApp
    {
        public void StartTutorial(JObject boot)
        {
            socket.Close();
            notice = "";
            campaign = false;
            page = "rpg";
            rpgPanel = "";
            battle.Clear();
            battle.enabled = true;
            rpg.OpenTutorial(boot);
        }
    }
}
