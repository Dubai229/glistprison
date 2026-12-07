Shader "GlistPrison/Worn Pipe Steel"
{
    Properties
    {
        _BaseMap("Steel Albedo",2D)="white"{}
        _BaseColor("Color Multiplier",Color)=(1.35,1.4,1.45,1)
        [Normal] _NormalMap("Micro Normal",2D)="bump"{}
        _MetallicSmoothnessMap("Metallic RGB / Smoothness A",2D)="white"{}
        _MetersPerRepeat("World Texture Size (m)",Float)=.6
        _NormalStrength("Normal Strength",Range(0,1))=.45
        _SmoothnessScale("Smoothness Scale",Range(0,1))=1
        [HideInInspector] _Cull("Cull",Float)=2
        [HideInInspector] _Surface("Surface",Float)=0
        [HideInInspector] _Cutoff("Cutoff",Float)=.5
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
        TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NormalMap);SAMPLER(sampler_NormalMap);
        TEXTURE2D(_MetallicSmoothnessMap);SAMPLER(sampler_MetallicSmoothnessMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor;
        float _MetersPerRepeat;
        half _NormalStrength,_SmoothnessScale;
        float _Cull,_Surface,_Cutoff;
        CBUFFER_END
        struct Attributes {float4 positionOS:POSITION;half3 normalOS:NORMAL;float2 uv1:TEXCOORD1;float2 uv2:TEXCOORD2;UNITY_VERTEX_INPUT_INSTANCE_ID};
        struct Varyings {float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;half3 normalWS:TEXCOORD1;float2 lightmapUV:TEXCOORD2;half fog:TEXCOORD3;UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO};
        Varyings Vert(Attributes v)
        {
            Varyings o=(Varyings)0;UNITY_SETUP_INSTANCE_ID(v);UNITY_TRANSFER_INSTANCE_ID(v,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.positionWS=TransformObjectToWorld(v.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.positionWS);o.normalWS=TransformObjectToWorldNormal(v.normalOS);
            o.lightmapUV=v.uv1*unity_LightmapST.xy+unity_LightmapST.zw;o.fog=ComputeFogFactor(o.positionCS.z);return o;
        }
        half3 Weights(half3 n){half3 w=pow(abs(n),4);return w/max(w.x+w.y+w.z,.0001);}
        half4 Triplanar(TEXTURE2D_PARAM(tex,smp),float3 p,half3 w)
        {
            p/=max(_MetersPerRepeat,.05);
            return SAMPLE_TEXTURE2D(tex,smp,p.zy)*w.x+SAMPLE_TEXTURE2D(tex,smp,p.xz)*w.y+SAMPLE_TEXTURE2D(tex,smp,p.xy)*w.z;
        }
        half3 SteelNormal(float3 p,half3 n)
        {
            half3 w=Weights(n);p/=max(_MetersPerRepeat,.05);
            half3 a=UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap,sampler_NormalMap,p.zy),_NormalStrength);
            half3 b=UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap,sampler_NormalMap,p.xz),_NormalStrength);
            half3 c=UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap,sampler_NormalMap,p.xy),_NormalStrength);
            return normalize(n+half3(0,a.y,a.x)*w.x+half3(b.x,0,b.y)*w.y+half3(c.x,c.y,0)*w.z);
        }
        ENDHLSL
        Pass
        {
            Name "PipeForward"
            Tags {"LightMode"="UniversalForwardOnly"}
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            half4 Frag(Varyings i):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n=normalize(i.normalWS);half3 w=Weights(n);
                half4 packed=Triplanar(TEXTURE2D_ARGS(_MetallicSmoothnessMap,sampler_MetallicSmoothnessMap),i.positionWS,w);
                SurfaceData s=(SurfaceData)0;s.albedo=Triplanar(TEXTURE2D_ARGS(_BaseMap,sampler_BaseMap),i.positionWS,w).rgb*_BaseColor.rgb;
                s.metallic=packed.r;s.smoothness=saturate(packed.a*_SmoothnessScale);s.specular=.04;s.occlusion=1;s.alpha=1;s.normalTS=half3(0,0,1);
                InputData d=(InputData)0;d.positionWS=i.positionWS;d.positionCS=i.positionCS;d.normalWS=SteelNormal(i.positionWS,n);d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.positionWS);
                d.shadowCoord=TransformWorldToShadowCoord(i.positionWS);d.shadowMask=1;d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);d.vertexLighting=VertexLighting(i.positionWS,d.normalWS);
                #if defined(LIGHTMAP_ON)
                    d.bakedGI=SampleLightmap(i.lightmapUV,d.normalWS);
                #else
                    d.bakedGI=SampleSH(d.normalWS);
                #endif
                half4 color=UniversalFragmentPBR(d,s);color.rgb=MixFog(color.rgb,i.fog);return color;
            }
            ENDHLSL
        }
        Pass
        {
            Name "PipeDepthNormals"
            Tags {"LightMode"="DepthNormalsOnly"}
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment NormalFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 NormalFrag(Varyings i):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n=SteelNormal(i.positionWS,normalize(i.normalWS));
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(PackNormalOctQuadEncode(n)*.5+.5),0);
                #else
                    return half4(n,0);
                #endif
            }
            ENDHLSL
        }
        Pass
        {
            Name "PipeMeta"
            Tags {"LightMode"="Meta"}
            Cull Off
            HLSLPROGRAM
            #pragma vertex MetaVert
            #pragma fragment MetaFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            Varyings MetaVert(Attributes v){Varyings o=(Varyings)0;o.positionCS=UnityMetaVertexPosition(v.positionOS.xyz,v.uv1,v.uv2);o.positionWS=TransformObjectToWorld(v.positionOS.xyz);o.normalWS=TransformObjectToWorldNormal(v.normalOS);return o;}
            half4 MetaFrag(Varyings i):SV_Target {MetaInput m=(MetaInput)0;m.Albedo=Triplanar(TEXTURE2D_ARGS(_BaseMap,sampler_BaseMap),i.positionWS,Weights(normalize(i.normalWS))).rgb*_BaseColor.rgb;return MetaFragment(m);}
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
