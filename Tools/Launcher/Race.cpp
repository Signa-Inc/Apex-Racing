// Отрисовка и постановка гонки на экране загрузки (Direct3D 11). Модели, дорогу и небо выгружает из игры
// Assets/Scripts/Editor/LoadingExport.cs в StreamingAssets\Loading.
#define NOMINMAX
#define WIN32_LEAN_AND_MEAN
#include <Windows.h>
#include <objbase.h>
#include <d3d11.h>
#include <d2d1.h>
#include <dwrite.h>
#include <dxgi1_2.h>
#include <wincodec.h>
#include <DirectXMath.h>
#include <wrl/client.h>
#include <algorithm>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <memory>
#include <string>
#include <vector>

#include "Race.h"
#include "RaceShaders.h"

#pragma comment(lib, "d3d11.lib")
#pragma comment(lib, "d2d1.lib")
#pragma comment(lib, "dwrite.lib")
#pragma comment(lib, "dxgi.lib")
#pragma comment(lib, "windowscodecs.lib")

using namespace DirectX;
using Microsoft::WRL::ComPtr;

namespace
{
    // ───────────── файлы ─────────────

    std::vector<uint8_t> ReadAll(const std::wstring& path)
    {
        std::vector<uint8_t> data;
        FILE* file = nullptr;
        if (_wfopen_s(&file, path.c_str(), L"rb") != 0 || !file) return data;
        std::unique_ptr<FILE, decltype(&fclose)> close(file, fclose);
        if (_fseeki64(file, 0, SEEK_END)) return data;
        auto size = _ftelli64(file);
        if (size > 0 && size <= 32 * 1024 * 1024 && !_fseeki64(file, 0, SEEK_SET))
        {
            data.resize((size_t)size);
            if (fread(data.data(), 1, data.size(), file) != data.size()) data.clear();
        }
        return data;
    }

    struct Reader
    {
        const uint8_t* at;
        const uint8_t* end;
        bool broken = false;

        const uint8_t* Take(size_t size)
        {
            if (size > (size_t)(end - at)) { broken = true; at = end; return nullptr; }
            const uint8_t* result = at;
            at += size;
            return result;
        }
        template <class T> T Get()
        {
            T value = {};
            if (const uint8_t* from = Take(sizeof(T))) memcpy(&value, from, sizeof(T));
            return value;
        }
    };

    // ───────────── то, что уходит в шейдеры ─────────────

    struct FrameData
    {
        XMFLOAT4X4 viewProjection, sunProjection, viewInverse;
        XMFLOAT3 eye;      float time;
        XMFLOAT3 sun;      float travel;
        XMFLOAT3 sunColor; float fog;
        XMFLOAT3 sky;      float exposure;
    };
    struct ObjectData
    {
        XMFLOAT4X4 world;
        XMFLOAT4 color, surface, second, kind;
    };
    struct FinishData { float vanishX, vanishY, rush, fade; };

    struct Material
    {
        float color[4], surface[4], second[4];
        int32_t kind, texture, mask, role;
    };
    // Роли: 0 обычный, 1 краска кузова, 2 диски, 3 стекло, 4 крыло
    enum { Body = 1, Rim = 2, Glass = 3, Wing = 4 };

    struct Vertex { float position[3], normal[3], uv[2]; };

    struct Mesh
    {
        ComPtr<ID3D11Buffer> vertices, indices;
        UINT count = 0;
        int material = 0;
    };
    struct Part
    {
        std::string name;
        XMFLOAT3 origin;
        float radius;
        std::vector<Mesh> meshes;
    };
    struct Pack
    {
        std::vector<ComPtr<ID3D11ShaderResourceView>> textures;
        std::vector<Material> materials;
        std::vector<Part> parts;

        const Part* Find(const char* name) const
        {
            for (const Part& part : parts)
                if (part.name == name) return &part;
            return nullptr;
        }
    };

    // ───────────── видеокарта ─────────────

    struct Gpu
    {
        ComPtr<ID3D11Device> device;
        ComPtr<ID3D11DeviceContext> context;
        ComPtr<IDXGISwapChain1> chain;
        ComPtr<ID3D11RenderTargetView> screen, hdr;
        ComPtr<ID3D11DepthStencilView> depth, shadowDepth;
        ComPtr<ID3D11Texture2D> hdrMany, hdrOne, back;
        ComPtr<ID3D11ShaderResourceView> picture, shadow, sky, white;
        ComPtr<ID3D11VertexShader> vertex, depthOnly, depthCutVertex, full;
        ComPtr<ID3D11PixelShader> pixel, depthCutPixel, skyPixel, finish;
        ComPtr<ID3D11InputLayout> layout, depthLayout;
        ComPtr<ID3D11Buffer> frame, object, post;
        ComPtr<ID3D11SamplerState> smooth, nearer;
        ComPtr<ID3D11RasterizerState> solid, twoSided, caster;
        ComPtr<ID3D11DepthStencilState> write, read, off;
        ComPtr<ID3D11BlendState> opaque, mix, add;
        ComPtr<IWICImagingFactory> images;
        ComPtr<ID2D1Factory> draw;
        ComPtr<IDWriteFactory> write2d;
        ComPtr<ID2D1RenderTarget> overlay;
        ComPtr<ID2D1SolidColorBrush> brush;
        ComPtr<IDWriteTextFormat> title, number, unit, hint;
        int width = 0, height = 0;
        UINT samples = 4;
    };

    Gpu g;
    Pack scenery, carA, carB;
    Mesh road, ground, quad, flame;
    RaceSetup setup;

    bool Buffers(Mesh& mesh, const std::vector<Vertex>& vertices, const std::vector<uint32_t>& indices)
    {
        if (vertices.empty() || indices.empty()) return false;
        D3D11_BUFFER_DESC desc = { (UINT)(vertices.size() * sizeof(Vertex)), D3D11_USAGE_IMMUTABLE, D3D11_BIND_VERTEX_BUFFER, 0, 0, 0 };
        D3D11_SUBRESOURCE_DATA data = { vertices.data(), 0, 0 };
        if (FAILED(g.device->CreateBuffer(&desc, &data, &mesh.vertices))) return false;
        desc.ByteWidth = (UINT)(indices.size() * sizeof(uint32_t));
        desc.BindFlags = D3D11_BIND_INDEX_BUFFER;
        data.pSysMem = indices.data();
        if (FAILED(g.device->CreateBuffer(&desc, &data, &mesh.indices))) return false;
        mesh.count = (UINT)indices.size();
        return true;
    }

    // PNG или JPG из памяти в текстуру с уменьшенными копиями.
    ComPtr<ID3D11ShaderResourceView> Picture(const uint8_t* bytes, size_t size, bool srgb, size_t& remaining)
    {
        ComPtr<ID3D11ShaderResourceView> view;
        ComPtr<IWICStream> stream;
        ComPtr<IWICBitmapDecoder> decoder;
        ComPtr<IWICBitmapFrameDecode> frame;
        ComPtr<IWICFormatConverter> converter;
        if (!bytes || !size || FAILED(g.images->CreateStream(&stream)) || FAILED(stream->InitializeFromMemory((BYTE*)bytes, (DWORD)size))) return view;
        if (FAILED(g.images->CreateDecoderFromStream(stream.Get(), nullptr, WICDecodeMetadataCacheOnDemand, &decoder))) return view;
        if (FAILED(decoder->GetFrame(0, &frame)) || FAILED(g.images->CreateFormatConverter(&converter))) return view;
        UINT w = 0, h = 0;
        if (FAILED(frame->GetSize(&w, &h)) || !w || !h || w > 2048 || h > 2048) return view;
        size_t decoded = (size_t)w * h * 4;
        if (decoded > remaining) return view;
        remaining -= decoded;
        if (FAILED(converter->Initialize(frame.Get(), GUID_WICPixelFormat32bppRGBA, WICBitmapDitherTypeNone, nullptr, 0, WICBitmapPaletteTypeCustom))) return view;
        std::vector<uint8_t> pixels(decoded);
        if (FAILED(converter->CopyPixels(nullptr, w * 4, (UINT)pixels.size(), pixels.data()))) return view;

        D3D11_TEXTURE2D_DESC desc = {};
        desc.Width = w;
        desc.Height = h;
        desc.ArraySize = 1;
        desc.Format = srgb ? DXGI_FORMAT_R8G8B8A8_UNORM_SRGB : DXGI_FORMAT_R8G8B8A8_UNORM;
        desc.SampleDesc.Count = 1;
        desc.BindFlags = D3D11_BIND_SHADER_RESOURCE | D3D11_BIND_RENDER_TARGET;
        desc.MiscFlags = D3D11_RESOURCE_MISC_GENERATE_MIPS;
        ComPtr<ID3D11Texture2D> texture;
        if (FAILED(g.device->CreateTexture2D(&desc, nullptr, &texture))) return view;
        g.context->UpdateSubresource(texture.Get(), 0, nullptr, pixels.data(), w * 4, 0);
        if (FAILED(g.device->CreateShaderResourceView(texture.Get(), nullptr, &view))) return view;
        g.context->GenerateMips(view.Get());
        return view;
    }

