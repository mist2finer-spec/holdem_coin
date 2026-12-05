Shader "Island/Willowford/Resident"
{
    Properties
    {
        [MainTexture] _BaseMap("Village palette",2D)="white" {}
        [MainColor] _BaseColor("Tint",Color)=(1,1,1,1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull",Float)=2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            CBUFFER_END
            struct Varyings {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; half3 normal:TEXCOORD2; half fog:TEXCOORD3;};
            Varyings Vert(float3 pos:POSITION, float3 normal:NORMAL, float2 uv:TEXCOORD0)
            {
                Varyings o; o.world=TransformObjectToWorld(pos);o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(normal);o.uv=TRANSFORM_TEX(uv,_BaseMap);o.fog=ComputeFogFactor(o.pos.z);return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                Light key=GetMainLight(TransformWorldToShadowCoord(i.world),i.world,half4(1,1,1,1));
                half3 n=normalize(i.normal);
                half3 fill=lerp(half3(.40,.38,.36),half3(.78,.80,.79),saturate(n.y*.5+.5));
                // Reuse the town shadow map. This direct term gives residents 0.33 units of the 1.26-unit key.
                half3 light=fill+key.color*(.33/1.26)*saturate(dot(n,key.direction))*key.shadowAttenuation;
                half3 albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
                return half4(MixFog(albedo*light,i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull [_Cull] ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex Cast
            #pragma fragment Depth
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 Cast(float3 pos:POSITION, float3 normal:NORMAL):SV_POSITION
            {
                float3 worldPos=TransformObjectToWorld(pos);
                float3 biased=ApplyShadowBias(worldPos,TransformObjectToWorldNormal(normal),_LightDirection);
                return ApplyShadowClamping(TransformWorldToHClip(biased));
            }
            half4 Depth():SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            Cull [_Cull] ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex VertDepth
            #pragma fragment FragDepth
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 VertDepth(float3 pos:POSITION):SV_POSITION { return TransformObjectToHClip(pos); }
            half4 FragDepth():SV_Target { return 0; }
            ENDHLSL
        }
    }
}
