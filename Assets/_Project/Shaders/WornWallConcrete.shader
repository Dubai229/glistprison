Shader "GlistPrison/Worn Wall Concrete"
{
    Properties
    {
        _BaseMap ("Concrete Color (sRGB)", 2D) = "white" {}
        _BaseColor ("Color Multiplier", Color) = (0.8,0.8,0.8,1)
        [Normal] _NormalMap ("Concrete Normal", 2D) = "bump" {}
        _RoughnessMap ("Roughness (Linear)", 2D) = "gray" {}
        _HeightMap ("Height (Linear)", 2D) = "gray" {}
        _MetersPerRepeat ("Texture Coverage (Meters)", Range(0.5,6)) = 2
        _TextureContrast ("Concrete Grain Contrast", Range(0,1)) = 1
        _WearStrength ("Large Worn Patches", Range(0,1)) = 1
        _NormalStrength ("Surface Relief", Range(0,2)) = 0.65
        _DetailStrength ("Fine Relief", Range(0,0.5)) = 0.12
        _ParallaxDepth ("Parallax Depth (Meters)", Range(0,0.02)) = 0.005
        _RoughnessMin ("Polished Roughness", Range(0.04,0.8)) = 0.08
        _RoughnessMax ("Worn Roughness", Range(0.1,1)) = 0.65
        _Wetness ("Damp Surface Coat", Range(0,1)) = 0.35
        _JointSpacing ("Construction Cut Spacing (Meters, 0 = Off)", Float) = 0
        _JointWidth ("Construction Cut Width (Meters)", Range(0.001,0.02)) = 0.004
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _Surface ("Surface", Float) = 0
        [HideInInspector] _Cutoff ("Cutoff", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        LOD 350
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
        TEXTURE2D(_RoughnessMap); SAMPLER(sampler_RoughnessMap);
        TEXTURE2D(_HeightMap); SAMPLER(sampler_HeightMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _MetersPerRepeat;
            half _TextureContrast, _WearStrength;
            half _NormalStrength, _DetailStrength;
            float _ParallaxDepth;
            half _RoughnessMin, _RoughnessMax, _Wetness;
            float _JointSpacing, _JointWidth;
            float _Cull, _Surface, _Cutoff;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 lightmapUV : TEXCOORD1;
            float2 dynamicLightmapUV : TEXCOORD2;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half fog : TEXCOORD2;
            float2 lightmapUV : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };
        Varyings ConcreteVertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
            output.positionCS = positions.positionCS;
            output.positionWS = positions.positionWS;
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.fog = ComputeFogFactor(positions.positionCS.z);
            output.lightmapUV = input.lightmapUV * unity_LightmapST.xy + unity_LightmapST.zw;
            return output;
        }

        // Dominant-axis world projection keeps concrete at a consistent physical scale.
        float2 SurfaceUV(float3 p, float3 view, float3 n)
        {
            float3 a=abs(n);
            return (a.y > max(a.x,a.z) ? p.xz : a.x>a.z ? p.zy : p.xy)/max(_MetersPerRepeat,.1);
        }
        half3 SurfaceNormal(float2 uv, half3 n)
        {
            half3 t=UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap,sampler_NormalMap,uv),_NormalStrength);
            half3 a=abs(n);
            if(a.y>max(a.x,a.z)) return normalize(n+half3(t.x,0,t.y));
            if(a.x>a.z) return normalize(n+half3(0,t.y,t.x));
            return normalize(n+half3(t.x,t.y,0));
        }
        half3 WallAlbedo(float3 p, half3 n, float2 uv)
        {
            half3 raw=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
            half grey=dot(raw,half3(.2126,.7152,.0722));
            grey=lerp(.5,grey,_TextureContrast);
            half macro=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv*.27+float2(.37,.19)).r;
            half wear=lerp(.72,1.08,smoothstep(.22,.62,macro));
            wear=lerp(1,wear,_WearStrength);
            half3 c=grey*wear*_BaseColor.rgb;
            half grain=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv*3.71).r;
            half stripe=step(1.05,p.y)*step(p.y,1.43)*step(abs(n.y),.5)*smoothstep(.20,.42,grain);
            return lerp(c,c*half3(1.42,.96,.20),stripe*.87);
        }
        half JointMask(float3 positionWS)
        {
            if (_JointSpacing < 0.1) return 0;
            float2 coordinate = positionWS.xz / _JointSpacing;
            float2 distance = min(frac(coordinate), 1 - frac(coordinate)) * _JointSpacing;
            float edge = min(distance.x, distance.y);
            float antialias = max(fwidth(edge), 0.0001);
            return 1 - smoothstep(_JointWidth * 0.5, _JointWidth * 0.5 + antialias, edge);
        }
        ENDHLSL

        Pass
        {
            Name "ConcreteForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ConcreteVertex
            #pragma fragment ConcreteFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #define _CLEARCOAT 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half4 ConcreteFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float2 uv = SurfaceUV(input.positionWS, view, input.normalWS);
                half roughSample = saturate((SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).r-.2)*2.2);
                half roughness = lerp(_RoughnessMin, _RoughnessMax, roughSample);
                half joint = JointMask(input.positionWS);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = WallAlbedo(input.positionWS,input.normalWS,uv);
                surface.albedo *= lerp(1, 0.45, joint);
                surface.metallic = 0;
                surface.specular = half3(0.04,0.04,0.04);
                surface.smoothness = lerp(1 - roughness, 0.2, joint);
                surface.normalTS = half3(0,0,1);
                surface.occlusion = lerp(1, 0.75, joint);
                surface.alpha = 1;
                surface.clearCoatMask = _Wetness * (1 - roughSample) * (1 - joint);
                surface.clearCoatSmoothness = 0.92;

                InputData lighting = (InputData)0;
                lighting.positionWS = input.positionWS;
                lighting.positionCS = input.positionCS;
                lighting.normalWS = SurfaceNormal(uv,input.normalWS);
                lighting.viewDirectionWS = view;
                lighting.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #if defined(LIGHTMAP_ON)
                    lighting.bakedGI = SampleLightmap(input.lightmapUV, lighting.normalWS);
                #else
                    lighting.bakedGI = SampleSH(lighting.normalWS);
                #endif
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                lighting.shadowMask = half4(1,1,1,1);
                lighting.vertexLighting = VertexLighting(input.positionWS, lighting.normalWS);
                half4 color = UniversalFragmentPBR(lighting, surface);
                color.rgb = MixFog(color.rgb, input.fog);
                return color;
            }
            ENDHLSL
        }
        Pass
        {
            Name "ConcreteDepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ConcreteVertex
            #pragma fragment ConcreteDepthNormal
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 ConcreteDepthNormal(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = SurfaceUV(input.positionWS, GetWorldSpaceNormalizeViewDir(input.positionWS), input.normalWS);
                float3 normalWS = SurfaceNormal(uv,input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(normalWS) * 0.5 + 0.5;
                    return half4(PackFloat2To888(saturate(oct)), 0);
                #else
                    return half4(normalWS, 0);
                #endif
            }
            ENDHLSL
        }
        Pass
        {
            Name "ConcreteMeta"
            Tags { "LightMode"="Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ConcreteMetaVertex
            #pragma fragment ConcreteMetaFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            Varyings ConcreteMetaVertex(Attributes input)
            {
                Varyings output=(Varyings)0;
                output.positionCS=UnityMetaVertexPosition(input.positionOS.xyz,input.lightmapUV,input.dynamicLightmapUV);
                output.positionWS=TransformObjectToWorld(input.positionOS.xyz); output.normalWS=TransformObjectToWorldNormal(input.normalOS);
                return output;
            }
            half4 ConcreteMetaFragment(Varyings input):SV_Target
            {
                MetaInput meta=(MetaInput)0;
                float2 uv=SurfaceUV(input.positionWS,0,input.normalWS);
                meta.Albedo=WallAlbedo(input.positionWS,input.normalWS,uv);
                return MetaFragment(meta);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
