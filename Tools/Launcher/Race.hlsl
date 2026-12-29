// Шейдеры гонки на экране загрузки. build.bat переводит их в байт-код (fxc) и вшивает в Launcher.exe.

cbuffer Frame : register(b0)
{
    float4x4 ViewProjection;
    float4x4 SunProjection;     // то же, что видит солнце: для теней
    float4x4 ViewInverse;       // из экрана обратно в мир: для неба
    float3 Eye;       float Time;
    float3 Sun;       float Travel;      // м: сколько проехала камерная точка отсчёта, по нему «бежит» асфальт
    float3 SunColor;  float FogDensity;
    float3 SkyColor;  float Exposure;
};

cbuffer Object : register(b1)
{
    float4x4 World;
    float4 Color;               // линейный цвет, a — прозрачность
    float4 Surface;             // x металл, y гладкость, z лак, w есть ли текстура
    float4 Second;              // второй цвет раскраски, a — 1: раскрашивать по маске
    float4 Kind;                // x вид: 0 обычный, 1 вырез по альфе, 2 асфальт, 3 земля, 4 свечение
};

Texture2D Paint : register(t0);
Texture2D Mask : register(t1);
Texture2D Sky : register(t2);
Texture2D<float> Shadow : register(t3);
SamplerState Smooth : register(s0);
SamplerComparisonState Nearer : register(s1);

struct In { float3 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD; };
struct Out { float4 position : SV_POSITION; float3 world : WORLD; float3 normal : NORMAL; float2 uv : TEXCOORD; };

Out Vertex(In v)
{
    Out o;
    float4 world = mul(World, float4(v.position, 1));
    o.world = world.xyz;
    o.position = mul(ViewProjection, world);
    o.normal = mul((float3x3)World, v.normal);
    o.uv = v.uv;
    return o;
}

float4 DepthOnly(float3 position : POSITION) : SV_POSITION
{
    return mul(SunProjection, mul(World, float4(position, 1)));
}

// Вырезанное (листва, сетки) должно и тень отбрасывать вырезанную.
struct Cut { float4 position : SV_POSITION; float2 uv : TEXCOORD; };

Cut DepthCutVertex(In v)
{
    Cut o;
    o.position = mul(SunProjection, mul(World, float4(v.position, 1)));
    o.uv = v.uv;
    return o;
}

void DepthCutPixel(Cut i)
{
    clip(Paint.Sample(Smooth, i.uv).a - 0.45);
}

float2 Around(float3 direction)
{
    return float2(atan2(direction.x, direction.z) / 6.2831853 + 0.5, acos(clamp(direction.y, -1, 1)) / 3.1415927);
}

float3 SkyAt(float3 direction, float blur)
{
    return Sky.SampleLevel(Smooth, Around(direction), blur).rgb;
}

float SunReach(float3 world, float3 normal)
{
    float4 p = mul(SunProjection, float4(world + normal * 0.04, 1));
    float2 uv = p.xy * float2(0.5, -0.5) + 0.5;
    if (uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1) return 1;
    float lit = 0, step = 1.0 / 2048;
    [unroll] for (int y = -1; y <= 1; y++)
        [unroll] for (int x = -1; x <= 1; x++)
            lit += Shadow.SampleCmpLevelZero(Nearer, uv + float2(x, y) * step, p.z - 0.0015);
    return lit / 9;
}

float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    float4 n = frac(sin(float4(dot(i, float2(12.9898, 78.233)), dot(i + float2(1, 0), float2(12.9898, 78.233)),
        dot(i + float2(0, 1), float2(12.9898, 78.233)), dot(i + 1, float2(12.9898, 78.233)))) * 43758.5453);
    return lerp(lerp(n.x, n.y, f.x), lerp(n.z, n.w, f.x), f.y);
}

float3 Light(float3 world, float3 normal, float3 base, float metallic, float smoothness, float coat)
{
    float3 toEye = normalize(Eye - world);
    float sun = SunReach(world, normal);
    float facing = saturate(dot(normal, Sun));
    float3 around = lerp(SkyColor * 0.45, SkyColor, normal.y * 0.5 + 0.5);
    float3 color = base * (1 - metallic * 0.85) * (SunColor * facing * sun + around);

    float3 half = normalize(Sun + toEye);
    float shine = exp2(1 + smoothness * 10);
    float3 tint = lerp(0.04, base, metallic);
    color += tint * SunColor * sun * facing * pow(saturate(dot(normal, half)), shine) * (shine + 2) / 8;

    float3 bounce = reflect(-toEye, normal);
    float3 mirrored = SkyAt(bounce.y < 0 ? float3(bounce.x, bounce.y * 0.15, bounce.z) : bounce, (1 - smoothness) * 7);
    if (bounce.y < 0) mirrored *= lerp(1, 0.25, saturate(-bounce.y * 3));
    float edge = pow(1 - saturate(dot(normal, toEye)), 5);
    color += mirrored * (tint + (smoothness - tint) * edge) * smoothness;
    // Лак поверх краски: своё чёткое отражение, ярче всего по краям.
    color += mirrored * (0.04 + 0.96 * edge) * coat * 0.8 + SunColor * sun * coat * pow(saturate(dot(normal, half)), 900) * 12;
    return color;
}

