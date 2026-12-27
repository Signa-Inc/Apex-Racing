// Фасад с настоящей глубиной за стёклами. Комнат в модели нет: для каждого пикселя окна считаем, в какую стену,
// пол или потолок воображаемой коробки упёрся взгляд, и берём этот кусочек с картинки комнаты.
// Остальное — обычный URP/Lit: тот же набор параметров, поэтому тени и глубина берутся прямо из него.
Shader "ApexRacing/RoomWindows"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Smoothness("Smoothness", Range(0,1)) = 1
        _Metallic("Metallic", Range(0,1)) = 0
        _MetallicGlossMap("Metallic (R), glass (G), shop shelf (B), smoothness (A)", 2D) = "white" {}
        _BumpScale("Bump scale", Float) = 1
        _BumpMap("Normal Map", 2D) = "bump" {}
        [HDR] _EmissionColor("Lamp power", Color) = (0,0,0)
        _EmissionMap("Emission", 2D) = "black" {}
        [NoScaleOffset] _Rooms("Rooms", 2DArray) = "" {}

        // Имена чужие, чтобы блок параметров совпал с URP/Lit.
        _DetailAlbedoMap_ST("Rooms per picture (xy), shift (zw)", Vector) = (6,6,0,0)
        _SpecColor("Room width, height, depth (m), mirror", Vector) = (3.2,3.3,4.5,0.15)
        _Parallax("0 homes, 1 offices, 2 old shops, 3 new shops", Float) = 0

        [HideInInspector] _Cutoff("", Float) = 0.5
        [HideInInspector] _OcclusionStrength("", Float) = 1
        [HideInInspector] _ClearCoatMask("", Float) = 0
        [HideInInspector] _ClearCoatSmoothness("", Float) = 0
        [HideInInspector] _DetailAlbedoMapScale("", Float) = 1
        [HideInInspector] _DetailNormalMapScale("", Float) = 1
        [HideInInspector] _Surface("", Float) = 0
        [HideInInspector] _Cull("", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex LitPassVertex
            #pragma fragment RoomFragment

            #define _NORMALMAP
            #define _EMISSION
            #define _METALLICSPECGLOSSMAP

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            TEXTURE2D_ARRAY(_Rooms); SAMPLER(sampler_Rooms);
            #define RoomGrid _DetailAlbedoMap_ST
            #define RoomSize _SpecColor
            #define RoomKind _Parallax

            float Hash(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            // Какая комната за этим окном: у витрин — по вывеске, в домах — случайная.
            float RoomPicture(float2 cell, float dice)
            {
                static const float homes[6] = { 1, 2, 4, 5, 7, 8 };
                static const float offices[6] = { 0, 3, 6, 0, 6, 7 };
                static const float oldShops[6] = { 9, 12, 11, 15, 14, 16 };        // кофе, хлеб, книги, лапша, аптека, пластинки
                static const float lowShops[6] = { 16, 10, 15, 16, 3, 9 };         // холл, одежда, кино, техника, банк, суши
                static const float highShops[6] = { 0, 10, 15, 6, 3, 15 };
                int six = (int)fmod(fmod(cell.x, 6) + 6, 6);
                if (RoomKind > 2.5) return cell.y < 0.5 ? lowShops[six] : highShops[six];
                if (RoomKind > 1.5) return oldShops[six];
                int any = (int)(dice * 5.999);
                return RoomKind > 0.5 ? offices[any] : homes[any];
            }

            // Свет из комнаты: rgb — что видно, a не нужен.
            // Производные (uvX, uvY, dx, dy) считаются снаружи, до ветки по стеклу: тогда у глухой стены её можно пропустить целиком.
            half3 Room(float2 uv, float3 positionWS, half3 normal, half3 tangent, half3 view, half3 daylight,
                float2 place, float2 uvX, float2 uvY, float2 dx, float2 dy)
            {
                float2 cell = floor(place), p = place - cell;
                float wall = floor(dot(positionWS, normal) * 0.5 + 0.37);       // у каждой стены свой набор комнат
                float3 seed = float3(cell, wall + dot(normal, float3(17, 0, 41)));
                float dice = Hash(seed), other = Hash(seed + 7.7), third = Hash(seed + 19.3);

                // Взгляд в долях комнаты: x вправо, y вверх, z вглубь.
                float3 look = float3(dot(-view, tangent) / RoomSize.x, -view.y / RoomSize.y, max(dot(view, normal), 0.02) / RoomSize.z);
                // Взгляд ровно вдоль стены или горизонта: делим на крошечное число С ТЕМ ЖЕ ЗНАКОМ. Иначе расстояние выходит
                // отрицательным, и по горизонту и по центру улицы через весь экран идут белые линии.
                float2 side = step(0, look.xy);
                look.xy = (side * 2 - 1) * max(abs(look.xy), 1e-4);
                float2 edge = (side - p) / look.xy;
                float far = clamp(min(edge.x, edge.y), 0, 1 / look.z);
                float3 hit = float3(p + look.xy * far, look.z * far);
                float2 flat = (hit.xy - 0.5) / (1 + hit.z) + 0.5;
                if (RoomKind < 1.5 && other > 0.5) flat.x = 1 - flat.x;

                float layer = RoomPicture(cell, dice);
                half3 color = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Rooms, sampler_Rooms, clamp(flat, 0.004, 0.996), layer, dx * 0.7, dy * 0.7).rgb;

                // Занавески в квартирах висят у самого стекла и тоже сдвигаются при взгляде сбоку.
                half cloth = 0;
                if (RoomKind < 0.5)
                {
                    float2 near = p + look.xy * (0.05 / look.z);
                    float open = third < 0.2 ? 0.06 : lerp(0.2, 0.36, third);
                    cloth = smoothstep(open, open + 0.015, abs(near.x - 0.5)) * step(0.25, dice);
                    half folds = 0.72 + 0.28 * sin(near.x * 95 + sin(near.y * 5) * 0.8);
                    half3 fabric = lerp(half3(0.78, 0.74, 0.66), lerp(half3(0.45, 0.5, 0.58), half3(0.6, 0.38, 0.3), third), step(0.55, other)) * folds;
                    color = lerp(color, fabric, cloth);
                }

                // Товар стоит на полке в сорока сантиметрах за стеклом и сдвигается меньше, чем комната за ним.
                half goods = 0;
                if (RoomKind > 1.5)
                {
                    float2 behind = uv + look.xy * (min(0.4 / (RoomSize.z * look.z), 0.12)) / RoomGrid.xy;
                    goods = SAMPLE_TEXTURE2D_GRAD(_MetallicGlossMap, sampler_MetallicGlossMap, behind, uvX, uvY).b;
                    color = lerp(color, SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, behind, uvX, uvY).rgb * 1.15, goods);
                }

                bool shop = RoomKind > 1.5;
                half lamp = shop ? 1 : step(dice, RoomKind > 0.5 ? 0.55 : 0.5);
                half3 warm = lerp(half3(1, 0.72, 0.42), half3(1, 0.93, 0.82), RoomKind > 0.5 ? saturate(other + 0.4) : other);
                half night = _EmissionColor.r;
                half3 glow = warm * lamp * (night * lerp(0.55, 1.0, third) * (cloth > 0 ? 0.55 : 1) + (shop ? 0.55 : 0.12));
                half3 day = daylight * lerp(0.85, 0.4, hit.z) * (cloth > 0 ? 1.1 : 1);
                return color * (glow + day);
            }

            void RoomFragment(Varyings input, out half4 outColor : SV_Target0)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                SurfaceData surface;
                InitializeStandardLitSurfaceData(input.uv, surface);
                half glass = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, input.uv).g;
                surface.normalTS = normalize(lerp(surface.normalTS, half3(surface.normalTS.xy * 0.25, 1), glass));

                InputData data;
                InitializeInputData(input, surface.normalTS, data);
                InitializeBakedGIData(input, data);

                // Производные берём от непрерывной величины, иначе на стыках комнат полезут швы.
                float2 place = input.uv * RoomGrid.xy + RoomGrid.zw;
                float2 uvX = ddx(input.uv), uvY = ddy(input.uv);
                float2 dx = ddx(place), dy = ddy(place);
                [branch] if (glass > 0.01)
                {
                    half3 normal = normalize(input.normalWS);
                    half slope = 1 - saturate(dot(normal, data.viewDirectionWS));
                    half mirror = RoomSize.w + (1 - RoomSize.w) * slope * slope * slope * slope * slope;
                    half3 room = Room(input.uv, input.positionWS, normal, normalize(input.tangentWS.xyz), data.viewDirectionWS, data.bakedGI, place, uvX, uvY, dx, dy);
                    surface.albedo = lerp(surface.albedo, RoomSize.w, glass);      // само стекло только отражает
                    surface.metallic = lerp(surface.metallic, 1, glass);
                    surface.smoothness = lerp(surface.smoothness, 0.96, glass);
                    surface.emission = lerp(surface.emission, room * (1 - mirror), glass);
                }

                half4 color = UniversalFragmentPBR(data, surface);
                color.rgb = MixFog(color.rgb, data.fogCoord);
                outColor = half4(color.rgb, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/Meta"
    }
}
