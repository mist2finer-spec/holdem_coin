// U1 (phone feedback #3, 2026-11-30): a ShadowCaster pass (the hero had none, so she cast no shadow and only the contact disc showed)
// and the main light's cast shadow taken into the cel band (_ShadowReceive: 0 = off, 1 = a shadowed pixel takes the SSS shade colour).
// Outline materials (_Outline 1) cast nothing: their vertices are moved outside the clip volume in the shadow pass.
Shader "ChapterTone/FlatCelInk" {
 Properties {
 _InkAt720("Outline pixels at 720-wide battle view",Range(0,3))=1
 _BaseMap("Base",2D)="white"{} _ILM("ILM",2D)="white"{} _SSS("Shadow",2D)="white"{}
 _Tint("Tint",Color)=(1,1,1,1) _Cel("Cel",Float)=1 _Outline("Outline",Float)=0 _Cutoff("Alpha",Float)=0.01 _Cull("Cull",Float)=0
 _ShadowReceive("Receive shadows",Range(0,1))=1
 [ToggleUI] _CelDomeUV("Dome paint from object-space normals",Float)=0
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
 HLSLINCLUDE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);TEXTURE2D(_ILM);SAMPLER(sampler_ILM);TEXTURE2D(_SSS);SAMPLER(sampler_SSS);
 CBUFFER_START(UnityPerMaterial)
 float _InkAt720;float4 _Tint;float _Cel;float _Outline;float _Cutoff;float _Cull;float _ShadowReceive;float _CelDomeUV;
 CBUFFER_END
 struct A{float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;};
 ENDHLSL
 Pass {
 Name "Fill" Tags {"LightMode"="UniversalForward"}
 Cull [_Cull] ZWrite On
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 struct V{float4 positionCS:SV_POSITION;float3 normalWS:TEXCOORD1;float2 uv:TEXCOORD0;float3 positionWS:TEXCOORD2;};
 V vert(A i){V o;float3 p=i.positionOS.xyz+i.normalOS*(_Outline*.0025);o.positionWS=TransformObjectToWorld(p);o.positionCS=TransformWorldToHClip(o.positionWS);o.normalWS=TransformObjectToWorldNormal(i.normalOS);o.uv=i.uv;
 // The chapter slime has no texture coordinates. Keep its painted reflection attached as the skin turns.
 if(_CelDomeUV>.5){
   float3 n=normalize(i.normalOS);
   o.uv=n.xz*(.495/(1+max(0.0,n.y)))+.5;
 }
 return o;}
 half4 frag(V i):SV_Target{
 half4 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);clip(c.a-_Cutoff);
 if(_Outline>.5)return half4(.015,.012,.02,1);
 // Cast shadow of the main light (trees, props, her own body): 1 lit, 0 shadowed. Stepped so it reads as a cel band, not a soft gradient.
 float lit=1;
 #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
 float atten=GetMainLight(TransformWorldToShadowCoord(i.positionWS)).shadowAttenuation;
 lit=step(.5,lerp(1.0,atten,_ShadowReceive));
 #endif
 if(_Cel>.5){half4 ilm=SAMPLE_TEXTURE2D(_ILM,sampler_ILM,i.uv);half3 sss=SAMPLE_TEXTURE2D(_SSS,sampler_SSS,i.uv).rgb;
 half light=saturate(dot(normalize(i.normalWS),normalize(float3(-.5,.8,-.5)))*.5+.5);
 half threshold=1-ilm.g;half shade=step(threshold,light)*lit;c.rgb*=lerp(sss,half3(1,1,1),shade);
 c.rgb*=lerp(.15,1,step(.9,ilm.a)); }
 else c.rgb*=lerp(.62,1.0,lit);
 return half4(c.rgb*_Tint.rgb,1);
 }
 ENDHLSL
 }

 Pass {
 Name "FieldInk" Tags {"LightMode"="SRPDefaultUnlit"}
 Cull Front ZWrite Off ZTest LEqual
 HLSLPROGRAM
 #pragma vertex inkVert
 #pragma fragment inkFrag
 struct InkV { float4 positionCS:SV_POSITION; };
 InkV inkVert(A i) {
   InkV o;
   float4 p=TransformObjectToHClip(i.positionOS.xyz);
   float3 n=TransformWorldToViewDir(TransformObjectToWorldNormal(i.normalOS));
   float2 dir=n.xy*rsqrt(max(dot(n.xy,n.xy),.00001));
   float width=_InkAt720*_ScaledScreenParams.x/720.0;
   p.xy+=dir*(2.0*width/_ScaledScreenParams.xy)*p.w;
   o.positionCS=p;
   return o;
 }
 half4 inkFrag(InkV i):SV_Target {
   clip(_InkAt720-.001);
   return half4(.015,.012,.02,1);
 }
 ENDHLSL
 }
 Pass {
 Name "ShadowCaster" Tags {"LightMode"="ShadowCaster"}
 ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
 HLSLPROGRAM
 #pragma vertex sv
 #pragma fragment sf
 #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
 float3 _LightDirection,_LightPosition;
 struct S{float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;};
 S sv(A i){S o;o.uv=i.uv;
 if(_Outline>.5){o.positionCS=float4(2,2,2,1);return o;}
 float3 w=TransformObjectToWorld(i.positionOS.xyz);float3 n=TransformObjectToWorldNormal(i.normalOS);float3 light=_LightDirection;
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
 half4 sf(S i):SV_Target{clip(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).a-_Cutoff);return 0;}
 ENDHLSL
 }
 }
}