    // Файл выгрузки: картинки, материалы и части из кусков с одним материалом.
    bool Load(Pack& pack, const std::wstring& path)
    {
        std::vector<uint8_t> data = ReadAll(path);
        if (data.size() < 8) return false;
        Reader in{ data.data(), data.data() + data.size() };
        if (in.Get<uint32_t>() != 0x31504C46) return false;      // "FLP1"

        // Лимит на весь файл после распаковки картинок.
        size_t remaining = 32 * 1024 * 1024;
        uint32_t count = in.Get<uint32_t>();
        if (count > 128) return false;
        for (uint32_t i = 0; i < count && !in.broken; i++)
        {
            uint32_t size = in.Get<uint32_t>();
            uint32_t linear = in.Get<uint32_t>();
            const uint8_t* bytes = in.Take(size);
            if (linear > 1) return false;
            auto texture = Picture(bytes, size, !linear, remaining);
            if (!texture) return false;
            pack.textures.push_back(std::move(texture));
        }
        count = in.Get<uint32_t>();
        if (!count || count > 512) return false;
        auto valid = [&](int index) { return index == -1 || (index >= 0 && (size_t)index < pack.textures.size()); };
        for (uint32_t i = 0; i < count; i++)
        {
            Material material = in.Get<Material>();
            if (in.broken || !valid(material.texture) || !valid(material.mask)) return false;
            pack.materials.push_back(material);
        }
        count = in.Get<uint32_t>();
        if (count > 128) return false;
        uint32_t meshesLeft = 512;
        for (uint32_t i = 0; i < count && !in.broken; i++)
        {
            Part part;
            char name[24] = {};
            if (const uint8_t* from = in.Take(24)) memcpy(name, from, 23);
            part.name = name;
            part.origin = in.Get<XMFLOAT3>();
            part.radius = in.Get<float>();
            uint32_t meshes = in.Get<uint32_t>();
            if (meshes > meshesLeft) return false;
            meshesLeft -= meshes;
            for (uint32_t m = 0; m < meshes && !in.broken; m++)
            {
                int material = in.Get<int32_t>();
                uint32_t vertexCount = in.Get<uint32_t>(), indexCount = in.Get<uint32_t>();
                if (!vertexCount || !indexCount || indexCount % 3 || vertexCount > 4000000 || indexCount > 12000000) return false;
                const uint8_t* v = in.Take((size_t)vertexCount * sizeof(Vertex));
                const uint8_t* x = in.Take((size_t)indexCount * 4);
                if (!v || !x || material < 0 || material >= (int)pack.materials.size()) return false;
                std::vector<Vertex> vertices(vertexCount);
                std::vector<uint32_t> indices(indexCount);
                memcpy(vertices.data(), v, vertexCount * sizeof(Vertex));
                memcpy(indices.data(), x, indexCount * 4);
                Mesh mesh;
                mesh.material = material;
                for (uint32_t index : indices) if (index >= vertexCount) return false;
                if (!Buffers(mesh, vertices, indices)) return false;
                part.meshes.push_back(std::move(mesh));
            }
            pack.parts.push_back(std::move(part));
        }
        return !in.broken && in.at == in.end && !pack.parts.empty() && meshesLeft < 512;
    }

    // ───────────── матрицы и шум ─────────────

    float Mix(float a, float b, float t) { return a + (b - a) * t; }
    float Clamp(float x, float a, float b) { return x < a ? a : x > b ? b : x; }

    uint32_t Hash(uint32_t x)
    {
        x ^= x >> 16; x *= 0x7feb352d;
        x ^= x >> 15; x *= 0x846ca68b;
        return x ^ (x >> 16);
    }
    float Unit(uint32_t x) { return (Hash(x) & 0xFFFFFF) / 16777216.0f; }

    struct Dice
    {
        uint32_t state;
        float Next() { state = state * 1664525u + 1013904223u; return Unit(state); }
        float Range(float a, float b) { return a + (b - a) * Next(); }
    };

    // ───────────── постановка ─────────────

    struct Racer
    {
        Pack* pack;
        float x, z;                 // м от середины пары
        float spin;                 // поворот колёс
        float surge;                // насколько быстро сейчас выходит вперёд: приседает на заднюю ось и горит азот
        float pitch, roll;
    };

    Racer racers[2];
    float rivalPaint[3];
    Dice dice;
    double clockNow;
    float travel, speed, gap, gapSpeed, gapWanted, nextSwap;
    float shotEnds, shotBegan, fade, finishAt = -1.0f, crossedAt = -1.0f;
    int shot = -1, gear = 1, lead = 0;
    float shotSide = 1.0f, shotPlace;         // shotPlace — где в мире стоит неподвижная камера
    float shiftFlash;

    struct View
    {
        XMFLOAT3 eye, at;
        float fov;
    };
    View view;

    const float Lane = 3.1f;

    void ChooseShot(int wanted = -1)
    {
        const int Shots = 8;
        int next = wanted;
        if (next < 0)
        {
            // Первый кадр всегда сбоку: сразу видно обе машины.
            if (shot < 0) next = 0;
            else
                do next = (int)(dice.Next() * Shots) % Shots;
                while (next == shot);
        }
        shot = next;
        shotBegan = (float)clockNow;
        shotEnds = shotBegan + dice.Range(1.7f, 2.8f);
        shotSide = dice.Next() < 0.5f ? -1.0f : 1.0f;
        if (shot == 5) shotPlace = travel + speed * (shotEnds - shotBegan) * 0.55f;      // пролетают мимо камеры у стены
    }

    void Direct(float dt)
    {
        clockNow += dt;
        float t = (float)clockNow;

        // Скорость только растёт; на переключении передачи короткий провал.
        float want = 86.0f * (1.0f - std::exp(-(t + 0.6f) / 4.2f)) + std::min(t * 0.25f, 6.0f);
        speed = std::max(speed, want);
        static const float Shift[] = { 17.0f, 31.0f, 45.0f, 58.0f, 70.0f, 80.0f };
        int now = 1;
        while (now <= 6 && speed > Shift[now - 1]) now++;
        if (now != gear) { gear = now; shiftFlash = 0.22f; }
        shiftFlash = std::max(0.0f, shiftFlash - dt);
        travel += speed * dt;

        // Кто впереди: каждые пару секунд отставший вырывается вперёд.
        if (t > nextSwap && finishAt < 0.0f)
        {
            lead = 1 - lead;
            gapWanted = (lead == 0 ? 1.0f : -1.0f) * dice.Range(1.8f, 5.5f);
            nextSwap = t + dice.Range(1.4f, 2.6f);
        }
        float pull = (gapWanted - gap) * 7.0f - gapSpeed * 3.6f;
        gapSpeed += pull * dt;
        gap += gapSpeed * dt;

        for (int i = 0; i < 2; i++)
        {
            Racer& r = racers[i];
            float sign = i == 0 ? 1.0f : -1.0f;
            r.z = sign * gap * 0.5f + 0.12f * std::sin(t * 3.1f + i * 2.0f);
            r.x = (i == 0 ? -Lane : Lane) + 0.22f * std::sin(t * 0.9f + i * 1.7f) + 0.05f * std::sin(t * 4.3f + i);
            r.surge = Mix(r.surge, Clamp(sign * gapSpeed / 4.0f, 0.0f, 1.0f), 1.0f - std::exp(-dt * 8.0f));
            r.pitch = -0.016f * r.surge + (shiftFlash > 0.0f ? 0.008f : 0.0f);
            r.roll = 0.006f * std::sin(t * 7.0f + i * 3.0f);
            const Part* wheel = r.pack->Find("wheel0");
            float radius = wheel ? wheel->radius : 0.33f;
            // Настоящая частота вращения на экране превращается в мелькание, поэтому крутим медленнее.
            r.spin += std::min(speed / radius, 14.0f) * dt;
        }

        if (finishAt >= 0.0f)
        {
            float leader = std::max(racers[0].z, racers[1].z);
            if (crossedAt < 0.0f && travel + leader + 2.2f >= finishAt) crossedAt = t;
            if (crossedAt >= 0.0f) fade = Clamp((t - crossedAt - 0.55f) / 0.45f, 0.0f, 1.0f);
        }
        else if (t > shotEnds) ChooseShot();
    }

