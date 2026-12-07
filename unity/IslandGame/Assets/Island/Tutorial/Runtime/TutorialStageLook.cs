using UnityEngine;

namespace IslandGame
{
    // Per-map look data for a tutorial stage. The game look (BattleDioramaLook + Resources/BattleDioramaSettings) is applied
    // first and unchanged; this asset only holds what is left: the zone-1 sky and fog values the map borrows, and an optional
    // correction on top. Every knob is lighting or material colour: the game renderer (DioramaForwardRenderer) has no
    // post-processing data, so a colour-grading volume would have no effect, and none of these add a post pass on mobile.
    [CreateAssetMenu(menuName = "Island/Tutorial stage look")]
    public sealed class TutorialStageLook : ScriptableObject
    {
        [Header("Sky and fog (zone 1 values by default; Tutorial/Sky keeps the zone-1 sky)")]
        public Material skybox;
        public bool fog = true;
        public float fogStart = 70;
        public float fogEnd = 380;
        public Color fogColor = new Color(.55f, .64f, .70f);

        [Header("Lighting correction")]
        [Tooltip("Multiplies the trilight ambient that BattleDioramaLook sets.")]
        public Color ambientTint = Color.white;
        [Tooltip("Multiplies the diorama key light intensity.")]
        public float keyIntensityScale = 1;
        [Tooltip("Multiplies the diorama key light colour.")]
        public Color keyTint = Color.white;
        [Tooltip("Multiplies the diorama fill light intensity.")]
        public float fillIntensityScale = 1;

        [Header("Material correction (the stage's converted game materials only; the kit textures are not touched)")]
        [Tooltip("Multiplies _BaseColor of the stage materials after the diorama conversion.")]
        public Color albedoTint = Color.white;
    }
}
