// Озеро: рябь, отражение неба, прозрачная кромка с пеной у берега и солнечная дорожка.
Shader "ApexRacing/Water"
{
    Properties
    {
        [MainColor] _BaseColor("Deep", Color) = (0.01,0.09,0.13,1)
        _Shallow("Shallow", Color) = (0.05,0.34,0.36,1)
        [Normal] _BumpMap("Waves", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Shallow;
            float4 _BumpMap_ST;
            CBUFFER_END
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            struct Between { float4 position : SV_POSITION; float3 world : TEXCOORD0; half fog : TEXCOORD1; };

            Between Vertex(float4 position : POSITION)
            {
                Between output;
                output.world = TransformObjectToWorld(position.xyz);
                output.position = TransformWorldToHClip(output.world);
                output.fog = ComputeFogFactor(output.position.z);
                return output;
            }

            half2 Ripple(float2 uv) { return UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv)).xy; }

            half4 Fragment(Between input) : SV_Target
            {
                float2 p = input.world.xz;
                float far = distance(input.world, GetCameraPositionWS());
                half2 waves = Ripple(p * 0.11 + _Time.y * float2(0.022, 0.014)) + Ripple(p.yx * 0.043 - _Time.y * float2(0.011, 0.017)) * 1.3;
                half3 normal = normalize(half3(waves.x * 0.16, 1, waves.y * 0.16) * half3(saturate(1.2 - far / 900), 1, saturate(1.2 - far / 900)));
                half3 view = GetWorldSpaceNormalizeViewDir(input.world);

                float2 screen = GetNormalizedScreenSpaceUV(input.position);
                float ground = LinearEyeDepth(SampleSceneDepth(screen), _ZBufferParams), here = LinearEyeDepth(input.position.z, _ZBufferParams);
                float deep = max(0, ground - here) * max(0.05, view.y);              // толща воды под точкой, м
                half murk = 1 - exp(-deep * 0.55);

                Light sun = GetMainLight();
                half3 body = lerp(_Shallow.rgb, _BaseColor.rgb, murk) * (sun.color * saturate(sun.direction.y) * 0.8 + SampleSH(half3(0, 1, 0)));
                half fresnel = 0.03 + 0.97 * pow(1 - saturate(dot(normal, view)), 5);
                half3 mirror = GlossyEnvironmentReflection(reflect(-view, normal), 0.06, 1);
                half3 half_ = normalize(sun.direction + view);
                half glint = min(pow(saturate(dot(normal, half_)), 420) * 9, 3);
                half foam = saturate(1 - deep / (0.22 + 0.12 * sin(_Time.y * 0.9 + p.x * 0.3 + p.y * 0.2) + waves.x * 0.25));
                half3 color = lerp(body, mirror, fresnel) + sun.color * glint;
                color = lerp(color, sun.color * 0.55 + 0.1, foam * 0.55);
                half alpha = saturate(max(murk * 1.1, max(fresnel, foam * 0.7)) * saturate(deep * 9));
                return half4(MixFog(color, input.fog), alpha);
            }
            ENDHLSL
        }
    }
}
