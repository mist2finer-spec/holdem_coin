Shader "Island/Willowford/Air Brushes"
{
    Properties
    {
        [MainTexture] _MainTex("Brush atlas", 2D)="white" {}
        [MainColor] _Tint("Tint",Color)=(1,1,1,1)
        _WingSpeed("Wing beats",Float)=0
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Destination blend",Float)=10
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha [_DstBlend]
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _Tint;
            float _WingSpeed;
            CBUFFER_END
            struct Input {float3 pos:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR;};
            struct Varyings {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR;};
            Varyings Vert(Input v)
            {
                Varyings o; o.pos=TransformObjectToHClip(v.pos); o.uv=v.uv; o.color=v.color*_Tint; return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 uv=i.uv;
                if (_WingSpeed>0) uv.x=(uv.x-.5)/( .39+.61*abs(sin(_Time.y*_WingSpeed)) )+.5;
                half inside=step(0,uv.x)*step(uv.x,1);
                half4 brush=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,saturate(uv)*_MainTex_ST.xy+_MainTex_ST.zw);
                brush.a*=inside;
                return brush*i.color;
            }
            ENDHLSL
        }
    }
}
