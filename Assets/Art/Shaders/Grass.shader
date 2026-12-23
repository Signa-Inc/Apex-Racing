// Трава: карточки качаются от ветра, свет берётся как у земли под ними, поэтому кустики не выглядят тёмными пятнами.
Shader "ApexRacing/Grass"
{
    Properties
    {
        [MainTexture] _BaseMap("Tufts", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _DryColor("Dry color", Color) = (1,0.85,0.5,1)
        _Cutoff("Cutoff", Range(0,1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor, _DryColor;
        half _Cutoff;
        CBUFFER_END
        float4x4 _PlayerCar;                // мир → машина игрока
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        struct Input { float4 position : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Between
        {
            float4 position : SV_POSITION;
            float3 uv : TEXCOORD0;          // z — высота над землёй, 0…1
            float3 world : TEXCOORD1;
            half fog : TEXCOORD2;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        Between Vertex(Input input)
        {
            Between output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            float3 world = TransformObjectToWorld(input.position.xyz);
            float tall = saturate(input.uv.y * 0.85);           // по картинке, а не по высоте: у цветочных полей земля неровная
            // Порывы идут волной по полю, сверху мелкая дрожь.
            float gust = sin(world.x * 0.09 + world.z * 0.06 - _Time.y * 1.7) * 0.5 + 0.5;
            float shiver = sin(world.x * 2.1 + world.z * 1.7 + _Time.y * 5.2);
            world.xz += float2(0.8, 0.45) * (tall * tall * (gust * 0.16 + shiver * 0.025));
            output.world = world;
            // Под машиной и внутри неё травы нет: иначе она проросла бы сквозь пол салона.
            float3 car = mul(_PlayerCar, float4(world, 1)).xyz;
            if (_PlayerCar[3][3] > 0.5 && abs(car.x) < 1 && abs(car.z) < 2.2 && car.y > -1 && car.y < 1.4) world.y -= 2;
            output.position = TransformWorldToHClip(world);
            output.uv = float3(TRANSFORM_TEX(input.uv, _BaseMap), tall);
            output.fog = ComputeFogFactor(output.position.z);
            return output;
        }

        half4 Tuft(Between input)
        {
            half4 color = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, input.uv.xy, -0.7);
            clip(color.a - _Cutoff);
            return color;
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
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            half4 Fragment(Between input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 albedo = Tuft(input).rgb;
                half patches = sin(input.world.x * 0.031 + sin(input.world.z * 0.023) * 2) * 0.5 + 0.5;
                albedo *= lerp(_BaseColor.rgb, _DryColor.rgb, patches * 0.6);
                albedo *= lerp(0.55, 1.0, input.uv.z);                         // у корней темнее

                half3 up = half3(0, 1, 0), view = GetWorldSpaceNormalizeViewDir(input.world);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.world));
                half through = pow(saturate(dot(-view, sun.direction)), 4) * input.uv.z * 0.14;   // чуть просвечивает против солнца
                half3 light = sun.color * (sun.shadowAttenuation * (saturate(sun.direction.y) * 0.80 + 0.05 + through)) + SampleSH(up);
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.world;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.position);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp = GetAdditionalLight(lightIndex, input.world);
                    light += lamp.color * (lamp.distanceAttenuation * lamp.shadowAttenuation * 0.3);
                LIGHT_LOOP_END
                #endif
                half3 color = albedo * light;
                // Кончики травы и лепестки не должны вспыхивать: всё ярче 0,8 плавно прижимается к порогу свечения.
                half peak = max(color.r, max(color.g, color.b));
                color *= peak > 0.8 ? (0.8 + (peak - 0.8) / (1 + (peak - 0.8) * 5)) / peak : 1;
                return half4(MixFog(color, InitializeInputDataFog(float4(input.world, 1), input.fog)), 1);
            }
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
            half Fragment(Between input) : SV_Target { Tuft(input); return input.position.z; }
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
            half4 Fragment(Between input) : SV_Target { Tuft(input); return half4(0, 1, 0, 0); }
            ENDHLSL
        }
    }
}