    void Frame3D()
    {
        float t = (float)clockNow, since = t - shotBegan;
        const Racer& a = racers[0];
        const Racer& b = racers[1];
        const Racer& near_ = shotSide < 0.0f ? a : b;       // та, что ближе к камере с этой стороны
        float front = std::max(a.z, b.z), back = std::min(a.z, b.z), side = shotSide;
        switch (shot)
        {
        case 0:     // сбоку, чуть наезжаем
            view = { { side * 9.4f, 1.25f, 1.5f - since * 0.8f }, { 0.0f, 0.65f, 0.3f }, 38.0f };
            break;
        case 1:     // спереди в три четверти
            view = { { side * (5.6f - since * 0.5f), 0.95f, front + 7.5f }, { 0.0f, 0.6f, back }, 40.0f };
            break;
        case 2:     // низко сзади
            view = { { side * 1.3f, 0.62f + since * 0.08f, back - 6.4f + since * 0.5f }, { 0.0f, 0.75f, front + 4.0f }, 52.0f };
            break;
        case 3:     // с крана
            view = { { side * (8.0f - since), 6.6f - since * 0.6f, back - 9.0f }, { 0.0f, 0.2f, front + 1.0f }, 40.0f };
            break;
        case 4:     // у колеса
            view = { { near_.x + side * 1.9f, 0.42f, near_.z + 2.6f - since * 0.35f }, { near_.x + side * 0.5f, 0.5f, near_.z - 0.6f }, 44.0f };
            break;
        case 5:     // камера у стены: машины проносятся мимо
        {
            float z = shotPlace - travel;
            view = { { side * 9.2f, 0.9f, z }, { 0.0f, 0.6f, (a.z + b.z) * 0.5f }, 34.0f + Clamp(std::fabs(z) * 0.0f, 0.0f, 10.0f) };
            break;
        }
        case 6:     // между машинами
            view = { { 0.0f, 1.0f, back - 7.5f + since * 0.9f }, { 0.0f, 0.75f, front + 6.0f }, 60.0f };
            break;
        case 7:     // из-за крыши одной на другую
        {
            const Racer& from = side < 0.0f ? a : b;
            const Racer& to = side < 0.0f ? b : a;
            view = { { from.x - side * 1.6f, 1.55f, from.z - 3.4f }, { Mix(from.x, to.x, 0.7f), 0.6f, to.z + 1.5f }, 46.0f };
            break;
        }
        case 8:     // финиш: камера идёт за машинами, ворота растут впереди; перед ними она встаёт, а машины уносятся под вывеску
        {
            float z = finishAt - travel;
            view = { { 0.6f, 1.9f, std::min(back - 8.0f, z - 13.0f) }, { 0.0f, 1.5f, std::max(front + 8.0f, z) }, 54.0f };
            break;
        }
        }
        // Тряска растёт со скоростью.
        float shake = speed / 86.0f * (shot == 3 ? 0.006f : 0.014f);
        view.eye.x += shake * (std::sin(t * 41.0f) + std::sin(t * 67.0f)) * 0.5f;
        view.eye.y += shake * (std::sin(t * 53.0f) + std::sin(t * 89.0f)) * 0.5f;
    }

    // ───────────── что стоит на сцене ─────────────

    struct Item
    {
        const Pack* pack;
        const Mesh* mesh;
        XMFLOAT4X4 world;
        ObjectData object;
        bool shadow;
    };
    std::vector<Item> solidItems, glassItems, glowItems;

    float Linear(float c) { return c <= 0.04045f ? c / 12.92f : std::pow((c + 0.055f) / 1.055f, 2.4f); }

    void Put(const Pack& pack, const Mesh& mesh, FXMMATRIX world, bool shadow, int racer = -1)
    {
        const Material& m = pack.materials[mesh.material];
        Item item;
        item.pack = &pack;
        item.mesh = &mesh;
        item.shadow = shadow;
        XMStoreFloat4x4(&item.world, world);
        ObjectData& o = item.object;
        o.world = item.world;
        o.color = { Linear(m.color[0]), Linear(m.color[1]), Linear(m.color[2]), m.color[3] };
        o.surface = { m.surface[0], m.surface[1], m.surface[2], m.texture >= 0 ? 1.0f : 0.0f };
        o.second = { 0, 0, 0, 0 };
        o.kind = { (float)m.kind, 0, 0, 0 };
        if (racer == 0 && setup.paint[0] >= 0.0f)
        {
            // Машина игрока — в его цветах.
            if (m.role == Body || m.role == Wing)
            {
                o.color = { Linear(setup.paint[0]), Linear(setup.paint[1]), Linear(setup.paint[2]), m.color[3] };
                if (setup.livery && m.mask >= 0)
                {
                    o.second = { Linear(setup.second[0]), Linear(setup.second[1]), Linear(setup.second[2]), 1.0f };
                    o.surface.w = 1.0f;
                }
            }
            else if (m.role == Rim) o.color = { Linear(setup.rims[0]), Linear(setup.rims[1]), Linear(setup.rims[2]), m.color[3] };
        }
        else if (racer == 1 && (m.role == Body || m.role == Wing))
        {
            o.color = { Linear(rivalPaint[0]), Linear(rivalPaint[1]), Linear(rivalPaint[2]), m.color[3] };
            o.surface.w = 0.0f;
        }
        if (m.kind == 4) glowItems.push_back(item);
        else if (m.color[3] < 0.999f) glassItems.push_back(item);
        else solidItems.push_back(item);
    }

    void PutPart(const Pack& pack, const Part* part, FXMMATRIX world, bool shadow, int racer = -1)
    {
        if (!part) return;
        for (const Mesh& mesh : part->meshes) Put(pack, mesh, world, shadow, racer);
    }

    void PutScenery(const char* name, float x, float y, float z, float turn, float scale = 1.0f, bool shadow = true)
    {
        PutPart(scenery, scenery.Find(name), XMMatrixScaling(scale, scale, scale) * XMMatrixRotationY(turn) * XMMatrixTranslation(x, y, z), shadow);
    }

