Shader "Island/Chapter Hitbox Overlay" {
    SubShader {
        Tags { "Queue"="Transparent+70" "RenderType"="Transparent" }
        Pass {
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Vertex { float4 position : POSITION; half4 color : COLOR; };
            struct Varying { float4 position : SV_POSITION; half4 color : COLOR; };
            Varying vert(Vertex v) {
                Varying o; o.position = UnityObjectToClipPos(v.position); o.color = v.color; return o;
            }
            half4 frag(Varying i) : SV_Target { return i.color; }
            ENDHLSL
        }
    }
}
