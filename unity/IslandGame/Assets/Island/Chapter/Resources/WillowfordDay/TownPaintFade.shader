Shader "Island/Willowford/Town Paint Fade"
{
    Properties
    {
        [MainTexture] _BaseMap("Village paint masks", 2D) = "white" {}
        [MainColor] _BaseColor("Base multiplier", Color) = (1,1,1,1)
        _Surface("Surface family", Float) = 0
        _Deep("Deep shadows", Range(0,1)) = 0
        [HideInInspector] _StoneLight("Stone highlight", Vector) = (0,0,0,0)
        [HideInInspector] _StoneShade("Stone shadow multiplier", Vector) = (1,1,1,1)
        [HideInInspector] _Prop("Small prop (stage mute)", Float) = 0
        [HideInInspector] _InkMask("Draws the stage ink", Float) = 0
        [HideInInspector] _OccluderFade("Foreground fade", Float) = 0
        [HideInInspector] _OccluderAlpha("Faded opacity", Float) = .35
        [HideInInspector] _SrcBlend("Source blend", Float) = 5
        [HideInInspector] _DstBlend("Destination blend", Float) = 10
        [HideInInspector] _WriteDepth("Depth write", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        // Only the foremost face of an occluding prop contributes to its translucent colour.
        Pass
        {
            Name "ForegroundDepth"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull [_Cull] ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float3 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
        UsePass "Island/Willowford/Town Paint/TOWNFORWARD"
        UsePass "Island/Willowford/Town Paint/SHADOWCASTER"
    }
}
