Shader "LastSignal/WorldStencil"
{
    Properties { _MainTex("Font Atlas", 2D) = "white" {} _Color("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "LitLettering.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; half4 _Color;
            CBUFFER_END
            struct Attributes { float4 positionOS: POSITION; float3 normalOS:NORMAL; float2 uv: TEXCOORD0; half4 color: COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS: SV_POSITION; float2 uv: TEXCOORD0; float3 positionWS:TEXCOORD1; half3 normalWS:TEXCOORD2; half3 vertexLight:TEXCOORD3; half4 color: COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes i)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS=TransformObjectToWorld(i.positionOS.xyz);o.normalWS=TransformObjectToWorldNormal(i.normalOS);
                o.positionCS=TransformWorldToHClip(o.positionWS);o.uv=TRANSFORM_TEX(i.uv,_MainTex);o.color=i.color*_Color;
                o.vertexLight=VertexLighting(o.positionWS,o.normalWS);return o;
            }
            half4 frag(Varyings i): SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half alpha=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a;
                return half4(i.color.rgb*LetterLighting(i.positionWS,normalize(i.normalWS),i.positionCS,i.vertexLight),i.color.a*alpha);
            }
            ENDHLSL
        }
    }
}
