// Shared body of "Island/Source/Leaf" (solid, alpha-cut) and "Island/Source/Leaf Occluder" (its translucent twin while the tree is
// faded in front of the hero, OccluderFadeMaterials). One cbuffer for both so a material keeps its values when its shader is swapped.
#ifndef ISLAND_SOURCE_LEAF
#define ISLAND_SOURCE_LEAF
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Assets/Island/Shaders/PixelLighting.hlsl"
#include "Assets/Island/Shaders/OccluderFade.hlsl"
TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
CBUFFER_START(UnityPerMaterial)
float4 _MainTex_ST,_LeafColor,_LeafColor2,_BranchColor,_AOColor;float _CutOff,_OccluderFade,_OccluderAlpha;
CBUFFER_END
struct A{float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;float4 c:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;half3 n:TEXCOORD1;float2 uv:TEXCOORD2;half ao:TEXCOORD3;half fog:TEXCOORD4;};
float3 World(A a){float3 w=TransformObjectToWorld(a.p.xyz);float3 pivot=TransformObjectToWorld(float3(0,0,0));float weight=saturate((w.y-pivot.y)*.16);w.xz+=float2(1,.35)*sin(_Time.y*1.4+w.x*.63+w.z*.49)*weight*.045;return w;}
V Vert(A a){UNITY_SETUP_INSTANCE_ID(a);V o;o.w=World(a);o.p=TransformWorldToHClip(o.w);o.n=TransformObjectToWorldNormal(a.n);o.uv=TRANSFORM_TEX(a.uv,_MainTex);o.ao=a.c.a;o.fog=ComputeFogFactor(o.p.z);return o;}
half3 LeafColour(V i){half4 t=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);clip(t.b-_CutOff);half3 c=lerp(_BranchColor.rgb,lerp(_LeafColor.rgb,_LeafColor2.rgb,t.r),t.a);c=lerp(_AOColor.rgb,c,lerp(.45,1,i.ao));Light l=GetMainLight(TransformWorldToShadowCoord(i.w));half ndl=saturate(dot(normalize(i.n),l.direction)*.5+.5);half band=smoothstep(.35,.65,ndl);band=IslandPixelDiffuse(band);c*=SampleSH(half3(0,1,0))+l.color*lerp(.45,.85,band)*lerp(.35,1,l.shadowAttenuation);return MixFog(c,i.fog);}
half4 Frag(V i):SV_Target{return half4(LeafColour(i),1);}
half4 FadeFrag(V i):SV_Target{return half4(LeafColour(i),IslandOccluderAlpha(_OccluderFade,_OccluderAlpha));}
half4 CutFrag(V i):SV_Target{clip(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).b-_CutOff);return 0;}
float3 _LightDirection,_LightPosition;
V ShadowVert(A a){UNITY_SETUP_INSTANCE_ID(a);V o=Vert(a);float3 light=_LightDirection;
#if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
light=normalize(_LightPosition-o.w);
#endif
o.p=TransformWorldToHClip(ApplyShadowBias(o.w,o.n,light));
#if UNITY_REVERSED_Z
o.p.z=min(o.p.z,UNITY_NEAR_CLIP_VALUE);
#else
o.p.z=max(o.p.z,UNITY_NEAR_CLIP_VALUE);
#endif
return o;}
#endif
