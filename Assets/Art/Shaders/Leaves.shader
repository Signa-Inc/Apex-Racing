// Листва и хвоя: свет обтекает крону и просвечивает сквозь листья против солнца, у каждого дерева свой оттенок.
Shader "ApexRacing/Leaves"
{
    Properties
    {
        [MainTexture] _BaseMap("Twigs", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Cutoff("Cutoff", Range(0,1)) = 0.4
        _Through("Light through leaves", Range(0,1)) = 0.6
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor;
        half _Cutoff, _Through;
        float4 _BaseMap_TexelSize;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        struct Input { float4 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Between
        {
            float4 position : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 world : TEXCOORD1;
            half3 normal : TEXCOORD2;
            half4 toneFog : TEXCOORD3;      // оттенок дерева и туман
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        Between Vertex(Input input)
        {
            Between output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            float3 root = TransformObjectToWorld(float3(0, 0, 0));
            output.world = TransformObjectToWorld(input.position.xyz);
            // Верхушка чуть качается, комель стоит.
            float sway = saturate((output.world.y - root.y) * 0.08);
            output.world.xz += float2(0.7, 0.4) * (sway * sway * 0.16 * sin(_Time.y * 1.1 + root.x * 0.2 + root.z * 0.13) + 0.012 * sin(_Time.y * 4.7 + output.world.x * 2 + output.world.y * 3) * sway);
            output.normal = TransformObjectToWorldNormal(input.normal);
            output.position = TransformWorldToHClip(output.world);
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            float2 dice = frac(sin(float2(dot(root.xz, float2(12.9898, 78.233)), dot(root.xz, float2(39.346, 11.135)))) * 43758.5453);
            output.toneFog = half4(lerp(half3(0.86, 0.9, 0.86), half3(1.16, 1.08, 0.98), dice.x) * lerp(0.92, 1.08, dice.y), ComputeFogFactor(output.position.z));
            return output;
        }

        half3 Twig(Between input)
        {
            half4 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
            // Вдали веточки мельче точки экрана и рассыпались бы: чем дальше, тем плотнее считаем картинку.
            float2 dx = ddx(input.uv) * _BaseMap_TexelSize.zw, dy = ddy(input.uv) * _BaseMap_TexelSize.zw;
            half mip = max(0, 0.5 * log2(max(dot(dx, dx), dot(dy, dy)) + 1e-6));
            clip(color.a * _BaseColor.a * (1 + mip * 0.28) - _Cutoff);
            return color.rgb * _BaseColor.rgb * input.toneFog.rgb;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            half4 Fragment(Between input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 albedo = Twig(input), normal = normalize(input.normal), view = GetWorldSpaceNormalizeViewDir(input.world);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.world));
                half facing = dot(normal, sun.direction);
                half front = saturate(facing * 0.65 + 0.35);
                half behind = _Through * (pow(saturate(dot(-view, sun.direction)), 3) * 0.55 + saturate(0.35 - facing * 0.45) * 0.55);
                half lit = lerp(0.22, 1, sun.shadowAttenuation);                       // внутри кроны тень мягкая
                half3 light = sun.color * lit * (front * 0.85 + behind * half3(1.1, 1.05, 0.7)) + SampleSH(normalize(normal + half3(0, 0.6, 0))) * 1.15;
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.world;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.position);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp = GetAdditionalLight(lightIndex, input.world);
                    light += lamp.color * (lamp.distanceAttenuation * lamp.shadowAttenuation * saturate(dot(normal, lamp.direction) * 0.5 + 0.5) * 0.22);
                LIGHT_LOOP_END
                #endif
                half3 shine = albedo * light;
                half top = max(shine.r, max(shine.g, shine.b)), over = max(0, top - 0.55);
                shine *= (min(top, 0.55) + over / (1 + over * 1.8)) / max(top, 0.001);           // яркая листва не сливается в сплошное пятно
                return half4(MixFog(shine, InitializeInputDataFog(float4(input.world, 1), input.toneFog.w)), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ShadowVertex
            #pragma fragment Fragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            float3 _LightDirection, _LightPosition;
            Between ShadowVertex(Input input)
            {
                Between output = Vertex(input);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 toLight = normalize(_LightPosition - output.world);
                #else
                float3 toLight = _LightDirection;
                #endif
                output.position = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(output.world, output.normal, toLight)));
                return output;
            }
            half4 Fragment(Between input) : SV_Target { UNITY_SETUP_INSTANCE_ID(input); Twig(input); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            half Fragment(Between input) : SV_Target { UNITY_SETUP_INSTANCE_ID(input); Twig(input); return input.position.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            half4 Fragment(Between input) : SV_Target { UNITY_SETUP_INSTANCE_ID(input); Twig(input); return half4(normalize(input.normal), 0); }
            ENDHLSL
        }
    }
}
