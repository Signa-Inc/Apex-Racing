// Метка заезда на дороге: свет без теней и отражений. Прозрачность берётся из цвета вершин и картинки.
Shader "ApexRacing/Marker"
{
    Properties
    {
        [MainTexture] _BaseMap("Picture", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Input { float4 position : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Between { float4 position : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Between Vertex(Input input)
            {
                Between output;
                output.position = TransformObjectToHClip(input.position.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 Fragment(Between input) : SV_Target
            {
                half picture = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a;
                return half4(_BaseColor.rgb, saturate(picture * input.color.a));
            }
            ENDHLSL
        }
    }
}
