// Влажный асфальт: тонкая прозрачная плёнка поверх дороги. Для каждого пикселя пускаем отражённый луч по картинке глубины
// и берём цвет того, во что он упёрся: фонари, витрины, машины. Если ни во что — небо.
Shader "ApexRacing/WetRoad"
{
    Properties
    {
        _Power("Strength on this road", Range(0,1)) = 1
        _SkyPart("How much sky is seen from here", Range(0,1)) = 0.4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-120" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Wet"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Power, _SkyPart;
            CBUFFER_END
            float _RoadWet;          // задаёт DayTime: днём 0, ночью 1
            float _RoadWetSteps;     // из настроек графики

            struct Input { float4 position : POSITION; float3 normal : NORMAL; };
            struct Middle { float4 position : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float fog : TEXCOORD2; };

            Middle Vert(Input input)
            {
                Middle o;
                o.world = TransformObjectToWorld(input.position.xyz);
                o.normal = TransformObjectToWorldNormal(input.normal);
                o.position = TransformWorldToHClip(o.world);
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            float2 Screen(float4 clip)
            {
                float2 uv = clip.xy / clip.w * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                uv.y = 1 - uv.y;
                #endif
                return uv;
            }

            // Внутри цикла производных нет, поэтому уровень картинки указываем сами.
            float Depth(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r; }
            half3 Picture(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_LinearClamp, uv, 0).rgb; }

            half4 Frag(Middle input) : SV_Target
            {
                float3 toEye = GetWorldSpaceNormalizeViewDir(input.world);
                float2 ground = input.world.xz;
                float away = distance(_WorldSpaceCameraPos, input.world);

                // Лужи в низинах, между ними просто влажно.
                float low = Noise(ground * 0.11) * 0.62 + Noise(ground * 0.43 + 7) * 0.38;
                float puddle = smoothstep(0.50, 0.68, low);
                float wet = lerp(0.3, 1, puddle);

                // Зернистость асфальта дробит отражение, в луже поверхность ровная.
                float grain = lerp(0.055, 0.006, puddle) * saturate(1.3 - away / 90);
                float2 bump = float2(Noise(ground * 34), Noise(ground * 34 + 71)) - 0.5;
                float3 normal = normalize(input.normal + float3(bump.x, 0, bump.y) * grain * 2);
                float3 ray = reflect(-toEye, normal);
                ray.y = max(ray.y, 0.01);
                float slope = 1 - saturate(dot(toEye, normal));
                float mirror = 0.03 + 0.97 * pow(slope, 4.2);

                half3 sky = GlossyEnvironmentReflection((half3)ray, 0.12, 1.0h) * _SkyPart;
                half3 seen = sky;

                float dither = InterleavedGradientNoise(input.position.xy, 0);
                int steps = (int)max(_RoadWetSteps, 1);
                float grow = pow(max(90.0 / 0.35, 1), 1.0 / steps), reach = 0.35 * lerp(1, grow, dither), before = 0.05;
                // Луч переносим на экран один раз: дальше каждый шаг — умножение и сложение вместо матрицы.
                float4 originCS = TransformWorldToHClip(input.world), rayCS = mul(UNITY_MATRIX_VP, float4(ray, 0));
                [loop] for (int i = 0; i < steps; i++)
                {
                    float4 clip = originCS + rayCS * reach;
                    float2 uv = Screen(clip);
                    if (clip.w <= 0 || any(uv < 0) || any(uv > 1)) break;
                    float gap = clip.w - LinearEyeDepth(Depth(uv), _ZBufferParams);
                    if (gap > 0 && gap < (reach - before) * 1.4 + 0.4)
                    {
                        // Попали: уточняем место делением пополам.
                        float a = before, b = reach;
                        [unroll] for (int k = 0; k < 5; k++)
                        {
                            float middle = (a + b) * 0.5;
                            clip = originCS + rayCS * middle;
                            uv = Screen(clip);
                            if (clip.w > LinearEyeDepth(Depth(uv), _ZBufferParams)) b = middle; else a = middle;
                        }
                        // На влажной дороге огни вытягиваются в вертикальные полосы.
                        float smear = lerp(0.016, 0.003, puddle) * saturate(b / 12);
                        half3 color = Picture(uv) * 0.4;
                        color += Picture(uv + float2(0, smear)) * 0.2 + Picture(uv - float2(0, smear)) * 0.2;
                        color += Picture(uv + float2(0, smear * 2.2)) * 0.1 + Picture(uv - float2(0, smear * 2.2)) * 0.1;
                        float2 edge = smoothstep(0, 0.08, uv) * smoothstep(0, 0.08, 1 - uv);
                        seen = lerp(sky, min(color, 3), edge.x * edge.y);
                        break;
                    }
                    before = reach;
                    reach *= grow;
                }

                float power = _RoadWet * _Power * wet;
                float fog = ComputeFogIntensity(input.fog);
                float cover = saturate(power * (0.42 + mirror * 0.5)) * fog;   // мокрый асфальт темнее сухого
                return half4(seen * mirror * power * fog, cover);
            }
            ENDHLSL
        }
    }
}
