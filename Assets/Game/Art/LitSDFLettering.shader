Shader "LastSignal/Lit SDF Lettering"
{
    Properties
    {
        _MainTex("Font Atlas", 2D) = "white" {}
        _FaceColor("Face Color", Color) = (1,1,1,1)
        _FaceDilate("Face Dilate", Range(-1,1)) = 0
        _OutlineColor("Outline Color", Color) = (0,0,0,1)
        _OutlineWidth("Outline Width", Range(0,1)) = 0
        _OutlineSoftness("Outline Softness", Range(0,1)) = 0
        _WeightNormal("Normal Weight", Float) = 0
        _WeightBold("Bold Weight", Float) = .5
        _GradientScale("Gradient Scale", Float) = 5
        _TextureWidth("Texture Width", Float) = 512
        _TextureHeight("Texture Height", Float) = 512
        _ScaleRatioA("Scale Ratio A", Float) = 1
        _ScaleRatioB("Scale Ratio B", Float) = 1
        _ScaleRatioC("Scale Ratio C", Float) = 1
        _ScaleX("Scale X", Float) = 1
        _ScaleY("Scale Y", Float) = 1
        _PerspectiveFilter("Perspective", Float) = .875
        _Sharpness("Sharpness", Float) = 0
        _ShaderFlags("Flags", Float) = 0
        _ClipRect("Clip Rect", Vector) = (-32767,-32767,32767,32767)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Off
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
            float4 _MainTex_ST, _ClipRect;
            half4 _FaceColor, _OutlineColor;
            float _FaceDilate, _OutlineWidth, _OutlineSoftness, _WeightNormal, _WeightBold;
            float _GradientScale, _TextureWidth, _TextureHeight, _ScaleRatioA, _ScaleRatioB, _ScaleRatioC;
            float _ScaleX, _ScaleY, _PerspectiveFilter, _Sharpness, _ShaderFlags;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 uv:TEXCOORD0; float2 glyph:TEXCOORD1; half4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; float2 uv:TEXCOORD2; half4 color:COLOR; half weight:TEXCOORD3; half3 vertexLight:TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes i)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS=TransformObjectToWorld(i.positionOS.xyz); o.positionCS=TransformWorldToHClip(o.positionWS);
                o.normalWS=TransformObjectToWorldNormal(i.normalOS); o.uv=TRANSFORM_TEX(i.uv.xy,_MainTex); o.color=i.color;
                o.weight=(lerp(_WeightNormal,_WeightBold,step(i.glyph.y,0))*.25+_FaceDilate*.5)*_ScaleRatioA;
                o.vertexLight=VertexLighting(o.positionWS,o.normalWS); return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half d=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a;
                half width=max(fwidth(d),.0001); half threshold=.5-i.weight;
                half outline=_OutlineWidth*_ScaleRatioA*.5;
                half alpha=smoothstep(threshold-outline-width,threshold-outline+width,d);
                half face=smoothstep(threshold-width,threshold+width,d);
                half4 ink=lerp(_OutlineColor,_FaceColor,face);
                half3 illumination=LetterLighting(i.positionWS,normalize(i.normalWS),i.positionCS,i.vertexLight);
                return half4(ink.rgb*i.color.rgb*illumination,alpha*ink.a*i.color.a);
            }
            ENDHLSL
        }
    }
}