    // Всё по обочинам выбирается по номеру отрезка пути, поэтому с любой камеры видно одно и то же.
    void Roadside()
    {
        const float Segment = 6.0f, Section = 48.0f;
        float from = travel + std::min(view.eye.z, view.at.z) - 90.0f, to = travel + std::max(view.eye.z, view.at.z) + 320.0f;
        for (long i = (long)std::floor(from / Segment); i * Segment < to; i++)
        {
            float z = i * Segment - travel;
            PutScenery("wall", -10.2f, 0.0f, z, 0.0f, 1.0f, false);
            PutScenery("wall", 10.2f, 0.0f, z, XM_PI, 1.0f, false);
        }
        for (long i = (long)std::floor(from / Section); i * Section < to; i++)
        {
            float z = i * Section - travel;
            uint32_t key = setup.seed * 31u + (uint32_t)i;
            // Мачты света через один отрезок.
            if (i % 2 == 0) { PutScenery("mast", -14.0f, 0.0f, z, 0.0f); PutScenery("mast", 14.0f, 0.0f, z + 20.0f, XM_PI); }
            for (int side = -1; side <= 1; side += 2)
            {
                uint32_t k = Hash(key * 2u + (side > 0 ? 1u : 0u));
                float turn = side < 0 ? XM_PIDIV2 : -XM_PIDIV2;       // лицом к дороге
                switch (k % 6)
                {
                case 0: PutScenery("stand", side * 19.0f, 0.0f, z + 22.0f, side < 0 ? 0.0f : XM_PI); break;
                case 1: PutScenery("billboard", side * 14.5f, 0.0f, z + 10.0f + Unit(k) * 24.0f, turn); break;
                case 2: for (int f = 0; f < 6; f++) PutScenery("flag", side * 11.4f, 0.0f, z + f * 8.0f, turn); break;
                case 3: for (int f = 0; f < 4; f++) PutScenery("tyres", side * (11.3f + Unit(k + f) * 2.0f), 0.0f, z + 6.0f + f * 11.0f, Unit(k + f * 7) * 6.0f); break;
                default: break;
                }
                // Лес за обочиной есть почти всегда.
                int trees = (k % 6) == 0 ? 6 : 14;
                for (int n = 0; n < trees; n++)
                {
                    uint32_t r = Hash(k + 97u * n);
                    float x = side * (30.0f + Unit(r) * 55.0f), tz = z + Unit(r + 1) * Section;
                    char name[8];
                    sprintf_s(name, "tree%u", (r >> 8) % 3);
                    PutScenery(name, x, 0.0f, tz, Unit(r + 2) * 6.28f, 0.8f + Unit(r + 3) * 0.6f, std::fabs(x) < 45.0f);
                }
            }
        }
        if (finishAt >= 0.0f)
        {
            PutScenery("finish", 0.0f, 0.0f, finishAt - travel, 0.0f);
        }
    }

    void Cars()
    {
        for (int i = 0; i < 2; i++)
        {
            const Racer& r = racers[i];
            const Pack& pack = *r.pack;
            XMMATRIX place = XMMatrixRotationRollPitchYaw(r.pitch, 0.0f, r.roll) * XMMatrixTranslation(r.x, 0.0f, r.z);
            PutPart(pack, pack.Find("body"), place, true, i);
            if (i != 0 || setup.wing) PutPart(pack, pack.Find("wing"), place, true, i);
            const Part* wheels[4];
            for (int w = 0; w < 4; w++)
            {
                char name[16];
                sprintf_s(name, "wheel%d", w);
                wheels[w] = pack.Find(name);
                if (!wheels[w]) continue;
                XMMATRIX hub = XMMatrixRotationX(r.spin + w * 0.7f) * XMMatrixTranslation(wheels[w]->origin.x, wheels[w]->origin.y, wheels[w]->origin.z);
                PutPart(pack, wheels[w], hub * XMMatrixTranslation(r.x, 0.0f, r.z), true, i);
                sprintf_s(name, "caliper%d", w);
                PutPart(pack, pack.Find(name), place, false, i);
            }
            // Пламя из выхлопа, когда машина рвётся вперёд.
            const Part* pipe = pack.Find("exhaust");
            if (pipe && r.surge > 0.15f)
            {
                float flicker = 0.75f + 0.25f * std::sin((float)clockNow * 90.0f + i);
                XMMATRIX at = XMMatrixScaling(r.surge * flicker, r.surge * flicker, r.surge * flicker * 1.4f) *
                    XMMatrixTranslation(pipe->origin.x, pipe->origin.y, pipe->origin.z) * place;
                Put(scenery, flame, at, false);
            }
        }
    }

    // ───────────── отрисовка ─────────────

    void Send(ID3D11Buffer* buffer, const void* data, size_t size)
    {
        D3D11_MAPPED_SUBRESOURCE mapped;
        if (FAILED(g.context->Map(buffer, 0, D3D11_MAP_WRITE_DISCARD, 0, &mapped))) return;
        memcpy(mapped.pData, data, size);
        g.context->Unmap(buffer, 0);
    }

    void DrawMesh(const Mesh& mesh)
    {
        UINT stride = sizeof(Vertex), offset = 0;
        g.context->IASetVertexBuffers(0, 1, mesh.vertices.GetAddressOf(), &stride, &offset);
        g.context->IASetIndexBuffer(mesh.indices.Get(), DXGI_FORMAT_R32_UINT, 0);
        g.context->DrawIndexed(mesh.count, 0, 0);
    }

    void Textures(const Item& item)
    {
        const Material& m = item.pack->materials[item.mesh->material];
        ID3D11ShaderResourceView* views[2] = { g.white.Get(), g.white.Get() };
        if (m.texture >= 0 && m.texture < (int)item.pack->textures.size() && item.pack->textures[m.texture]) views[0] = item.pack->textures[m.texture].Get();
        if (m.mask >= 0 && m.mask < (int)item.pack->textures.size() && item.pack->textures[m.mask]) views[1] = item.pack->textures[m.mask].Get();
        g.context->PSSetShaderResources(0, 2, views);
    }

    void Draw(const std::vector<Item>& items)
    {
        for (const Item& item : items)
        {
            Textures(item);
            Send(g.object.Get(), &item.object, sizeof item.object);
            DrawMesh(*item.mesh);
        }
    }

    // Плоскости дороги и земли едут вместе с камерой, а рисунок на них — навстречу.
    Item Flat(const Mesh& mesh, int kind, int texture, float gray, float y)
    {
        Item item;
        item.pack = &scenery;
        item.mesh = &mesh;
        item.shadow = false;
        XMStoreFloat4x4(&item.world, XMMatrixTranslation(0.0f, y, 0.0f));
        item.object.world = item.world;
        item.object.color = { gray, gray, gray, 1.0f };
        item.object.surface = { 0, 0.2f, 0, 1.0f };
        item.object.second = { 0, 0, 0, 0 };
        item.object.kind = { (float)kind, 0, 0, 0 };
        (void)texture;
        return item;
    }

    void Render(float fadeNow)
    {
        solidItems.clear();
        glassItems.clear();
        glowItems.clear();
        Roadside();
        Cars();

        ID3D11DeviceContext* c = g.context.Get();
        ID3D11ShaderResourceView* none[5] = {};
        c->PSSetShaderResources(0, 5, none);
        c->VSSetConstantBuffers(0, 1, g.frame.GetAddressOf());
        c->PSSetConstantBuffers(0, 1, g.frame.GetAddressOf());
        c->VSSetConstantBuffers(1, 1, g.object.GetAddressOf());
        c->PSSetConstantBuffers(1, 1, g.object.GetAddressOf());
        c->PSSetConstantBuffers(2, 1, g.post.GetAddressOf());
        ID3D11SamplerState* samplers[2] = { g.smooth.Get(), g.nearer.Get() };
        c->PSSetSamplers(0, 2, samplers);
        c->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);

        XMVECTOR eye = XMLoadFloat3(&view.eye), at = XMLoadFloat3(&view.at), up = XMVectorSet(0, 1, 0, 0);
        XMMATRIX camera = XMMatrixLookAtLH(eye, at, up);
        float aspect = g.width / (float)g.height;
        // На узком экране поле зрения шире, чтобы обе машины помещались.
        float fov = XMConvertToRadians(view.fov) * std::max(1.0f, (16.0f / 9.0f) / aspect * 0.85f);
        XMMATRIX projection = XMMatrixPerspectiveFovLH(fov, aspect, 0.15f, 1500.0f);
        FrameData frame = {};
        XMStoreFloat4x4(&frame.viewProjection, camera * projection);
        XMStoreFloat4x4(&frame.viewInverse, XMMatrixInverse(nullptr, camera * projection));
        XMVECTOR sun = XMVector3Normalize(XMVectorSet(-0.45f, 0.72f, 0.38f, 0.0f));
        XMStoreFloat3(&frame.sun, sun);
        // Тень нужна вокруг машин: чем дальше, тем всё равно не видно.
        XMVECTOR middle = XMVectorSet(0.0f, 0.0f, Clamp(view.at.z, -20.0f, 20.0f) + 4.0f, 0.0f);
        XMMATRIX sunView = XMMatrixLookAtLH(middle + sun * 80.0f, middle, up);
        XMStoreFloat4x4(&frame.sunProjection, sunView * XMMatrixOrthographicLH(52.0f, 52.0f, 20.0f, 160.0f));
        frame.eye = view.eye;
        frame.time = (float)std::fmod(clockNow, 100.0);
        frame.travel = std::fmod(travel, 420.0f * 4.0f);
        frame.sunColor = { 2.6f, 2.35f, 2.0f };
        frame.sky = { 0.42f, 0.52f, 0.72f };
        frame.fog = 0.0022f;
        frame.exposure = 0.92f;
        Send(g.frame.Get(), &frame, sizeof frame);

