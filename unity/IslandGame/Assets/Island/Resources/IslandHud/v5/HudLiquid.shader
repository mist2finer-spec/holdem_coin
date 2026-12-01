// HUD liquid motion for the v5 battle HUD orbs and flasks (phone feedback #5, 2026-11-30). UI/Default plus:
//  vertex: the waterline swells (idle), tilts with the hero's run (global sway), and sloshes after a value change
//          (damped oscillation from per-vertex start / A / B written by HudLiquidMesh); glass highlights drift.
//  fragment: slow moving light and a slight shimmer inside the liquid body; a glint along the surface band.
// One material for every layer that uses it; per-vessel data rides in TEXCOORD1/2, so batching is the same as UI/Default.
Shader "Island/UI/HudLiquid"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255

        _ColorMask ("Color Mask", Float) = 15

        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 shape    : TEXCOORD1; // follow weight, span, v follows, square size
                float4 motion   : TEXCOORD2; // slosh start, A, B, layer + phase
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                half4  mask          : TEXCOORD2;
                float2 layer         : TEXCOORD3; // layer id, phase (radians)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;
            float _UIMaskSoftnessX;
            float _UIMaskSoftnessY;
            int _UIVertexColorAlwaysGammaSpace;

            // Set by HudLiquidFx (C#, HudLiquidTuning holds the numbers).
            float _IslandHudLiquidTime;
            float4 _IslandHudLiquidSway;  // tilt, chop
            float4 _IslandHudLiquidSlosh; // decay, frequency, idle amplitude, idle speed
            float4 _IslandHudLiquidLight; // caustic strength, distortion, glass sway, glass pulse

            float Waterline(float s, float weight, float4 motion, float phase)
            {
                float t = _IslandHudLiquidTime;
                float st = t * _IslandHudLiquidSlosh.w;
                float idle = _IslandHudLiquidSlosh.z * (0.55 * sin(2.1 * s + 1.7 * st + phase)
                                                      + 0.30 * sin(-3.4 * s + 2.5 * st + 1.3 * phase)
                                                      + 0.15 * sin(5.9 * s - 3.9 * st + 2.1 * phase));
                float dt = max(t - motion.x, 0.0);
                float angle = _IslandHudLiquidSlosh.y * dt;
                float slosh = exp(-_IslandHudLiquidSlosh.x * dt) * (motion.y * cos(angle) + motion.z * sin(angle));
                // Mostly the first (rocking) mode, plus a little of the third for a livelier crest.
                float profile = 0.85 * sin(1.5707963 * s) + 0.15 * sin(4.712389 * s);
                float chop = _IslandHudLiquidSway.y * (0.6 * sin(9.3 * s + 8.1 * t + phase) + 0.4 * sin(-14.7 * s + 11.3 * t));
                return weight * (idle + _IslandHudLiquidSway.x * s + slosh * profile + chop);
            }

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float layer = floor(v.motion.w + 0.001);
                float phase = frac(v.motion.w) * 6.2831853;
                float size = v.shape.w;
                float2 uv = v.texcoord;
                if (layer > 2.5)
                {
                    float t = _IslandHudLiquidTime;
                    float g = _IslandHudLiquidLight.z;
                    v.vertex.x += size * (g * sin(0.83 * t + phase) - 0.3 * _IslandHudLiquidSway.x);
                    v.vertex.y += size * (0.6 * g * sin(1.21 * t + 2.0 * phase));
                }
                else if (layer > 0.5)
                {
                    float dy = Waterline(v.shape.y, v.shape.x, v.motion, phase);
                    v.vertex.y += dy * size;
                    uv.y += dy * v.shape.z;
                }

                float4 vPosition = UnityObjectToClipPos(v.vertex);
                OUT.worldPosition = v.vertex;
                OUT.vertex = vPosition;

                float2 pixelSize = vPosition.w;
                pixelSize /= abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy));

                float4 clampedRect = clamp(_ClipRect, -2e10, 2e10);
                OUT.texcoord = TRANSFORM_TEX(uv, _MainTex);
                OUT.mask = half4(v.vertex.xy * 2 - clampedRect.xy - clampedRect.zw,
                                 0.25 / (0.25 * half2(_UIMaskSoftnessX, _UIMaskSoftnessY) + abs(pixelSize.xy)));
                OUT.layer = float2(layer, phase);

                if (_UIVertexColorAlwaysGammaSpace && !IsGammaSpace())
                {
                    v.color.rgb = UIGammaToLinear(v.color.rgb);
                }
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float t = _IslandHudLiquidTime;
                float phase = IN.layer.y;
                float body = step(0.5, IN.layer.x) * step(IN.layer.x, 1.5);
                float band = step(1.5, IN.layer.x) * step(IN.layer.x, 2.5);
                float glass = step(2.5, IN.layer.x);

                float2 uv = IN.texcoord;
                // Slow swirl inside the liquid (tiny, so the vessel edge in the art barely moves).
                float2 swirl = float2(sin(uv.y * 9.0 + t * 1.1 + phase), sin(uv.x * 8.0 - t * 0.9 + 1.3 * phase));
                uv += body * swirl * _IslandHudLiquidLight.y;

                half4 color = (tex2D(_MainTex, uv) + _TextureSampleAdd) * IN.color;

                // Moving light lines (caustics) in the body: zero crossings of two warped waves, so the lines wander instead of
                // forming a regular net.
                float2 p = uv * float2(7.0, 6.0);
                float c = sin(p.x + 1.7 * sin(p.y * 0.8 + t * 0.6 + phase) + t * 0.9)
                        + sin(p.y * 1.2 + 1.7 * sin(p.x * 0.9 - t * 0.5) - t * 0.8);
                float ridge = pow(saturate(1.0 - abs(c) * 0.8), 5.0);
                float light = body * _IslandHudLiquidLight.x * (ridge * 1.8 - 0.15);
                // A glint running along the surface band.
                light += band * 0.18 * sin(uv.x * 22.0 - t * 2.6 + phase);
                color.rgb *= 1.0 + light;
                // Glass highlights breathe a little.
                color.a *= 1.0 + glass * _IslandHudLiquidLight.w * sin(1.7 * t + phase);

                #ifdef UNITY_UI_CLIP_RECT
                half2 m = saturate((_ClipRect.zw - _ClipRect.xy - abs(IN.mask.xy)) * IN.mask.zw);
                color.a *= m.x * m.y;
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip (color.a - 0.001);
                #endif

                return color;
            }
        ENDCG
        }
    }
}
