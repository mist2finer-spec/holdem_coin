// FIX (user 2026-11-30): translucent twin of "Island/Source/Leaf", swapped in only while the tree is faded in front of the hero
// (OccluderFadeMaterials copies the leaf material onto this shader). Depth-only pass first (SRPDefaultUnlit), then the leaf colour
// blended on the front-most leaves only; same wind, colours and alpha cut (SourceLeaf.hlsl); the shadow stays whole.
Shader "Island/Source/Leaf Occluder" {
 Properties { _MainTex("Source LSAB",2D)="white"{} _LeafColor("Leaf",Color)=(.15,.28,.07,1) _LeafColor2("Leaf 2",Color)=(.3,.43,.1,1) _BranchColor("Branch",Color)=(.45,.35,.2,1) _AOColor("AO",Color)=(.07,.13,.04,1) _CutOff("Cutoff",Float)=.3
  _OccluderFade("Occluder fade",Range(0,1))=0 _OccluderAlpha("Faded alpha",Range(0,1))=.35 }
 SubShader{Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent"} Cull Off
 HLSLINCLUDE
 #include "Assets/Island/SourceEnvironment/SourceLeaf.hlsl"
 ENDHLSL
 Pass{ Name "OccluderDepth" Tags{"LightMode"="SRPDefaultUnlit"} ZWrite On ZTest LEqual ColorMask 0
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment CutFrag
 #pragma multi_compile_instancing
 ENDHLSL }
 Pass{ Name "Forward" Tags{"LightMode"="UniversalForward"} ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment FadeFrag
 #pragma multi_compile_instancing
 #pragma multi_compile_fog
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
 #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM
 ENDHLSL }
 Pass{Name "ShadowCaster" Tags{"LightMode"="ShadowCaster"} ZWrite On ZTest LEqual ColorMask 0
 HLSLPROGRAM
 #pragma vertex ShadowVert
 #pragma fragment CutFrag
 #pragma multi_compile_instancing
 #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
 ENDHLSL}
 }
}