        const float black[4] = {}, clear[4] = { 0.3f, 0.45f, 0.7f, 1 };

        // Тени.
        D3D11_VIEWPORT area = { 0, 0, 2048, 2048, 0, 1 };
        c->RSSetViewports(1, &area);
        c->ClearDepthStencilView(g.shadowDepth.Get(), D3D11_CLEAR_DEPTH, 1.0f, 0);
        c->OMSetRenderTargets(0, nullptr, g.shadowDepth.Get());
        c->RSSetState(g.caster.Get());
        c->OMSetDepthStencilState(g.write.Get(), 0);
        c->IASetInputLayout(g.layout.Get());
        for (const Item& item : solidItems)
        {
            if (!item.shadow) continue;
            bool cut = item.pack->materials[item.mesh->material].kind == 1;
            c->VSSetShader(cut ? g.depthCutVertex.Get() : g.depthOnly.Get(), nullptr, 0);
            c->PSSetShader(cut ? g.depthCutPixel.Get() : nullptr, nullptr, 0);
            if (cut) Textures(item);
            Send(g.object.Get(), &item.object, sizeof item.object);
            DrawMesh(*item.mesh);
        }

        // Сцена.
        area = { 0, 0, (float)g.width, (float)g.height, 0, 1 };
        c->RSSetViewports(1, &area);
        c->OMSetRenderTargets(1, g.hdr.GetAddressOf(), g.depth.Get());
        c->ClearRenderTargetView(g.hdr.Get(), clear);
        c->ClearDepthStencilView(g.depth.Get(), D3D11_CLEAR_DEPTH, 1.0f, 0);
        ID3D11ShaderResourceView* common[2] = { g.sky.Get(), g.shadow.Get() };
        c->PSSetShaderResources(2, 2, common);
        c->RSSetState(g.twoSided.Get());
        c->VSSetShader(g.vertex.Get(), nullptr, 0);
        c->PSSetShader(g.pixel.Get(), nullptr, 0);

        const Part* asphalt = scenery.Find("asphalt");
        const Part* grass = scenery.Find("grass");
        std::vector<Item> floor;
        floor.push_back(Flat(road, 2, 0, 0.9f, 0.0f));
        floor.push_back(Flat(ground, 3, 0, 0.85f, -0.02f));
        for (int i = 0; i < 2; i++)
        {
            const Part* from = i == 0 ? asphalt : grass;
            ID3D11ShaderResourceView* texture = g.white.Get();
            if (from && !from->meshes.empty())
            {
                const Material& m = scenery.materials[from->meshes[0].material];
                if (m.texture >= 0 && (size_t)m.texture < scenery.textures.size()) texture = scenery.textures[m.texture].Get();
                floor[i].object.color = { Linear(m.color[0]), Linear(m.color[1]), Linear(m.color[2]), 1.0f };
            }
            c->PSSetShaderResources(0, 1, &texture);
            Send(g.object.Get(), &floor[i].object, sizeof floor[i].object);
            DrawMesh(*floor[i].mesh);
        }
        Draw(solidItems);

        // Небо там, где ничего не нарисовано.
        c->OMSetDepthStencilState(g.read.Get(), 0);
        c->IASetInputLayout(nullptr);
        c->VSSetShader(g.full.Get(), nullptr, 0);
        c->PSSetShader(g.skyPixel.Get(), nullptr, 0);
        c->Draw(3, 0);

        // Стёкла и пламя поверх.
        c->IASetInputLayout(g.layout.Get());
        c->VSSetShader(g.vertex.Get(), nullptr, 0);
        c->PSSetShader(g.pixel.Get(), nullptr, 0);
        c->OMSetBlendState(g.mix.Get(), black, 0xffffffff);
        Draw(glassItems);
        c->OMSetBlendState(g.add.Get(), black, 0xffffffff);
        Draw(glowItems);
        c->OMSetBlendState(g.opaque.Get(), black, 0xffffffff);

