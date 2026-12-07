Shader "Glist Prison/Lamp Haze"
{
    Properties { _Tint("Scattering Color",Color)=(1,.55,.18,1) _Density("Density",Float)=.035 _Length("Length",Float)=3.5 _Radius("Bottom Radius",Float)=1.8 _TopRadius("Source Soft Radius",Float)=.11 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            Cull Front
            ZWrite Off
            ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            float _Density, _Length, _Radius, _TopRadius;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; };
            Varyings Vert(Attributes v) { Varyings o;o.positionWS=TransformObjectToWorld(v.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.positionWS);return o; }
            half4 Frag(Varyings i):SV_Target
            {
                float2 uv=GetNormalizedScreenSpaceUV(i.positionCS);
                float depth=SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
                #endif
                float3 scene=ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP);
                float3 origin=GetCameraPositionWS();float3 direction=normalize(i.positionWS-origin);
                float end=min(distance(origin,i.positionWS),distance(origin,scene));
                float3 center=TransformObjectToWorld(float3(0,-_Length*.5,0));
                float extent=sqrt(_Length*_Length*.25+_Radius*_Radius);
                float along=dot(center-origin,direction);
                float begin=max(0,along-extent);end=min(end,along+extent);
                if(end<=begin)return 0;
                float stepSize=(end-begin)/40;float integral=0;
                [loop] for(int sampleIndex=0;sampleIndex<40;sampleIndex++)
                {
                    float3 p=TransformWorldToObject(origin+direction*(begin+(sampleIndex+.5)*stepSize));
                    float t=-p.y/_Length;
                    float r=lerp(_TopRadius,_Radius,saturate(t));
                    float radial=1-smoothstep(.15,1,length(p.xz)/r);
                    float valid=step(0,t)*step(t,1);
                    float attenuation=1/(1+(-p.y)*(-p.y)*.45);
                    // Soft neutral-warm scatter concentrated below the actual bulb.
                    integral+=valid*radial*radial*saturate(t*16)*saturate((1-t)*3)*attenuation*stepSize;
                }
                return half4(_Tint.rgb*(1-exp(-integral*_Density))*1.6,0);
            }
            ENDHLSL
        }
    }
}
