// Stand-in for a diorama URP/Lit prop material while the prop is faded in front of the hero (BattleOccluder swaps it in,
// OccluderFadeMaterials copies base map / colour / cutoff). Diffuse main light + shadow + SH + fog, close to the converted URP/Lit
// look (smoothness .16, no metal).
// FIX (user 2026-11-30): translucent, no dither (OccluderFade.hlsl): depth-only pre-pass, then alpha-blended colour on the front
// surface. Drawn only while faded (a few props), so the extra pass costs one draw per faded renderer.
// The shadow pass ignores the fade, so the faded prop keeps its full shadow on the ground.
Shader "Island/Occluder Fade" {
 Properties {
 _BaseMap("Base",2D)="white"{} _BaseColor("Colour",Color)=(1,1,1,1) _Cutoff("Cutoff",Range(0,1))=.5 _AlphaClip("Alpha clip",Float)=0
 _Cull("Cull",Float)=2 _OccluderFade("Fade",Range(0,1))=0 _OccluderAlpha("Faded alpha",Range(0,1))=.35
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent"}
 HLSLINCLUDE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
 CBUFFER_START(UnityPerMaterial)
 float4 _BaseMap_ST,_BaseColor;float _Cutoff,_AlphaClip,_Cull,_OccluderFade,_OccluderAlpha;
 CBUFFER_END
 struct A{float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct D{float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;};
 D DepthVert(A a){UNITY_SETUP_INSTANCE_ID(a);D o;o.positionCS=TransformWorldToHClip(TransformObjectToWorld(a.positionOS.xyz));o.uv=TRANSFORM_TEX(a.uv,_BaseMap);return o;}
 half4 DepthFrag(D i):SV_Target{
  if(_AlphaClip>.5)clip((SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv)*_BaseColor).a-_Cutoff);
  return 0;
 }
 ENDHLSL
 Pass {
 Name "OccluderDepth" Tags {"LightMode"="SRPDefaultUnlit"} ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
 HLSLPROGRAM
 #pragma vertex DepthVert
 #pragma fragment DepthFrag
 #pragma multi_compile_instancing
 ENDHLSL
 }
 Pass {
 Name "Forward" Tags {"LightMode"="UniversalForward"} ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha Cull [_Cull]
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #pragma multi_compile_fog
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 #include "Assets/Island/Shaders/OccluderFade.hlsl"
 struct V{float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;half3 normalWS:TEXCOORD1;float2 uv:TEXCOORD2;half fog:TEXCOORD3;UNITY_VERTEX_INPUT_INSTANCE_ID};
 V vert(A a){UNITY_SETUP_INSTANCE_ID(a);V o;UNITY_TRANSFER_INSTANCE_ID(a,o);o.positionWS=TransformObjectToWorld(a.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.positionWS);
  o.normalWS=TransformObjectToWorldNormal(a.normalOS);o.uv=TRANSFORM_TEX(a.uv,_BaseMap);o.fog=ComputeFogFactor(o.positionCS.z);return o;}
 half4 frag(V i,bool front:SV_IsFrontFace):SV_Target{
  UNITY_SETUP_INSTANCE_ID(i);
  half4 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv)*_BaseColor;if(_AlphaClip>.5)clip(c.a-_Cutoff);
  half3 n=normalize(i.normalWS)*(front?1:-1);Light l=GetMainLight(TransformWorldToShadowCoord(i.positionWS));
  half3 lit=c.rgb*(SampleSH(n)+l.color*saturate(dot(n,l.direction))*l.shadowAttenuation);
  return half4(MixFog(lit,i.fog),IslandOccluderAlpha(_OccluderFade,_OccluderAlpha));
 }
 ENDHLSL
 }
 Pass {
 Name "ShadowCaster" Tags {"LightMode"="ShadowCaster"} ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
 HLSLPROGRAM
 #pragma vertex sv
 #pragma fragment sf
 #pragma multi_compile_instancing
 #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
 float3 _LightDirection,_LightPosition;
 struct S{float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;};
 S sv(A a){UNITY_SETUP_INSTANCE_ID(a);S o;o.uv=TRANSFORM_TEX(a.uv,_BaseMap);float3 w=TransformObjectToWorld(a.positionOS.xyz);float3 n=TransformObjectToWorldNormal(a.normalOS);float3 light=_LightDirection;
 #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
 light=normalize(_LightPosition-w);
 #endif
 o.positionCS=TransformWorldToHClip(ApplyShadowBias(w,n,light));
 #if UNITY_REVERSED_Z
 o.positionCS.z=min(o.positionCS.z,UNITY_NEAR_CLIP_VALUE);
 #else
 o.positionCS.z=max(o.positionCS.z,UNITY_NEAR_CLIP_VALUE);
 #endif
 return o;}
 half4 sf(S i):SV_Target{if(_AlphaClip>.5)clip((SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv)*_BaseColor).a-_Cutoff);return 0;}
 ENDHLSL
 }
 }
}