        // Готовая картинка на экран: смаз скорости расходится из точки далеко впереди.
        c->ResolveSubresource(g.hdrOne.Get(), 0, g.hdrMany.Get(), 0, DXGI_FORMAT_R16G16B16A16_FLOAT);
        XMVECTOR ahead = XMVector3TransformCoord(XMVectorSet(view.eye.x * 0.3f, 0.8f, view.eye.z + 400.0f, 1.0f), camera * projection);
        XMVECTOR forward = XMVector3Normalize(at - eye);
        float along = std::fabs(XMVectorGetZ(forward));
        FinishData finish = {};
        finish.vanishX = along > 0.35f ? XMVectorGetX(ahead) * 0.5f + 0.5f : 0.5f;
        finish.vanishY = along > 0.35f ? 0.5f - XMVectorGetY(ahead) * 0.5f : 0.5f;
        finish.vanishX = Clamp(finish.vanishX, -0.5f, 1.5f);
        finish.vanishY = Clamp(finish.vanishY, -0.5f, 1.5f);
        finish.rush = speed / 86.0f * (along > 0.35f ? 0.06f : 0.012f);
        finish.fade = fadeNow;
        Send(g.post.Get(), &finish, sizeof finish);
        c->OMSetRenderTargets(1, g.screen.GetAddressOf(), nullptr);
        c->OMSetDepthStencilState(g.off.Get(), 0);
        c->PSSetShaderResources(4, 1, g.picture.GetAddressOf());
        c->IASetInputLayout(nullptr);
        c->VSSetShader(g.full.Get(), nullptr, 0);
        c->PSSetShader(g.finish.Get(), nullptr, 0);
        c->Draw(3, 0);
        c->PSSetShaderResources(0, 5, none);
    }

    // ───────────── подписи ─────────────

    void Text(const wchar_t* text, IDWriteTextFormat* format, float left, float top, float right, float bottom, D2D1_COLOR_F color)
    {
        g.brush->SetColor(color);
        g.overlay->DrawTextW(text, (UINT32)wcslen(text), format, D2D1::RectF(left, top, right, bottom), g.brush.Get());
    }

    void Overlay(float fadeNow)
    {
        float unit = std::min(g.height / 1080.0f, g.width / 1400.0f), margin = 64 * unit, w = (float)g.width, h = (float)g.height;
        D2D1_COLOR_F paper = D2D1::ColorF(236 / 255.f, 233 / 255.f, 226 / 255.f), accent = D2D1::ColorF(1.0f, 84 / 255.f, 33 / 255.f),
            shade = D2D1::ColorF(14 / 255.f, 15 / 255.f, 17 / 255.f, 0.6f);
        g.overlay->BeginDraw();
        // Мягкая тень под нижними подписями.
        for (int step = 0; step < 6; step++)
        {
            g.brush->SetColor(D2D1::ColorF(14 / 255.f, 15 / 255.f, 17 / 255.f, 0.09f));
            g.overlay->FillRectangle(D2D1::RectF(0, h - (230 - step * 30) * unit, w, h), g.brush.Get());
        }
        bool done = crossedAt >= 0.0f;
        float alpha = 1.0f - fadeNow;
        paper.a = alpha;
        accent.a = alpha;
        Text(L"Full Lock", g.title.Get(), margin, h - 160 * unit, w, h, paper);

        wchar_t value[32];
        if (done) wcscpy_s(value, L"Финиш");
        else swprintf_s(value, L"%d", (int)(speed * 3.6f));
        Text(value, g.number.Get(), w * 0.4f, h - 190 * unit, w - margin - (done ? 0 : 112 * unit), h, done ? accent : paper);
        if (!done)
        {
            Text(L"км/ч", g.unit.Get(), w - margin - 100 * unit, h - 108 * unit, w, h, paper);
            swprintf_s(value, L"%d", gear);
            Text(value, g.unit.Get(), w - margin - 100 * unit, h - 146 * unit, w, h, shiftFlash > 0 ? accent : paper);
            // Полоска оборотов: падает на каждом переключении.
            static const float Shift[] = { 0.0f, 17.0f, 31.0f, 45.0f, 58.0f, 70.0f, 80.0f, 100.0f };
            float revs = Clamp(0.35f + 0.65f * (speed - Shift[gear - 1]) / (Shift[gear] - Shift[gear - 1]), 0.0f, 1.0f);
            float right = w - margin, left = right - 330 * unit, y = h - 52 * unit;
            for (int i = 0; i < 22; i++)
            {
                bool on = i < revs * 22;
                D2D1_COLOR_F color = !on ? D2D1::ColorF(1, 1, 1, 0.22f * alpha) : i >= 18 ? accent : paper;
                g.brush->SetColor(color);
                float x = left + i * 15 * unit;
                g.overlay->FillRectangle(D2D1::RectF(x, y - (6 + i * 0.7f) * unit, x + 10 * unit, y + 6 * unit), g.brush.Get());
            }
        }

        if (!setup.tip.empty() && alpha > 0.01f)
        {
            ComPtr<IDWriteTextLayout> layout;
            if (SUCCEEDED(g.write2d->CreateTextLayout(setup.tip.c_str(), (UINT32)setup.tip.size(), g.hint.Get(), w - margin * 2 - 40 * unit, 200 * unit, &layout)))
            {
                DWRITE_TEXT_METRICS size = {};
                layout->GetMetrics(&size);
                float left = margin * 0.75f, top = margin * 0.65f;
                shade.a = 0.62f * alpha;
                g.brush->SetColor(shade);
                g.overlay->FillRoundedRectangle(D2D1::RoundedRect(D2D1::RectF(left, top, left + size.width + 40 * unit, top + size.height + 24 * unit), 6 * unit, 6 * unit), g.brush.Get());
                g.brush->SetColor(paper);
                g.overlay->DrawTextLayout(D2D1::Point2F(left + 20 * unit, top + 12 * unit), layout.Get(), g.brush.Get());
            }
        }
        g.overlay->EndDraw();
    }

    // ───────────── запуск ─────────────

    bool Device(HWND window)
    {
        const D3D_FEATURE_LEVEL levels[] = { D3D_FEATURE_LEVEL_11_0 };
        UINT flags = D3D11_CREATE_DEVICE_BGRA_SUPPORT;
        if (FAILED(D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_HARDWARE, nullptr, flags, levels, 1, D3D11_SDK_VERSION, &g.device, nullptr, &g.context))) return false;
        ComPtr<IDXGIDevice1> dxgi;
        ComPtr<IDXGIAdapter> adapter;
        ComPtr<IDXGIFactory2> factory;
        if (FAILED(g.device.As(&dxgi)) || FAILED(dxgi->GetAdapter(&adapter)) || FAILED(adapter->GetParent(IID_PPV_ARGS(&factory)))) return false;
        dxgi->SetMaximumFrameLatency(1);
        RECT client;
        if (!GetClientRect(window, &client)) return false;
        g.width = std::max(1L, client.right);
        g.height = std::max(1L, client.bottom);
        DXGI_SWAP_CHAIN_DESC1 chain = {};
        chain.Width = g.width;
        chain.Height = g.height;
        chain.Format = DXGI_FORMAT_B8G8R8A8_UNORM;
        chain.SampleDesc.Count = 1;
        chain.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
        chain.BufferCount = 2;
        chain.SwapEffect = DXGI_SWAP_EFFECT_DISCARD;      // окно закрывается под готовой игрой без задержек композитора
        if (FAILED(factory->CreateSwapChainForHwnd(g.device.Get(), window, &chain, nullptr, nullptr, &g.chain))) return false;
        factory->MakeWindowAssociation(window, DXGI_MWA_NO_ALT_ENTER);
        if (FAILED(g.chain->GetBuffer(0, IID_PPV_ARGS(&g.back)))) return false;
        return SUCCEEDED(g.device->CreateRenderTargetView(g.back.Get(), nullptr, &g.screen));
    }

    bool Targets()
    {
        D3D11_TEXTURE2D_DESC desc = {};
        desc.Width = g.width;
        desc.Height = g.height;
        desc.MipLevels = 1;
        desc.ArraySize = 1;
        desc.Format = DXGI_FORMAT_R16G16B16A16_FLOAT;
        desc.SampleDesc.Count = g.samples;
        desc.BindFlags = D3D11_BIND_RENDER_TARGET;
        if (FAILED(g.device->CreateTexture2D(&desc, nullptr, &g.hdrMany)) || FAILED(g.device->CreateRenderTargetView(g.hdrMany.Get(), nullptr, &g.hdr))) return false;
        desc.Format = DXGI_FORMAT_D32_FLOAT;
        desc.BindFlags = D3D11_BIND_DEPTH_STENCIL;
        ComPtr<ID3D11Texture2D> depth;
        if (FAILED(g.device->CreateTexture2D(&desc, nullptr, &depth)) || FAILED(g.device->CreateDepthStencilView(depth.Get(), nullptr, &g.depth))) return false;
        desc.Format = DXGI_FORMAT_R16G16B16A16_FLOAT;
        desc.SampleDesc.Count = 1;
        desc.BindFlags = D3D11_BIND_SHADER_RESOURCE;
        if (FAILED(g.device->CreateTexture2D(&desc, nullptr, &g.hdrOne)) || FAILED(g.device->CreateShaderResourceView(g.hdrOne.Get(), nullptr, &g.picture))) return false;

        desc.Width = desc.Height = 2048;
        desc.Format = DXGI_FORMAT_R32_TYPELESS;
        desc.BindFlags = D3D11_BIND_DEPTH_STENCIL | D3D11_BIND_SHADER_RESOURCE;
        ComPtr<ID3D11Texture2D> shadow;
        if (FAILED(g.device->CreateTexture2D(&desc, nullptr, &shadow))) return false;
        D3D11_DEPTH_STENCIL_VIEW_DESC asDepth = { DXGI_FORMAT_D32_FLOAT, D3D11_DSV_DIMENSION_TEXTURE2D };
        D3D11_SHADER_RESOURCE_VIEW_DESC asPicture = {};
        asPicture.Format = DXGI_FORMAT_R32_FLOAT;
        asPicture.ViewDimension = D3D11_SRV_DIMENSION_TEXTURE2D;
        asPicture.Texture2D.MipLevels = 1;
        return SUCCEEDED(g.device->CreateDepthStencilView(shadow.Get(), &asDepth, &g.shadowDepth)) &&
            SUCCEEDED(g.device->CreateShaderResourceView(shadow.Get(), &asPicture, &g.shadow));
    }

    bool Pipeline()
    {
        ID3D11Device* d = g.device.Get();
        if (FAILED(d->CreateVertexShader(VertexCode, sizeof VertexCode, nullptr, &g.vertex))) return false;
        if (FAILED(d->CreateVertexShader(DepthOnlyCode, sizeof DepthOnlyCode, nullptr, &g.depthOnly))) return false;
        if (FAILED(d->CreateVertexShader(DepthCutVertexCode, sizeof DepthCutVertexCode, nullptr, &g.depthCutVertex))) return false;
        if (FAILED(d->CreateVertexShader(FullVertexCode, sizeof FullVertexCode, nullptr, &g.full))) return false;
        if (FAILED(d->CreatePixelShader(PixelCode, sizeof PixelCode, nullptr, &g.pixel))) return false;
        if (FAILED(d->CreatePixelShader(DepthCutPixelCode, sizeof DepthCutPixelCode, nullptr, &g.depthCutPixel))) return false;
        if (FAILED(d->CreatePixelShader(SkyPixelCode, sizeof SkyPixelCode, nullptr, &g.skyPixel))) return false;
        if (FAILED(d->CreatePixelShader(FinishPixelCode, sizeof FinishPixelCode, nullptr, &g.finish))) return false;

        const D3D11_INPUT_ELEMENT_DESC elements[] =
        {
            { "POSITION", 0, DXGI_FORMAT_R32G32B32_FLOAT, 0, 0, D3D11_INPUT_PER_VERTEX_DATA, 0 },
            { "NORMAL", 0, DXGI_FORMAT_R32G32B32_FLOAT, 0, 12, D3D11_INPUT_PER_VERTEX_DATA, 0 },
            { "TEXCOORD", 0, DXGI_FORMAT_R32G32_FLOAT, 0, 24, D3D11_INPUT_PER_VERTEX_DATA, 0 },
        };
        if (FAILED(d->CreateInputLayout(elements, 3, VertexCode, sizeof VertexCode, &g.layout))) return false;

        D3D11_BUFFER_DESC buffer = { sizeof(FrameData), D3D11_USAGE_DYNAMIC, D3D11_BIND_CONSTANT_BUFFER, D3D11_CPU_ACCESS_WRITE, 0, 0 };
        if (FAILED(d->CreateBuffer(&buffer, nullptr, &g.frame))) return false;
        buffer.ByteWidth = sizeof(ObjectData);
        if (FAILED(d->CreateBuffer(&buffer, nullptr, &g.object))) return false;
        buffer.ByteWidth = sizeof(FinishData);
        if (FAILED(d->CreateBuffer(&buffer, nullptr, &g.post))) return false;

        D3D11_SAMPLER_DESC sampler = {};
        sampler.Filter = D3D11_FILTER_ANISOTROPIC;
        sampler.MaxAnisotropy = 8;
        sampler.AddressU = D3D11_TEXTURE_ADDRESS_WRAP;
        sampler.AddressV = D3D11_TEXTURE_ADDRESS_WRAP;
        sampler.AddressW = D3D11_TEXTURE_ADDRESS_WRAP;
        sampler.MaxLOD = D3D11_FLOAT32_MAX;
        d->CreateSamplerState(&sampler, &g.smooth);
        sampler.Filter = D3D11_FILTER_COMPARISON_MIN_MAG_LINEAR_MIP_POINT;
        sampler.ComparisonFunc = D3D11_COMPARISON_LESS_EQUAL;
        sampler.AddressU = sampler.AddressV = D3D11_TEXTURE_ADDRESS_CLAMP;
        d->CreateSamplerState(&sampler, &g.nearer);

        D3D11_RASTERIZER_DESC raster = {};
        raster.FillMode = D3D11_FILL_SOLID;
        raster.CullMode = D3D11_CULL_BACK;
        raster.DepthClipEnable = TRUE;
        raster.MultisampleEnable = TRUE;
        d->CreateRasterizerState(&raster, &g.solid);
        raster.CullMode = D3D11_CULL_NONE;
        d->CreateRasterizerState(&raster, &g.twoSided);
        raster.SlopeScaledDepthBias = 1.5f;
        raster.DepthBias = 500;
        d->CreateRasterizerState(&raster, &g.caster);

        D3D11_DEPTH_STENCIL_DESC depth = {};
        depth.DepthEnable = TRUE;
        depth.DepthWriteMask = D3D11_DEPTH_WRITE_MASK_ALL;
        depth.DepthFunc = D3D11_COMPARISON_LESS_EQUAL;
        d->CreateDepthStencilState(&depth, &g.write);
        depth.DepthWriteMask = D3D11_DEPTH_WRITE_MASK_ZERO;
        d->CreateDepthStencilState(&depth, &g.read);
        depth.DepthEnable = FALSE;
        d->CreateDepthStencilState(&depth, &g.off);

        D3D11_BLEND_DESC blend = {};
        blend.RenderTarget[0].RenderTargetWriteMask = D3D11_COLOR_WRITE_ENABLE_ALL;
        d->CreateBlendState(&blend, &g.opaque);
        blend.RenderTarget[0].BlendEnable = TRUE;
        blend.RenderTarget[0].SrcBlend = D3D11_BLEND_SRC_ALPHA;
        blend.RenderTarget[0].DestBlend = D3D11_BLEND_INV_SRC_ALPHA;
        blend.RenderTarget[0].BlendOp = D3D11_BLEND_OP_ADD;
        blend.RenderTarget[0].SrcBlendAlpha = D3D11_BLEND_ONE;
        blend.RenderTarget[0].DestBlendAlpha = D3D11_BLEND_ONE;
        blend.RenderTarget[0].BlendOpAlpha = D3D11_BLEND_OP_ADD;
        d->CreateBlendState(&blend, &g.mix);
        blend.RenderTarget[0].DestBlend = D3D11_BLEND_ONE;
        d->CreateBlendState(&blend, &g.add);

        const uint32_t pixel = 0xffffffff;
        D3D11_TEXTURE2D_DESC one = {};
        one.Width = one.Height = one.MipLevels = one.ArraySize = 1;
        one.Format = DXGI_FORMAT_R8G8B8A8_UNORM;
        one.SampleDesc.Count = 1;
        one.BindFlags = D3D11_BIND_SHADER_RESOURCE;
        D3D11_SUBRESOURCE_DATA data = { &pixel, 4, 0 };
        ComPtr<ID3D11Texture2D> white;
        if (FAILED(d->CreateTexture2D(&one, &data, &white))) return false;
        return SUCCEEDED(d->CreateShaderResourceView(white.Get(), nullptr, &g.white));
    }

    bool Lettering()
    {
        if (FAILED(D2D1CreateFactory(D2D1_FACTORY_TYPE_SINGLE_THREADED, g.draw.GetAddressOf()))) return false;
        if (FAILED(DWriteCreateFactory(DWRITE_FACTORY_TYPE_SHARED, __uuidof(IDWriteFactory), (IUnknown**)g.write2d.GetAddressOf()))) return false;
        ComPtr<IDXGISurface> surface;
        if (FAILED(g.back.As(&surface))) return false;
        D2D1_RENDER_TARGET_PROPERTIES properties = D2D1::RenderTargetProperties(D2D1_RENDER_TARGET_TYPE_DEFAULT,
            D2D1::PixelFormat(DXGI_FORMAT_UNKNOWN, D2D1_ALPHA_MODE_IGNORE), 96.0f, 96.0f);
        if (FAILED(g.draw->CreateDxgiSurfaceRenderTarget(surface.Get(), &properties, &g.overlay))) return false;
        g.overlay->SetTextAntialiasMode(D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE);
        if (FAILED(g.overlay->CreateSolidColorBrush(D2D1::ColorF(1, 1, 1), &g.brush))) return false;
        float unit = std::min(g.height / 1080.0f, g.width / 1400.0f);
        auto face = [&](float size, DWRITE_FONT_WEIGHT weight, DWRITE_FONT_STYLE style, ComPtr<IDWriteTextFormat>& into)
        {
            return SUCCEEDED(g.write2d->CreateTextFormat(L"Segoe UI", nullptr, weight, style, DWRITE_FONT_STRETCH_NORMAL, size * unit, L"ru-ru", &into));
        };
        if (!face(84, DWRITE_FONT_WEIGHT_BLACK, DWRITE_FONT_STYLE_ITALIC, g.title)) return false;
        if (!face(112, DWRITE_FONT_WEIGHT_BOLD, DWRITE_FONT_STYLE_ITALIC, g.number)) return false;
        if (!face(32, DWRITE_FONT_WEIGHT_SEMI_BOLD, DWRITE_FONT_STYLE_ITALIC, g.unit)) return false;
        if (!face(28, DWRITE_FONT_WEIGHT_NORMAL, DWRITE_FONT_STYLE_NORMAL, g.hint)) return false;
        g.number->SetTextAlignment(DWRITE_TEXT_ALIGNMENT_TRAILING);
        return true;
    }

    void Planes()
    {
        auto plane = [](Mesh& mesh, float half)
        {
            std::vector<Vertex> v = { { { -half, 0, -300 }, { 0, 1, 0 }, { 0, 0 } }, { { -half, 0, 900 }, { 0, 1, 0 }, { 0, 1 } },
                { { half, 0, 900 }, { 0, 1, 0 }, { 1, 1 } }, { { half, 0, -300 }, { 0, 1, 0 }, { 1, 0 } } };
            Buffers(mesh, v, { 0, 1, 2, 0, 2, 3 });
        };
        plane(road, 10.2f);
        plane(ground, 500.0f);

        // Пламя: два скрещённых треугольника назад от среза трубы.
        std::vector<Vertex> v;
        std::vector<uint32_t> x;
        for (int i = 0; i < 3; i++)
        {
            float a = i * XM_PI / 3.0f, c = std::cos(a) * 0.09f, s = std::sin(a) * 0.09f;
            uint32_t n = (uint32_t)v.size();
            v.push_back({ { -c, -s, 0 }, { 0, 1, 0 }, { 0, 0 } });
            v.push_back({ { c, s, 0 }, { 0, 1, 0 }, { 1, 0 } });
            v.push_back({ { 0, 0, -0.75f }, { 0, 1, 0 }, { 0.5f, 1 } });
            x.insert(x.end(), { n, n + 1, n + 2 });
        }
        Buffers(flame, v, x);
    }
}

