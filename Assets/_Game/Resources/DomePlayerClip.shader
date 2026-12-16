Shader "Underlab/DomePlayerClip"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            sampler2D _DomeMask;
            float4x4 _WorldToDome;
            float4 _DomeRect;

            struct DomeVertex
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 maskUV : TEXCOORD1;
            };

            DomeVertex Vert(appdata_t input)
            {
                v2f sprite = SpriteVert(input);
                DomeVertex output;
                output.vertex = sprite.vertex;
                output.color = sprite.color;
                output.uv = sprite.texcoord;
                float4 world = mul(unity_ObjectToWorld, UnityFlipSprite(input.vertex.xyz, _Flip));
                output.maskUV = (mul(_WorldToDome, world).xy - _DomeRect.xy) * _DomeRect.zw;
                return output;
            }

            fixed4 Frag(DomeVertex input) : SV_Target
            {
                float2 uv = input.maskUV;
                clip(min(min(uv.x, 1 - uv.x), min(uv.y, 1 - uv.y)));
                clip(tex2D(_DomeMask, uv).a - 0.5);
                fixed4 color = SampleSpriteTexture(input.uv) * input.color;
                color.rgb *= color.a;
                return color;
            }
            ENDCG
        }
    }
}
