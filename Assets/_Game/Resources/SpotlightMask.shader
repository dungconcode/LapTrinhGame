Shader "Underlab/UI/SpotlightMask"
{
    Properties { [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Hole ("Hole (screen pixels)", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Varyings { float4 position : SV_POSITION; float4 screen : TEXCOORD0; };
            float4 _Hole;
            float _Pulse;
            Varyings vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(vertex);
                o.screen = ComputeScreenPos(o.position);
                return o;
            }
            fixed4 frag(Varyings i) : SV_Target
            {
                float2 p = i.screen.xy / i.screen.w * _ScreenParams.xy;
                float radius = min(9.0, min(_Hole.z, _Hole.w));
                float2 q = abs(p - _Hole.xy) - _Hole.zw + radius;
                float d = length(max(q,0)) + min(max(q.x,q.y),0) - radius;
                if (d < 0) return fixed4(0,0,0,0);
                if (d < 2) return fixed4(1,.80,.34,_Pulse);
                return fixed4(0,0,0,195.0/255.0);
            }
            ENDCG
        }
    }
}
