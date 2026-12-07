Shader "GlistPrison/Prison Yard Ground"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(position);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(normal);
                return output;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 sub = frac(p);
                sub = sub * sub * (3 - 2 * sub);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), sub.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), sub.x), sub.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.positionWS.xz;
                float patch = Noise(p * .31) * .75 + Noise(p * 1.3) * .25;
                float grit = Noise(p * 15) * .65 + Noise(p * 46) * .35;
                float path = (1 - smoothstep(1.45, 2.9, abs(p.x - 5) + patch)) * (1 - step(-29, p.y));
                half3 soil = lerp(half3(.24, .19, .13), half3(.39, .32, .22), grit);
                half3 grass = lerp(half3(.17, .24, .10), half3(.31, .35, .15), grit);
                half3 color = lerp(soil, grass, smoothstep(.29, .64, patch) * (1 - path));
                color *= .76 + .24 * saturate(dot(normalize(input.normalWS), normalize(float3(.3, 1, .2))));
                float depth = distance(_WorldSpaceCameraPos.xz, p);
                color = lerp(color, half3(.53, .64, .70), smoothstep(13, 92, depth) * .67);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