float3 Haze(float3 color, float3 world)
{
    float3 way = world - Eye;
    float far = length(way);
    float thick = 1 - exp(-far * FogDensity);
    return lerp(color, SkyAt(normalize(float3(way.x, max(way.y, 0) * 0.2 + 0.02 * far, way.z)), 5), thick);
}

float4 Pixel(Out i, bool front : SV_IsFrontFace) : SV_Target
{
    float3 normal = normalize(i.normal) * (front ? 1 : -1);
    float4 base = Color;
    float metallic = Surface.x, smoothness = Surface.y, coat = Surface.z;
    int kind = (int)Kind.x;

    if (kind == 2)
    {
        // Асфальт: текстура бежит навстречу, по краям сплошные линии, посередине и на дорожках следы резины.
        float2 road = float2(i.world.x, i.world.z + Travel);
        base.rgb *= Paint.Sample(Smooth, road / 4).rgb;
        float side = abs(i.world.x);
        float rubber = smoothstep(0.55, 0.15, abs(side - 2.33)) + smoothstep(0.55, 0.15, abs(side - 3.87));
        base.rgb *= 1 - 0.55 * saturate(rubber) * (0.6 + 0.4 * Noise(road * float2(3, 0.15)));
        float line_ = smoothstep(0.09, 0.07, abs(side - 9.5)) + smoothstep(0.08, 0.06, side);
        base.rgb = lerp(base.rgb, 0.62, saturate(line_) * (0.75 + 0.25 * Noise(road * 6)));
        metallic = 0; smoothness = 0.28; coat = 0;
    }
    else if (kind == 3)
    {
        float2 ground = float2(i.world.x, i.world.z + Travel);
        base.rgb *= Paint.Sample(Smooth, ground / 7).rgb * (0.75 + 0.5 * Noise(ground / 23));
        metallic = 0; smoothness = 0.05; coat = 0;
    }
    else if (Surface.w > 0.5)
    {
        float4 texel = Paint.Sample(Smooth, i.uv);
        if (kind == 1) clip(texel.a - 0.45);
        if (Second.a > 0.5)
        {
            // Раскраска: красное в маске берёт основной цвет, зелёное второй, синее остаётся белым.
            float3 m = Mask.Sample(Smooth, i.uv).rgb;
            texel.rgb = saturate(m.r * Color.rgb + m.g * Second.rgb + m.b);
            base = float4(texel.rgb, Color.a);
        }
        else base *= texel;
    }
    if (kind == 4) return float4(base.rgb, base.a);

    float3 color = Light(i.world, normal, base.rgb, metallic, smoothness, coat);
    float alpha = Color.a;
    if (alpha < 0.999) alpha = saturate(alpha + pow(1 - saturate(dot(normal, normalize(Eye - i.world))), 4) * 0.5);
    return float4(Haze(color, i.world), alpha);
}

// Небо: треугольник на весь экран позади всего.
struct Far { float4 position : SV_POSITION; float2 screen : TEXCOORD; };

Far FullVertex(uint id : SV_VertexID)
{
    Far o;
    o.screen = float2((id << 1) & 2, id & 2);
    o.position = float4(o.screen * float2(2, -2) + float2(-1, 1), 1, 1);
    return o;
}

float4 SkyPixel(Far i) : SV_Target
{
    float4 far = mul(ViewInverse, float4(i.screen * float2(2, -2) + float2(-1, 1), 1, 1));
    return float4(SkyAt(normalize(far.xyz / far.w - Eye), 0), 1);
}

// Готовая картинка: смаз от скорости по краям, тон и затемнение.
Texture2D Picture : register(t4);
cbuffer Finish : register(b2)
{
    float2 Vanish;       // точка на экране, откуда расходится смаз
    float Rush;          // сила смаза
    float Fade;          // 0 — картинка, 1 — тёмный экран
};

float3 Tone(float3 c)
{
    c *= Exposure;
    return saturate((c * (2.51 * c + 0.03)) / (c * (2.43 * c + 0.59) + 0.14));
}

float4 FinishPixel(Far i) : SV_Target
{
    float2 away = i.screen - Vanish;
    float reach = Rush * smoothstep(0.18, 0.75, length(away));
    float3 sum = 0;
    [unroll] for (int k = 0; k < 12; k++) sum += Picture.SampleLevel(Smooth, i.screen - away * reach * (k / 11.0), 0).rgb;
    float3 color = Tone(sum / 12);
    float2 v = i.screen - 0.5;
    color *= 1 - dot(v, v) * 0.35;
    color = pow(abs(color), 1 / 2.2);
    color += (Noise(i.screen * 1024 + Time) - 0.5) / 255;
    return float4(lerp(color, float3(14, 15, 17) / 255, Fade), 1);
}
