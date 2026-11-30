// skill-vfx-hitfeel-20261129: kill burst particles (glow quads and shard meshes). Additive vertex colour x _Intensity (particle colours
// are 8 bit, so the HDR lift is here). _Soft = 1: round soft quad (glow); 0: flat (shards).
Shader "Island/Hit Burst" {
 Properties { _Intensity("Intensity", Float) = 2 _Soft("Soft", Float) = 1 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
  Pass {
   Blend SrcAlpha One ZWrite Off Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float _Intensity;
   float _Soft;
   CBUFFER_END
   struct A { float4 positionOS:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
   struct V { float4 positionCS:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
   V vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.color = v.color; o.uv = v.uv; return o; }
   half4 frag(V i) : SV_Target {
    float d = length(i.uv * 2 - 1); float soft = saturate(1 - d); soft = soft * soft * (1 + soft);
    half a = i.color.a * lerp(1, soft, _Soft);
    return half4(i.color.rgb * _Intensity, a);
   }
   ENDHLSL
  }
 }
}
