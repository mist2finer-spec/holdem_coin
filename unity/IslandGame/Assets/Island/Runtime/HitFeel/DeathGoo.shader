// hitfeel-death-20261130: goo drops of a popped mob (MobDeathVfx). Alpha-blended round drop with a soft top-left highlight and a darker
// rim, so it reads as a wet blob (not a glow) on the grass. Particle vertex colour = goo colour and fade.
Shader "Island/Death Goo" {
 Properties { _Highlight("Highlight", Float) = .55 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
  Pass {
   Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float _Highlight;
   CBUFFER_END
   struct A { float4 positionOS:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
   struct V { float4 positionCS:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
   V vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.color = v.color; o.uv = v.uv; return o; }
   half4 frag(V i) : SV_Target {
    float2 c = i.uv * 2 - 1; float d = length(c);
    half edge = saturate((1 - d) * 9);
    float h = saturate(1 - length(c - float2(-.32, .34)) * 2.6);
    half3 rgb = i.color.rgb * (.62 + .38 * (1 - d * d)) + h * h * _Highlight;
    return half4(rgb, edge * i.color.a);
   }
   ENDHLSL
  }
 }
}
