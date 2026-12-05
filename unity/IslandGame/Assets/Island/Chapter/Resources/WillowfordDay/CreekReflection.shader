Shader "Island/Willowford/Creek Reflection"
{
    Properties { [NoScaleOffset] _SkyMap("Clouds and ridges", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-12" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off Offset -1,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "WillowfordSky.hlsl"
            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; };
            Varyings Vert(float3 vertex : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(vertex);
                o.pos = TransformWorldToHClip(o.world);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.world.xz;
                float t = _Time.y;
                half wave1 = sin(dot(p,float2(4.9,1.65)) + t * 1.03);
                half wave2 = sin(dot(p,float2(-2.1,6.3)) - t * 1.32);
                half3 normal = normalize(half3(wave1 * .056 + wave2 * .032, 1, wave2 * .08));
                float3 eye = GetWorldSpaceNormalizeViewDir(i.world);
                float3 ray = reflect(-eye,normal);
                half3 sky = WillowfordSky(ray,t);
                half glint = smoothstep(.93,.995,wave1*.54+wave2*.46);
                half3 water = lerp(half3(.07,.36,.42), sky * half3(.68,.92,.96), .57);
                return half4(water+glint*half3(.29,.29,.20), .18 + .22 * (1-saturate(dot(eye,normal))) + .15*glint);
            }
            ENDHLSL
        }
    }
}
