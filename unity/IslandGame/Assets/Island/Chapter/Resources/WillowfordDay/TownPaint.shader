Shader "Island/Willowford/Town Paint"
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
        [HideInInspector] _SrcBlend("Source blend", Float) = 1
        [HideInInspector] _DstBlend("Destination blend", Float) = 0
        [HideInInspector] _WriteDepth("Depth write", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" "IslandOccluderTwin"="Island/Willowford/Town Paint Fade" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _StoneLight, _StoneShade;
                half _Surface, _Deep, _OccluderFade, _OccluderAlpha, _Prop, _InkMask;
            CBUFFER_END
            // Colour stage 2 globals (WillowfordStageLook; all 0 = the current look).
            // B: _IslandStageRule 1 = big faces, blue shade, muted props. _IslandStageInk = ink width in metres (0 = no ink).
            // C: _IslandStageLightOn 1 = the lit side takes the shared key colour _IslandStageLight (+ optional grade).
            half _IslandStageRule, _IslandStagePropMute, _IslandStageLightOn;
            float _IslandStageInk;
            half4 _IslandStageInkColor, _IslandStageLight, _IslandStageGrade;
        ENDHLSL
        Pass
        {
            Name "TOWNFORWARD"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_WriteDepth]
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

            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
            };
            Varyings Vert(float3 pos : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(pos);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.uv = TRANSFORM_TEX(uv, _BaseMap);
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }

            // Group small variations from the village's own paint into local value shapes.
            // Keep fractional coverage between shapes at a distance.
            half PaintValue(half y, half steps)
            {
                half v = saturate(y) * steps;
                half aa = clamp(fwidth(v), .08h, .48h);
                half grouped = (floor(v) + smoothstep(.5h-aa, .5h+aa, frac(v))) / steps;
                return lerp(y, grouped, lerp(.50h + .18h * _Deep, .90h, _IslandStageRule));
            }

            void Palette(half3 c, out half3 base, out half3 sss)
            {
                half y = dot(c, half3(.26h,.58h,.16h));
                half v = PaintValue(y, lerp(15.0h, 6.0h, _IslandStageRule));
                // Retain the original locations of tiles, mortar, roof ridges and clothing panels.
                // Warm timber and neutral slates get independent highlights and ink hues.
                half3 detail = c - y;
                base = saturate(v * 1.09h + .025h + detail * half3(1.24h,1.12h,1.18h) * (1 - .45h * _IslandStageRule));
                half warmth = smoothstep(.002h,.10h,c.r-c.b);
                base += lerp(half3(-.024h,.001h,.047h),half3(.035h,.006h,-.022h),warmth);
                sss = lerp(half3(.58h,.66h,.83h),half3(.68h,.54h,.68h),warmth);
                // Stage rule: every building shade leans to the same blue (warm timber only a little violet).
                sss = lerp(sss, lerp(half3(.55h,.63h,.86h),half3(.63h,.60h,.83h),warmth), _IslandStageRule);

                if (_Surface > .5h && _Surface < 2.5h)
                {
                    // Ochre joints, sun-warmed limestone, and sage grass use different swatches.
                    half grass = _Surface < 1.5h ? smoothstep(.002h,.052h,c.g-c.r) * smoothstep(.105h,.195h,c.g-c.b) : 0;
                    half sand = saturate((v-.27h)*2.22h);
                    half3 stone = lerp(half3(.40h,.27h,.275h),half3(.89h,.785h,.625h),sand);
                    // Slight clay and blue-slate variation is visible in the paving without
                    // treating a greenish grey individual stone as grass.
                    stone += detail * .33h;
                    half coolStone = (1-smoothstep(.035h,.13h,c.r-c.b)) * smoothstep(.37h,.60h,v);
                    stone += half3(-.030h,.006h,.041h) * coolStone;
                    half3 sage = lerp(half3(.17h,.275h,.22h),half3(.49h,.585h,.35h),saturate((v-.25h)*2.24h));
                    base = lerp(stone,sage,grass);
                    sss = lerp(half3(.68h,.59h,.76h),half3(.51h,.65h,.72h),grass);
                    if (_StoneLight.a > .5h)
                    {
                        base = _StoneLight.rgb * (.92h + .14h*v);
                        sss = _StoneShade.rgb;
                    }
                }
                else if (_Surface > 2.5h && _Surface < 3.5h)
                {
                    half ripple = smoothstep(.43h,.64h,v);
                    base = lerp(half3(.10h,.38h,.39h),half3(.32h,.67h,.63h),ripple);
                    sss = half3(.49h,.69h,.82h);
                }
                else if (_Surface > 3.5h && _Surface < 4.5h)
                {
                    // Separate bark from yellow-green leaves in the shared tree atlas.
                    half leaf = smoothstep(-.09h,-.018h,c.g-c.r) * smoothstep(.018h,.10h,c.g-c.b);
                    half3 foliage = lerp(half3(.16h,.285h,.23h),half3(.62h,.68h,.35h),saturate((v-.19h)*1.92h));
                    base = lerp(base,foliage,leaf);
                    sss = lerp(sss,half3(.50h,.65h,.74h),leaf);
                }
                else if (_Surface > 4.5h)
                {
                    half skinOrCloth = smoothstep(.06h,.20h,c.r-c.b) * smoothstep(.40h,.63h,y);
                    base = lerp(base,saturate(base*half3(1.045h,1.01h,1.035h)+.024h),skinOrCloth);
                    sss = lerp(half3(.58h,.61h,.82h),half3(.80h,.62h,.71h),skinOrCloth);
                }
                sss *= lerp(half3(1,1,1),half3(.86h,.84h,.94h),_Deep);
                half luma = dot(base,half3(.26h,.58h,.16h));
                base = saturate(base + (base - luma) * (.06h + .15h*_Deep) * (1 - .5h * _IslandStageRule));
                // Stage rule: small props give up some saturation so PG stays in front of them.
                base = lerp(base, dot(base,half3(.26h,.58h,.16h)).xxx, _Prop * _IslandStagePropMute * _IslandStageRule);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 paint = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb * _BaseColor.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    paint = LinearToSRGB(paint);
                #endif
                half3 base, sss;
                Palette(paint,base,sss);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.world));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(i.world);
                #endif
                Light key = GetMainLight(shadowCoord);
                half facing = dot(normalize(i.normal),key.direction);
                half width = max(.035h - .016h*_Deep, min(.13h,fwidth(facing)));
                half local = smoothstep(.40h-width,.40h+width,facing);
                half cast = smoothstep(.48h,.62h,key.shadowAttenuation);
                // C: the lit side takes the shared key colour (the field key light), the shade keeps its own colour.
                half3 lit = _IslandStageLightOn > .5h ? _IslandStageLight.rgb : half3(1,1,1);
                half3 color = base * lerp(sss,lit,local*cast);
                if (_IslandStageLightOn > .5h)
                {
                    half luma = dot(color,half3(.26h,.58h,.16h));
                    color = lerp(luma.xxx, color, _IslandStageGrade.x);
                    color = saturate((color - .5h) * _IslandStageGrade.y + .5h);
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                    color = SRGBToLinear(color);
                #endif
                #ifdef _LIGHT_COOKIES
                    color *= SampleMainLightCookie(i.world);
                #endif
                return half4(MixFog(color,i.fog),lerp(1.0h,_OccluderAlpha,saturate(_OccluderFade)));
            }
            ENDHLSL
        }
        Pass
        {
            // B: thin navy ink (inverted hull pushed out in world metres) on buildings, props and residents.
            Name "TOWNINK"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front ZWrite On
            HLSLPROGRAM
            #pragma vertex InkVert
            #pragma fragment InkFrag
            #pragma multi_compile_fog
            struct InkVaryings { float4 clip : SV_POSITION; half fog : TEXCOORD0; };
            InkVaryings InkVert(float3 pos : POSITION, float3 normal : NORMAL)
            {
                InkVaryings o;
                float width = _IslandStageInk * _InkMask;
                float3 world = TransformObjectToWorld(pos) + normalize(TransformObjectToWorldNormal(normal)) * width;
                o.clip = width > 0 ? TransformWorldToHClip(world) : float4(2,2,2,1);
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 InkFrag(InkVaryings i) : SV_Target { return half4(MixFog(_IslandStageInkColor.rgb, i.fog), 1); }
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
