Shader "Island/Willowford/Day Sky"
{
    Properties { [NoScaleOffset] _SkyMap("Clouds and ridges", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "WillowfordSky.hlsl"
            float4 _TownSunDirection;
            struct Varyings { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings Vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(vertex.xyz);
                o.dir = vertex.xyz;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                half3 sky = WillowfordSky(dir, _Time.y);
                float d = max(0, 1 - dot(dir, normalize(_TownSunDirection.xyz)));
                half halo = exp2(-d * 85) * .24 + exp2(-d * 2100) * .43;
                return half4(sky + halo * half3(1,.89,.62),1);
            }
            ENDHLSL
        }
    }
}
