Shader "GlistPrison/Corridor Day Sky"
{
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(float3 position : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(position);
                output.direction = position;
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
                float3 dir = normalize(input.direction);
                float height = max(dir.y, 0);
                half3 sky = lerp(half3(.56, .73, .93), half3(.12, .37, .71),
                    pow(saturate(height * 1.65), .46));
                float2 p = dir.xz * (2.1 / max(.11, height + .14)) + float2(4.7, 2.1);
                float cloud = Noise(p) * .55 + Noise(p * 2.11 + 3.8) * .27
                    + Noise(p * 4.22 + 7.1) * .12 + Noise(p * 8.44) * .06;
                float cloudMask = smoothstep(.49, .72, cloud) * smoothstep(.005, .07, height);
                sky = lerp(sky, half3(.84, .89, .95), cloudMask * .92);
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
