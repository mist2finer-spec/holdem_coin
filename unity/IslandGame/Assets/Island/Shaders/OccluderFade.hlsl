// Fade of a prop that stands between the battle camera and the hero (BattleOccluder / OccluderFadeMaterials).
// FIX (user 2026-11-30, "격자 말고 그냥 반투명"): smooth alpha instead of the U1 screen door. _OccluderFade (0..1, per renderer property
// block) takes the prop from solid to _OccluderAlpha (OccluderFadeTiming.Alpha, written on the faded copies). The translucent shaders
// draw a depth-only pass first (LightMode SRPDefaultUnlit, which URP draws before UniversalForward for the same object), then blend
// colour with ZTest LEqual: only the front-most surface of a tree shows, so leaves inside the canopy do not stack into darker patches.
// Alpha-cut shapes clip in both passes; the shadow pass ignores the fade, so the prop keeps its full shadow on the ground.
#ifndef ISLAND_OCCLUDER_FADE
#define ISLAND_OCCLUDER_FADE
half IslandOccluderAlpha(half fade,half alpha){
 return lerp(1.0h,alpha,saturate(fade));
}
#endif
