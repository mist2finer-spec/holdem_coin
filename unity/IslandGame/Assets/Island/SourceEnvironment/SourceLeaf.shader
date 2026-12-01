// Leaf of the source trees. Body in SourceLeaf.hlsl, shared with the translucent twin "Island/Source/Leaf Occluder".
Shader "Island/Source/Leaf" {
 Properties { _MainTex("Source LSAB",2D)="white"{} _LeafColor("Leaf",Color)=(.15,.28,.07,1) _LeafColor2("Leaf 2",Color)=(.3,.43,.1,1) _BranchColor("Branch",Color)=(.45,.35,.2,1) _AOColor("AO",Color)=(.07,.13,.04,1) _CutOff("Cutoff",Float)=.3 }
 SubShader{Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest"} Cull Off
 HLSLINCLUDE
 #include "Assets/Island/SourceEnvironment/SourceLeaf.hlsl"
 ENDHLSL
 Pass{ Name "Forward" Tags{"LightMode"="UniversalForward"}
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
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