bool RaceStart(HWND window, const RaceSetup& wanted)
{
    setup = wanted;
    dice.state = Hash(setup.seed + 1);
    if (!Device(window) || !Targets() || !Pipeline() || !Lettering()) return false;
    if (FAILED(CoCreateInstance(CLSID_WICImagingFactory, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&g.images)))) return false;
    if (!Load(scenery, setup.folder + L"scene.flp")) return false;
    Planes();

    // Пламя светится само: материал добавляется к выгруженным.
    Material fire = { { 1.0f, 0.55f, 0.18f, 0.85f }, { 0, 0, 0, 0 }, { 0, 0, 0, 0 }, 4, -1, -1, 0 };
    scenery.materials.push_back(fire);
    flame.material = (int)scenery.materials.size() - 1;

    std::vector<uint8_t> skyFile = ReadAll(setup.folder + L"sky.jpg");
    size_t skyLimit = 16 * 1024 * 1024;
    g.sky = Picture(skyFile.data(), skyFile.size(), true, skyLimit);
    if (!g.sky) return false;

    // Соперник — случайная машина из выгруженных.
    std::vector<std::wstring> cars;
    WIN32_FIND_DATAW found;
    HANDLE list = FindFirstFileW((setup.folder + L"cars\\*.flp").c_str(), &found);
    if (list != INVALID_HANDLE_VALUE)
    {
        do
        {
            std::wstring name = found.cFileName;
            cars.push_back(name.substr(0, name.size() - 4));
        } while (FindNextFileW(list, &found));
        FindClose(list);
    }
    if (cars.empty()) return false;
    std::sort(cars.begin(), cars.end());
    std::wstring mine = std::find(cars.begin(), cars.end(), setup.car) != cars.end() ? setup.car : cars[(size_t)(dice.Next() * cars.size()) % cars.size()];
    std::wstring other = mine;
    for (int i = 0; i < 16 && other == mine && cars.size() > 1; i++) other = cars[(size_t)(dice.Next() * cars.size()) % cars.size()];
    if (!Load(carA, setup.folder + L"cars\\" + mine + L".flp") || !Load(carB, setup.folder + L"cars\\" + other + L".flp")) return false;

    static const float Paints[][3] = { { 0.78f, 0.05f, 0.03f }, { 0.96f, 0.72f, 0.04f }, { 0.02f, 0.16f, 0.6f },
        { 0.86f, 0.87f, 0.88f }, { 0.04f, 0.42f, 0.2f }, { 0.95f, 0.36f, 0.02f }, { 0.05f, 0.05f, 0.06f } };
    const float* pick = Paints[(size_t)(dice.Next() * 7) % 7];
    for (int i = 0; i < 3; i++) rivalPaint[i] = pick[i];
    racers[0] = { &carA };
    racers[1] = { &carB };
    clockNow = 0;
    travel = 0;
    speed = 14;
    gap = gapSpeed = 0;
    gapWanted = 2.0f;
    lead = 0;
    nextSwap = 1.1f;
    finishAt = crossedAt = -1.0f;
    fade = 0;
    shot = -1;
    ChooseShot();
    return true;
}

