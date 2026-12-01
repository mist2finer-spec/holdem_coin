// U1 (phone feedback #8, 2026-11-30): screen-door fade of a prop that stands between the battle camera and the hero.
// _OccluderFade (0..1, per renderer, BattleOccluder) thins the whole prop to ~45 % coverage and opens a near-empty ellipse around the
// hero (hero centre = _MountOcclusionHero.xyz, set every frame by BattleForegroundOcclusion) for pixels nearer to the camera than her.
// Ordered 4x4 Bayer dither with clip(): the prop stays opaque (depth, early-Z on the kept pixels, no sorting).
#ifndef ISLAND_OCCLUDER_FADE
#define ISLAND_OCCLUDER_FADE
float4 _MountOcclusionHero;
// Coverage at full fade: away from the hero / inside the hero ellipse.
#define ISLAND_OCCLUDER_KEEP 0.45
#define ISLAND_OCCLUDER_HOLE_KEEP 0.06
static const float IslandBayerTable[16]={0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5};
half IslandBayer4(float2 pixel){
 float2 p=fmod(floor(pixel),4.0);
 return (IslandBayerTable[(int)(p.y*4+p.x)]+.5)/16.0;
}
// Coverage 0..1 of a prop pixel at positionWS (1 = solid).
half IslandOccluderCoverage(float3 positionWS,half fade){
 if(fade<=.001h)return 1;
 float3 heroVS=TransformWorldToView(_MountOcclusionHero.xyz);float3 pVS=TransformWorldToView(positionWS);
 float heroDepth=max(-heroVS.z,.01),depth=-pVS.z;
 // The pixel projected onto the hero's depth plane; ellipse 1.0 m wide, 1.3 m tall around her centre.
 float2 onPlane=pVS.xy*(heroDepth/max(depth,.01));float r=length((onPlane-heroVS.xy)/float2(1.0,1.3));
 half hole=depth<heroDepth-.25?1-smoothstep(.85,1.5,r):0;
 half keep=lerp(ISLAND_OCCLUDER_KEEP,ISLAND_OCCLUDER_HOLE_KEEP,hole);
 return lerp(1,keep,fade);
}
void IslandOccluderClip(float4 positionCS,float3 positionWS,half fade){
 if(fade<=.001h)return;
 clip(IslandOccluderCoverage(positionWS,fade)-IslandBayer4(positionCS.xy));
}
#endif
