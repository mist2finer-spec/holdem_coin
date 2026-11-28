using UnityEngine;

namespace IslandGame
{
    // Camera spike (2026-11-24): the shot list, the section triggers and the transition and input settings.
    [CreateAssetMenu(menuName = "Island/Tutorial/Camera Shot Set (spike)")]
    public sealed class TutorialCameraShotSet : ScriptableObject
    {
        public TutorialCameraShot[] shots = new TutorialCameraShot[0];
        public TutorialShotTrigger[] triggers = new TutorialShotTrigger[0];

        [Tooltip("Seconds of a smooth shot change; a cut is 0.")]
        public float smoothSeconds = .8f;
        public bool smooth = true;

        [Tooltip("Walk direction of the path on the ground (world x, z).")]
        public Vector2 pathTangent = Vector2.right;
        [Tooltip("A pad push within this angle of square to the path gives no move.")]
        public float deadzoneDegrees = 15;
    }
}