void RaceFinish()
{
    if (finishAt >= 0.0f) return;
    finishAt = travel + std::max(speed, 30.0f) * 1.2f;
    // Финиш выигрывает машина игрока.
    lead = 0;
    gapWanted = 2.6f;
    ChooseShot(8);
}

bool RaceFrame(double seconds)
{
    float left = (float)std::min(seconds, 0.1);
    while (left > 0.0f)
    {
        float step = std::min(left, 1.0f / 120.0f);
        Direct(step);
        left -= step;
    }
    Frame3D();
    // Из темноты в начале и в темноту в конце.
    float dark = std::max(fade, 1.0f - (float)clockNow / 0.35f);
    dark = Clamp(dark, 0.0f, 1.0f);
    Render(dark);
    Overlay(dark);
    if (!g.chain || FAILED(g.chain->Present(1, 0))) return false;
    return fade < 1.0f;
}

bool RaceShot(const wchar_t* file)
{
    Frame3D();
    float dark = Clamp(std::max(fade, 1.0f - (float)clockNow / 0.35f), 0.0f, 1.0f);
    Render(dark);
    Overlay(dark);
    D3D11_TEXTURE2D_DESC desc;
    g.back->GetDesc(&desc);
    desc.Usage = D3D11_USAGE_STAGING;
    desc.BindFlags = 0;
    desc.CPUAccessFlags = D3D11_CPU_ACCESS_READ;
    ComPtr<ID3D11Texture2D> copy;
    if (FAILED(g.device->CreateTexture2D(&desc, nullptr, &copy))) return false;
    g.context->CopyResource(copy.Get(), g.back.Get());
    D3D11_MAPPED_SUBRESOURCE mapped;
    if (FAILED(g.context->Map(copy.Get(), 0, D3D11_MAP_READ, 0, &mapped))) return false;
    ComPtr<IWICStream> stream;
    ComPtr<IWICBitmapEncoder> encoder;
    ComPtr<IWICBitmapFrameEncode> frame;
    bool ok = SUCCEEDED(g.images->CreateStream(&stream)) && SUCCEEDED(stream->InitializeFromFilename(file, GENERIC_WRITE)) &&
        SUCCEEDED(g.images->CreateEncoder(GUID_ContainerFormatPng, nullptr, &encoder)) && SUCCEEDED(encoder->Initialize(stream.Get(), WICBitmapEncoderNoCache)) &&
        SUCCEEDED(encoder->CreateNewFrame(&frame, nullptr)) && SUCCEEDED(frame->Initialize(nullptr));
    if (ok)
    {
        WICPixelFormatGUID format = GUID_WICPixelFormat32bppBGRA;
        std::vector<uint8_t> pixels((size_t)desc.Width * desc.Height * 4);
        for (UINT y = 0; y < desc.Height; y++)
        {
            memcpy(&pixels[(size_t)y * desc.Width * 4], (const uint8_t*)mapped.pData + (size_t)y * mapped.RowPitch, (size_t)desc.Width * 4);
            for (UINT x = 0; x < desc.Width; x++) pixels[((size_t)y * desc.Width + x) * 4 + 3] = 255;
        }
        ok = SUCCEEDED(frame->SetSize(desc.Width, desc.Height)) && SUCCEEDED(frame->SetPixelFormat(&format)) &&
            SUCCEEDED(frame->WritePixels(desc.Height, desc.Width * 4, (UINT)pixels.size(), pixels.data())) &&
            SUCCEEDED(frame->Commit()) && SUCCEEDED(encoder->Commit());
    }
    g.context->Unmap(copy.Get(), 0);
    return ok;
}

void RaceStop()
{
    if (g.context) g.context->ClearState();
    scenery = Pack();
    carA = Pack();
    carB = Pack();
    road = ground = quad = flame = Mesh();
    g = Gpu();
}
