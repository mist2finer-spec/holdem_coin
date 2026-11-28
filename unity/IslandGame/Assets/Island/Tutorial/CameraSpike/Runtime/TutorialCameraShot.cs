using System;

namespace IslandGame
{
    // Camera spike (2026-11-24): one camera shot of the tutorial shot set.
    // useRig = the game's own side rig (no cue is pushed). Otherwise `preset` is pushed to BattleCameraController.PushCue.
    // preset.verticalFov follows the rig convention: vertical FOV at the rig reference aspect (9:8); a portrait screen
    // keeps the horizontal coverage, so the vertical FOV seen on the phone is wider.
    [Serializable]
    public sealed class TutorialCameraShot
    {
        public string label = "S0";
        public bool useRig;
        public BattleCameraController.Preset preset = new BattleCameraController.Preset(10, 0, 20, 12, new UnityEngine.Vector3(0, 2, 0));
        public bool hideCeiling;
    }

    // Shot change point: when the hero passes x (metres, scene), shot `shot` (index in the set) becomes the anchor shot.
    [Serializable]
    public struct TutorialShotTrigger
    {
        public float x;
        public int shot;

        public TutorialShotTrigger(float atX, int shotIndex)
        {
            x = atX;
            shot = shotIndex;
        }
    }
}
