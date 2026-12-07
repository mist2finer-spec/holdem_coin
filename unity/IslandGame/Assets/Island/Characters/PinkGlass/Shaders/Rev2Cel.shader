// U1 (phone feedback #3, 2026-11-30): a ShadowCaster pass (the hero had none, so she cast no shadow and only the contact disc showed)
// and the main light's cast shadow taken into the cel band (_ShadowReceive: 0 = off, 1 = a shadowed pixel takes the SSS shade colour).
// Outline materials (_Outline 1) cast nothing: their vertices are moved outside the clip volume in the shadow pass.
Shader "LocalRev2/Cel" {
 Properties {
 _BaseMap("Base",2D)="white"{} _ILM("ILM",2D)="white"{} _SSS("Shadow",2D)="white"{}
 _Tint("Tint",Color)=(1,1,1,1) _Cel("Cel",Float)=1 _Outline("Outline",Float)=0 _Cutoff("Alpha",Float)=0.01 _Cull("Cull",Float)=0
 _ShadowReceive("Receive shadows",Range(0,1))=1
 _OutlineWorld("Outline width in world metres (0 = object-space _Outline x 0.0025)",Float)=0
 _OutlinePx("Outline minimum width in px of the phone battle view (1722 px tall; 0 = world width only)",Float)=0
 _OutlineInk("Outline colour: 0 flat ink, 1 darkened base colour",Range(0,1))=0
 [ToggleUI] _CelDomeUV("Dome paint from object-space normals",Float)=0
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
 HLSLINCLUDE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);TEXTURE2D(_ILM);SAMPLER(sampler_ILM);TEXTURE2D(_SSS);SAMPLER(sampler_SSS);
 CBUFFER_START(UnityPerMaterial)
 float4 _Tint;float _Cel;float _Outline;float _Cutoff;float _Cull;float _ShadowReceive;float _CelDomeUV;float _OutlineWorld;float _OutlinePx;float _OutlineInk;
 CBUFFER_END
 struct A{float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;};
 ENDHLSL
 Pass {
 Tags {"LightMode"="SRPDefaultUnlit"}
 Cull [_Cull] ZWrite On
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 struct V{float4 positionCS:SV_POSITION;float3 normalWS:TEXCOORD1;float2 uv:TEXCOORD0;float3 positionWS:TEXCOORD2;};
 // Figure-layer line (look pass 2026-12-06): the hull is pushed in screen space so it is never thinner than _OutlinePx on the phone
 // battle view (1170x2532, battle rect 574/844 = 1722 px tall), whatever the camera distance; the world width wins when it is wider.
 static const float OutlineReferencePx=1722;
 float4 OutlineMinPx(A i,float4 hull){
  float4 c=TransformWorldToHClip(TransformObjectToWorld(i.positionOS.xyz));
  float aspect=_ScreenParams.x/_ScreenParams.y;
  float2 n=mul((float3x3)GetWorldToHClipMatrix(),TransformObjectToWorldNormal(i.normalOS)).xy*float2(aspect,1);
  float len=length(n);if(len<1e-5)return hull;
  float2 dir=n/len;
  float have=dot((hull.xy/hull.w-c.xy/c.w)*float2(aspect,1),dir);
  float want=2*_OutlinePx/OutlineReferencePx;
  if(have>=want)return hull;
  c.xy+=dir*float2(1/aspect,1)*want*c.w;
  return c;}
 V vert(A i){V o;float3 p=i.positionOS.xyz+i.normalOS*(_Outline*.0025);o.positionWS=TransformObjectToWorld(p);
 // Chapter monsters (colour stage 2 A): one world width whatever their import scale, matched to PG on screen.
 if(_Outline>.5&&_OutlineWorld>0)o.positionWS=TransformObjectToWorld(i.positionOS.xyz)+normalize(TransformObjectToWorldNormal(i.normalOS))*_OutlineWorld;
 o.positionCS=TransformWorldToHClip(o.positionWS);o.normalWS=TransformObjectToWorldNormal(i.normalOS);o.uv=i.uv;
 if(_Outline>.5&&_OutlinePx>0)o.positionCS=OutlineMinPx(i,o.positionCS);
 // The chapter slime has no texture coordinates. Keep its painted reflection attached as the skin turns.
 if(_CelDomeUV>.5){
   float3 n=normalize(i.normalOS);
   o.uv=n.xz*(.495/(1+max(0.0,n.y)))+.5;
 }
 return o;}
 half4 frag(V i):SV_Target{
 half4 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);clip(c.a-_Cutoff);
 // Line colour: flat ink, or (REV2) the part's own colour darkened towards violet.
 if(_Outline>.5)return half4(lerp(half3(.015,.012,.02),c.rgb*half3(.30,.26,.34),_OutlineInk),1);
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
