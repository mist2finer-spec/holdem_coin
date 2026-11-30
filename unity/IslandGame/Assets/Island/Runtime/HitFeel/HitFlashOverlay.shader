// skill-vfx-hitfeel-20261129: white hit flash drawn as an extra material slot on a mob renderer (Unity draws an extra slot on the
// last submesh again). Additive, so it lifts any base colour toward white; _FlashColor = 0 adds nothing.
Shader "Island/Hit Flash Overlay" {
 Properties { [HDR] _FlashColor("Flash", Color) = (0,0,0,0) _Rim("Rim share", Range(0,1)) = .3 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" }
  Pass {
   Name "HitFlash"
   Tags { "LightMode"="SRPDefaultUnlit" }
   Blend One One ZWrite Off ZTest LEqual Cull Back
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
   half4 _FlashColor;
   half _Rim;
   CBUFFER_END
   struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
   struct V { float4 positionCS:SV_POSITION; half rim:TEXCOORD0; };
   V vert(A v) {
    V o; float3 p = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(p);
    float3 n = normalize(TransformObjectToWorldNormal(v.normalOS)); float3 e = normalize(GetWorldSpaceViewDir(p));
    o.rim = (half)(1 - saturate(dot(n, e))); return o;
   }
   half4 frag(V i) : SV_Target { return _FlashColor * (1 - _Rim + _Rim * i.rim * 2); }
   ENDHLSL
  }
 }
}
