Shader "Underlab/Player Materialize"
{
    Properties
    {
        _MainTex ("Silhouette", 2D) = "white" {}
        _SpriteUV ("Sprite UV rect", Vector) = (0,0,1,1)
        _Aspect ("Width / height", Float) = 1
        _Progress ("Progress", Range(0,1)) = 0
        _OutlineColor ("Outline", Color) = (0.12,0.85,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _SpriteUV;
                float _Aspect;
                float _Progress;
                half4 _OutlineColor;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                return output;
            }

            half Shape(float2 uv)
            {
                float t = _Progress;
                float2 origin = float2(.50, .46);
                float2 p = (uv - origin) * float2(_Aspect, 1);
                float radius = length(p);
                float orbRadius = lerp(.043, .178, smoothstep(.03, .27, t));
                half orb = (1 - smoothstep(orbRadius - .006, orbRadius + .006, radius))
                         * (1 - smoothstep(.27, .44, t));
                float2 sampleUV = _SpriteUV.xy + clamp(uv, .001, .999) * _SpriteUV.zw;
                half sprite = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, sampleUV).a;
                sprite *= all(uv >= 0) && all(uv <= 1);
                float reveal = lerp(-.06, .88, smoothstep(.16, .51, t));
                sprite *= 1 - smoothstep(reveal - .09, reveal + .012, radius);
                return max(sprite, orb);
            }

            half ExpandedShape(float2 uv, float radius, half fill)
            {
                float2 d = radius * float2(rcp(_Aspect), 1);
                half rim = max(max(Shape(uv + float2(d.x, 0)), Shape(uv - float2(d.x, 0))),
                               max(Shape(uv + float2(0, d.y)), Shape(uv - float2(0, d.y))));
                float2 q = d * .7071;
                half diagonal = max(max(Shape(uv + q), Shape(uv - q)),
                                    max(Shape(uv + float2(-q.x, q.y)), Shape(uv + float2(q.x, -q.y))));
                return max(fill, max(rim, diagonal));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half mask = Shape(input.uv);
                half white = mask * (1 - smoothstep(.54, .99, _Progress));
                float width = .014 * (1 - .72 * smoothstep(.62, 1, _Progress));
                half fade = (1 - smoothstep(.56, .97, _Progress)) * _OutlineColor.a;
                half edge = saturate(ExpandedShape(input.uv, width, mask) - mask);
                half haze = saturate(ExpandedShape(input.uv, width * 2.5, mask) - mask);
                half cyan = max(edge * .96, haze * .21) * fade;
                return half4(white.xxx + _OutlineColor.rgb * cyan * (1 - white),
                             white + cyan * (1 - white));
            }
            ENDHLSL
        }
    }
}
