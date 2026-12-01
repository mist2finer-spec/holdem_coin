// U1 (phone feedback #2, 2026-11-30) / DUST2 (2026-11-30): foot / landing / dash dust. Each particle is a SMOKE SHRED, not a disc
// (user: "still a round model"): its silhouette is cut out of a tiling noise texture (_NoiseTex, made by DustNoiseTexture), domain
// warped and scrolled over the particle's life so the edge keeps creeping like grass in wind. Two flat cel tones: a denser core where
// the noise is thick, a lighter rim. Dissolve: the cut threshold rises with age, so the shred tears along the noise and thins away
// instead of shrinking or fading as a disc. Age and a stable per-particle seed come in TEXCOORD0.zw (particle vertex streams).
Shader "Island/Field Dust" {
 Properties {
  _NoiseTex("Shred noise",2D)="gray"{}
  _Rim("Rim opacity",Range(0,1))=.5 _Shade("Core shade",Range(0,1))=.9 _Edge("Core above the cut",Range(0,.5))=.16
  _Fill("Fill at birth",Range(0,1))=.55 _Eat("Dissolve amount",Range(0,2))=.65 _Warp("Edge warp",Range(0,1))=.28
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
  Pass {
   Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_NoiseTex);SAMPLER(sampler_NoiseTex);
   CBUFFER_START(UnityPerMaterial)
   float4 _NoiseTex_ST;float _Rim,_Shade,_Edge,_Fill,_Eat,_Warp;
   CBUFFER_END
   struct A { float4 positionOS:POSITION; half4 color:COLOR; float4 uv:TEXCOORD0; };
   struct V { float4 positionCS:SV_POSITION; half4 color:COLOR; float4 uv:TEXCOORD0; half fog:TEXCOORD1; };
   V vert(A v){ V o; o.positionCS=TransformObjectToHClip(v.positionOS.xyz); o.color=v.color; o.uv=v.uv; o.fog=ComputeFogFactor(o.positionCS.z); return o; }
   float N(float2 uv){ return SAMPLE_TEXTURE2D(_NoiseTex,sampler_NoiseTex,uv).r; }
   half4 frag(V i):SV_Target{
    float2 uv=i.uv.xy,p=uv*2-1;float age=i.uv.z,seed=i.uv.w;float2 o=float2(seed*7.13,seed*3.71);
    // Domain warp: a slow, coarse noise bends where the detail noise is read; both drift over the life (the "alive" wobble).
    float2 warp=float2(N(uv*.45+o+age*.12),N(uv*.45+o.yx+float2(.5,.5)-age*.1))-.5;
    float2 q=uv+warp*_Warp;
    float dens=N(q*.9+o+float2(0,-age*.35))*.62+N(q*2.1-o+float2(age*.2,0))*.38;
    // Kept where the noise is thick and near the middle; the threshold rises with age, so the cut eats in along the noise.
    float r=length(p+warp*.5);float progress=smoothstep(.12,1,age);
    float cut=dens*1.3+(1-r)*.85-1.35+_Fill-progress*_Eat;
    float w=fwidth(cut)*1.2+1e-4;
    half alive=smoothstep(-w,w,cut)*(1-smoothstep(.82,1,length(p)));
    half core=smoothstep(_Edge-w,_Edge+w,cut);
    half alpha=i.color.a*alive*lerp(_Rim,1,core);
    half3 rgb=i.color.rgb*lerp(1,_Shade,core);
    return half4(MixFog(rgb,i.fog),alpha);
   }
   ENDHLSL
  }
 }
}
