// VI Map renderer. See vimap.h.
//
// The ground keeps the old minimap's projection exactly (blips, the route and the marker are placed with it):
//     u, g = the point's offset from the player, right and ahead, in metres
//     num  = den0 + Tm * g                 Tm = 0.8 * S / OY
//     sx   = OX + S * u / num              sy = OY - (S * g - altA) / num
// A height z is added the way a real camera would see it, which keeps straight lines straight:
//     num  = den0 + Tm * g - kappa * z     sy = OY - (S * (g + lift * z) - altA) / num
// For a pinhole camera tilted phi below the horizon that gives the ground projection above, lift = tan(45 - phi / 2) and
// kappa = Tm * tan(phi). Smaller num is nearer the eye, so num is also the depth.
#include <windows.h>
#include <d3d11.h>
#include <d3dcompiler.h>
#include <stdio.h>
#include <string.h>
#include <math.h>
#include <vector>
#include <string>
#include "vimap.h"
#pragma comment(lib, "d3d11.lib")
#pragma comment(lib, "d3dcompiler.lib")

static char g_err[512] = "";
static SRWLOCK g_lock = SRWLOCK_INIT;      // one caller at a time: the immediate context is not thread safe
struct Hold { Hold() { AcquireSRWLockExclusive(&g_lock); } ~Hold() { ReleaseSRWLockExclusive(&g_lock); } };
static void Err(const char* f, ...) { va_list a; va_start(a, f); vsnprintf(g_err, sizeof g_err, f, a); va_end(a); }
VM_API const char* VM_Error() { return g_err; }

// ---------------------------------------------------------------- shaders
static const char* HL_COMMON = R"(
cbuffer F : register(b0) {
  float4 view;   // player x, y, cos, sin
  float4 pr;     // den0, Tm, kappa, S
  float4 pn;     // PW, PH, OX, OY
  float4 hg;     // hmax, hscale, sink0, sink1
  float4 lt;     // light x, y (toward the light), shadow length, lift
  float4 fx;     // haze, shadow, outline, hill
  float4 mk;     // masks: x0, y0, 1 / width, 1 / height
  float4 pa;     // the water patch: x0, y0, 1 / width, 1 / height (0: none)
  float4 ox;     // 1: straight down (heights only sort)
  float4 ms;     // altA, distance to the panel's top (m), ss, lane alpha
  float4 cLand, cRoad, cHwy, cLane, cPath, cRail, cWater, cSand, cGreen, cRoof, cWall, cHaze, cRoute, cRim, cShore, cFlood;
};
cbuffer C : register(b1) { float4 cell; float4 tint; };
float2 UG(float2 w) { float2 d = w - view.xy; return float2(d.x * view.z + d.y * view.w, d.y * view.z - d.x * view.w); }
float4 Clip(float2 ug, float z) {
  float num = pr.x + pr.y * ug.y - pr.z * z;
  if (ox.x > 0.5) return float4(2.0 * (pn.z + pr.w * ug.x) / pn.x - 1.0, 1.0 - 2.0 * (pn.w - pr.w * ug.y) / pn.y, 0.9 - z * 0.01, 1.0);
  float X = pn.z * num + pr.w * ug.x;
  float Y = pn.w * num - (pr.w * (ug.y + lt.w * z) - ms.x);
  return float4(2.0 * X / pn.x - num, num - 2.0 * Y / pn.y, (num - 0.04) * 64.0 / 63.96, num);
}
float Fog(float2 ug) { return fx.x * smoothstep(0.40, 1.10, length(ug) / ms.y); }
// a height, squeezed under the ceiling; the whole building part sinks together as the player comes near its box
float Stand(float4 box) {
  float2 d = max(max(box.xy - view.xy, view.xy - box.zw), float2(0.0, 0.0));
  return 0.06 + 0.94 * smoothstep(hg.z, hg.w, length(d));
}
// how see-through a building is at this spot of the picture (output pixels): most round the player's marker, 0 further out
float Hole(float2 s) { float2 d = (s - float2(pn.z, pn.w - 0.10 * pn.y)) / float2(pn.y * 0.46, pn.y * 0.40); return 0.86 * (1.0 - smoothstep(0.35, 1.0, length(d))); }
float Squeeze(float h, float4 box) { return h * hg.y / (1.0 + h * hg.y / hg.x) * Stand(box); }
)";

static const char* HL_FS_VS = R"(
float4 main(uint i : SV_VertexID) : SV_Position { return float4(i == 1 ? 3.0 : -1.0, i == 2 ? -3.0 : 1.0, 0.5, 1.0); }
)";

static const char* HL_GROUND_PS = R"(
Texture2D T : register(t0); Texture2D W : register(t1); SamplerState Sm : register(s0);
float Ed(float v) { float e = clamp(fwidth(v) * 0.8, 0.012, 0.30); return smoothstep(0.5 - e, 0.5 + e, v); }
float4 main(float4 p : SV_Position) : SV_Target {
  float2 s = p.xy / ms.z;
  float yp = pn.w - s.y;
  float den = pr.w - yp * pr.y;
  if (den <= pr.w * 0.02) return float4(cHaze.rgb, 1.0);
  float g = (yp * pr.x + ms.x) / den;
  float num = pr.x + pr.y * g;
  float u = (s.x - pn.z) * num / pr.w;
  float2 w = view.xy + float2(u * view.z - g * view.w, u * view.w + g * view.z);
  float4 m = T.Sample(Sm, (w - mk.xy) * mk.zw);
  float2 pu = (w - pa.xy) * pa.zw; if (all(pu > 0.0) && all(pu < 1.0)) { float q = W.Sample(Sm, pu).r; float b = smoothstep(0.0, 0.03, min(min(pu.x, pu.y), min(1.0 - pu.x, 1.0 - pu.y))); m.r = lerp(m.r, q, b); }
  float3 c = cLand.rgb;
  c = lerp(c, cGreen.rgb, smoothstep(0.25, 0.75, m.b) * cGreen.a);
  c *= 1.0 + fx.w * (m.a - 0.502) * 0.44;
  c = lerp(c, cSand.rgb, Ed(m.g));
  float wt = Ed(m.r);
  float sh = (1.0 - smoothstep(0.0, 0.16, abs(m.r - 0.5))) * cShore.a;
  c = lerp(c, cWater.rgb, wt);
  c = lerp(c, cShore.rgb, sh);
  c = lerp(c, cHaze.rgb, Fog(float2(u, g)));
  return float4(c, 1.0);
}
)";

static const char* HL_FLAT_VS = R"(
struct O { float4 p : SV_Position; float2 ug : TEXCOORD0; };
O main(float2 w : POSITION) { O o; o.ug = UG(w); o.p = Clip(o.ug, 0.0); return o; }
)";
static const char* HL_FLAT_PS = R"(
float4 main(float4 p : SV_Position, float2 ug : TEXCOORD0) : SV_Target { return float4(lerp(tint.rgb, cHaze.rgb, Fog(ug)), tint.a); }
)";

static const char* HL_CITY_VS = R"(
struct O { float4 p : SV_Position; float3 n : NORMAL; float4 q : TEXCOORD0; float st : TEXCOORD1; };
O main(int2 pp : POSITION, uint hh : HEIGHT, float2 nn : NORMAL, int4 bb : BOX) {
  O o; float2 w = cell.xy + float2(pp) / 32.0; float h = float(hh) / 50.0;
  float2 ug = UG(w); float z = Squeeze(h, cell.xyxy + float4(bb) / 4.0);
  o.p = Clip(ug, z); o.n = float3(nn, sqrt(saturate(1.0 - dot(nn, nn)))); o.q = float4(ug, z, h); o.st = Stand(cell.xyxy + float4(bb) / 4.0);
  return o;
}
)";
static const char* HL_CITY_PS = R"(
struct O { float4 p : SV_Position; float3 n : NORMAL; float4 q : TEXCOORD0; float st : TEXCOORD1; };
struct R { float4 c : SV_Target0; float4 d : SV_Target1; };
R main(O i) {
  float up = smoothstep(0.45, 0.80, i.n.z);
  float l = dot(i.n.xy, lt.xy);
  float3 wall = cWall.rgb * (0.92 + 0.14 * l) * lerp(0.80, 1.0, saturate(i.q.z / 5.0));
  float3 roof = cRoof.rgb * (1.0 + 0.06 * saturate(i.q.w / 90.0)) * (1.0 + 0.10 * l);
  float3 c = lerp(wall, roof, up);
  c = lerp(lerp(cLand.rgb, c, 0.42), c, smoothstep(0.06, 0.55, i.st));      // a building lying flat beside the player is only a faint footprint
  c = lerp(c, cHaze.rgb, Fog(i.q.xy));
  R r; r.c = float4(c, 1.0); r.d = float4(ox.x > 0.5 ? 60.0 - i.q.z : pr.x + pr.y * i.q.y - pr.z * i.q.z, (0.25 + 0.75 * up) * smoothstep(0.06, 0.45, i.st), 0.0, 0.0);
  return r;
}
)";

// the shadow: the same buildings laid on the ground, pushed away from the light by their height
static const char* HL_SHADOW_VS = R"(
float4 main(int2 pp : POSITION, uint hh : HEIGHT, float2 nn : NORMAL, int4 bb : BOX) : SV_Position {
  float2 w = cell.xy + float2(pp) / 32.0; float h = float(hh) / 50.0;
  float z = Squeeze(h, cell.xyxy + float4(bb) / 4.0);
  return Clip(UG(w - lt.xy * z * lt.z), 0.0);
}
)";
static const char* HL_ONE_PS = R"(
float4 main() : SV_Target { return float4(1.0, 1.0, 1.0, 1.0); }
)";
static const char* HL_BLUR_PS = R"(
Texture2D T : register(t0);
float4 main(float4 p : SV_Position) : SV_Target {
  int2 q = int2(p.xy); int2 d = int2(cell.xy); float a = 0.0;
  static const float k[5] = { 0.0625, 0.25, 0.375, 0.25, 0.0625 };
  for (int i = 0; i < 5; i++) a += k[i] * T.Load(int3(q + d * (i - 2), 0)).r;
  return float4(a, a, a, a);
}
)";
// multiplies what is there by 1 - shadow (blend: zero, inverse source colour)
static const char* HL_SHADE_PS = R"(
Texture2D T : register(t0);
float4 main(float4 p : SV_Position) : SV_Target { float a = T.Load(int3(int2(p.xy), 0)).r * fx.y; return float4(a * tint.rgb, a); }
)";
// the picture: the supersampled one averaged down, with the thin line round buildings, then the wanted flood.
// Alpha: how much of the pixel a standing building covers (the caller hides the route behind it)
static const char* HL_FINAL_PS = R"(
Texture2D T : register(t0); Texture2D D : register(t1); Texture2D G : register(t2);     // G: the picture before the buildings
float4 main(float4 p : SV_Position) : SV_Target {
  int ss = int(ms.z); int2 b = int2(p.xy) * ss; int2 mx = int2(pn.xy) * ss - 1; float3 a = float3(0.0, 0.0, 0.0); float cov = 0.0;
  float hole = ox.x > 0.5 ? 0.0 : Hole(p.xy);
  static const int2 o[4] = { int2(1, 0), int2(-1, 0), int2(0, 1), int2(0, -1) };
  for (int j = 0; j < ss; j++) for (int i = 0; i < ss; i++) {
    int2 q = b + int2(i, j); float3 c = T.Load(int3(q, 0)).rgb; float2 d = D.Load(int3(q, 0)).rg; float e = 0.0;
    for (int k = 0; k < 4; k++) {
      float2 n = D.Load(int3(clamp(q + o[k], int2(0, 0), mx), 0)).rg;
      float near = min(n.x, d.x);
      e = max(e, saturate((abs(n.x - d.x) / near - 0.012) * 60.0) * step(d.x, n.x + 0.0001));
      e = max(e, saturate(abs(n.y - d.y) * 1.6 - 0.1) * 0.75);
    }
    float hb = hole * saturate(d.y * 4.0);
    a += lerp(c * (1.0 - fx.z * 0.42 * e * (1.0 - hole)), G.Load(int3(q, 0)).rgb, hb); cov += saturate(d.y * 4.0) * (1.0 - hb);
  }
  a /= float(ss * ss);
  a = lerp(a, cFlood.rgb, cFlood.a);
  return float4(a, cov / float(ss * ss));
}
)";

// ---------------------------------------------------------------- state
struct CB0
{
    float view[4], pr[4], pn[4], hg[4], lt[4], fx[4], mk[4], pa[4], ox[4], ms[4];
    float cLand[4], cRoad[4], cHwy[4], cLane[4], cPath[4], cRail[4], cWater[4], cSand[4], cGreen[4], cRoof[4], cWall[4], cHaze[4], cRoute[4], cRim[4], cShore[4], cFlood[4];
};
struct CB1 { float cell[4], tint[4]; };
struct Cell { unsigned first, count; };

static ID3D11Device* dev; static ID3D11DeviceContext* ctx;
static ID3D11Buffer *cb0, *cb1, *vbCity, *vbGround, *vbRoute;
static ID3D11VertexShader *vsFs, *vsFlat, *vsCity, *vsShadow;
static ID3D11PixelShader *psGround, *psFlat, *psCity, *psOne, *psBlur, *psShade, *psFinal;
static ID3D11InputLayout *ilFlat, *ilCity;
static ID3D11ShaderResourceView *srvMasks, *srvPatch; static ID3D11SamplerState* samp;
static ID3D11RasterizerState* rs; static ID3D11DepthStencilState *dsOff, *dsOn;
static ID3D11BlendState *bsOpaque, *bsAlpha, *bsMul, *bsMax;
static std::vector<Cell> cells; static float cityX0, cityY0, cityCell; static int cityCols, cityRows;
static int layerFirst[6], layerCount[6];
static float maskX0, maskY0, maskW, maskH, patX0, patY0, patW, patH;
static const int RouteMax = 60000;
// targets, remade when the size changes
static int tW, tH, tPW, tPH;
static ID3D11Texture2D *texC, *texG, *texD, *texZ, *texS, *texS2, *texOut, *texRead;
static ID3D11RenderTargetView *rtC, *rtG, *rtD, *rtS, *rtS2, *rtOut;
static ID3D11ShaderResourceView *srC, *srG, *srD, *srS, *srS2;
static ID3D11DepthStencilView* dsv;

template <class T> static void Rel(T*& p) { if (p) { p->Release(); p = 0; } }

static bool Compile(const char* body, const char* target, ID3DBlob** out, const char* name)
{
    std::string src = std::string(HL_COMMON) + body; ID3DBlob* e = 0;
    HRESULT hr = D3DCompile(src.data(), src.size(), name, 0, 0, "main", target, D3DCOMPILE_OPTIMIZATION_LEVEL3, 0, out, &e);
    if (FAILED(hr)) { Err("shader %s: %s", name, e ? (const char*)e->GetBufferPointer() : "?"); if (e) e->Release(); return false; }
    if (e) e->Release();
    return true;
}
static bool VS(const char* body, const char* name, ID3D11VertexShader** vs, const D3D11_INPUT_ELEMENT_DESC* il, int n, ID3D11InputLayout** layout)
{
    ID3DBlob* b = 0; if (!Compile(body, "vs_4_0", &b, name)) return false;
    HRESULT hr = dev->CreateVertexShader(b->GetBufferPointer(), b->GetBufferSize(), 0, vs);
    if (SUCCEEDED(hr) && il && !*layout) hr = dev->CreateInputLayout(il, n, b->GetBufferPointer(), b->GetBufferSize(), layout);
    b->Release(); if (FAILED(hr)) { Err("vertex shader %s: %08lx", name, hr); return false; }
    return true;
}
static bool PS(const char* body, const char* name, ID3D11PixelShader** ps)
{
    ID3DBlob* b = 0; if (!Compile(body, "ps_4_0", &b, name)) return false;
    HRESULT hr = dev->CreatePixelShader(b->GetBufferPointer(), b->GetBufferSize(), 0, ps);
    b->Release(); if (FAILED(hr)) { Err("pixel shader %s: %08lx", name, hr); return false; }
    return true;
}

static bool ReadAll(const std::wstring& path, std::vector<unsigned char>& d)
{
    FILE* f = _wfopen(path.c_str(), L"rb"); if (!f) { Err("missing %ls", path.c_str()); return false; }
    _fseeki64(f, 0, SEEK_END); long long n = _ftelli64(f); _fseeki64(f, 0, SEEK_SET);
    d.resize((size_t)n); size_t r = fread(d.data(), 1, (size_t)n, f); fclose(f);
    if (r != (size_t)n) { Err("short read %ls", path.c_str()); return false; }
    return true;
}
static ID3D11Buffer* Immutable(const void* p, size_t bytes)
{
    D3D11_BUFFER_DESC bd = { (UINT)bytes, D3D11_USAGE_IMMUTABLE, D3D11_BIND_VERTEX_BUFFER, 0, 0, 0 }; D3D11_SUBRESOURCE_DATA sd = { p, 0, 0 };
    ID3D11Buffer* b = 0; dev->CreateBuffer(&bd, &sd, &b); return b;
}

static void Close()
{
    Rel(texC); Rel(texG); Rel(rtG); Rel(srG); Rel(texD); Rel(texZ); Rel(texS); Rel(texS2); Rel(texOut); Rel(texRead);
    Rel(rtC); Rel(rtD); Rel(rtS); Rel(rtS2); Rel(rtOut); Rel(srC); Rel(srD); Rel(srS); Rel(srS2); Rel(dsv);
    Rel(cb0); Rel(cb1); Rel(vbCity); Rel(vbGround); Rel(vbRoute);
    Rel(vsFs); Rel(vsFlat); Rel(vsCity); Rel(vsShadow); Rel(psGround); Rel(psFlat); Rel(psCity); Rel(psOne); Rel(psBlur); Rel(psShade); Rel(psFinal);
    Rel(ilFlat); Rel(ilCity); Rel(srvMasks); Rel(srvPatch); patW = patH = 0; Rel(samp); Rel(rs); Rel(dsOff); Rel(dsOn); Rel(bsOpaque); Rel(bsAlpha); Rel(bsMul); Rel(bsMax);
    Rel(ctx); Rel(dev); tW = tH = tPW = tPH = 0; cells.clear();
}

VM_API void VM_Close() { Hold h; Close(); }

static int Init(const wchar_t* dataDir)
{
    if (dev) return 0;
    D3D_FEATURE_LEVEL fl; D3D_FEATURE_LEVEL want[] = { D3D_FEATURE_LEVEL_11_0, D3D_FEATURE_LEVEL_10_1, D3D_FEATURE_LEVEL_10_0 };
    HRESULT hr = D3D11CreateDevice(0, D3D_DRIVER_TYPE_HARDWARE, 0, 0, want, 3, D3D11_SDK_VERSION, &dev, &fl, &ctx);
    if (FAILED(hr)) hr = D3D11CreateDevice(0, D3D_DRIVER_TYPE_WARP, 0, 0, want, 3, D3D11_SDK_VERSION, &dev, &fl, &ctx);
    if (FAILED(hr)) { Err("no Direct3D 11 device: %08lx", hr); return 1; }
    std::wstring dir = dataDir; if (!dir.empty() && dir.back() != L'\\' && dir.back() != L'/') dir += L'\\';
    std::vector<unsigned char> d;

    // buildings
    if (!ReadAll(dir + L"city.bin", d)) { Close(); return 2; }
    if (d.size() < 24 || memcmp(d.data(), "VMC2", 4)) { Err("city.bin: not a VMC2 file"); Close(); return 2; }
    memcpy(&cityX0, &d[4], 4); memcpy(&cityY0, &d[8], 4); memcpy(&cityCell, &d[12], 4); memcpy(&cityCols, &d[16], 4); memcpy(&cityRows, &d[20], 4);
    size_t nc = (size_t)cityCols * cityRows, head = 24 + nc * 8;
    if (cityCols <= 0 || cityRows <= 0 || nc > 1000000 || d.size() < head) { Err("city.bin: bad header"); Close(); return 2; }
    cells.resize(nc); memcpy(cells.data(), &d[24], nc * 8);
    size_t verts = (d.size() - head) / 16;
    for (auto& c : cells) if ((size_t)c.first + c.count > verts) { Err("city.bin: cell past the end"); Close(); return 2; }
    vbCity = Immutable(&d[head], verts * 16);

    // ground layers
    if (!ReadAll(dir + L"ground.bin", d)) { Close(); return 3; }
    if (d.size() < 32 || memcmp(d.data(), "VMG1", 4)) { Err("ground.bin: not a VMG1 file"); Close(); return 3; }
    { int first = 0; for (int l = 0; l < 6; l++) { memcpy(&layerCount[l], &d[8 + l * 4], 4); layerFirst[l] = first; first += layerCount[l]; }
      if (first <= 0 || d.size() < 32 + (size_t)first * 8) { Err("ground.bin: short"); Close(); return 3; }
      vbGround = Immutable(&d[32], (size_t)first * 8); }

    // masks
    if (!ReadAll(dir + L"masks.bin", d)) { Close(); return 4; }
    if (d.size() < 24 || memcmp(d.data(), "VMM1", 4)) { Err("masks.bin: not a VMM1 file"); Close(); return 4; }
    { float mc; int mw, mh; memcpy(&maskX0, &d[4], 4); memcpy(&maskY0, &d[8], 4); memcpy(&mc, &d[12], 4); memcpy(&mw, &d[16], 4); memcpy(&mh, &d[20], 4);
      if (mw <= 0 || mh <= 0 || mw > 16384 || mh > 16384 || d.size() < 24 + (size_t)mw * mh * 4) { Err("masks.bin: bad size"); Close(); return 4; }
      maskW = mw * mc; maskH = mh * mc;
      D3D11_TEXTURE2D_DESC td = { (UINT)mw, (UINT)mh, 0, 1, DXGI_FORMAT_R8G8B8A8_UNORM, { 1, 0 }, D3D11_USAGE_DEFAULT, D3D11_BIND_SHADER_RESOURCE | D3D11_BIND_RENDER_TARGET, 0, D3D11_RESOURCE_MISC_GENERATE_MIPS };
      ID3D11Texture2D* t = 0; hr = dev->CreateTexture2D(&td, 0, &t); if (FAILED(hr)) { Err("masks texture: %08lx", hr); Close(); return 4; }
      ctx->UpdateSubresource(t, 0, 0, &d[24], mw * 4, 0); dev->CreateShaderResourceView(t, 0, &srvMasks); ctx->GenerateMips(srvMasks); t->Release();
      // "VMP1", float x0, y0, cell, int32 w, h, w*h bytes of water: a sharper piece (the canals). Optional
      size_t at = 24 + (size_t)mw * mh * 4;
      if (d.size() >= at + 24 && !memcmp(&d[at], "VMP1", 4))
      {
          float pc; int w2, h2; memcpy(&patX0, &d[at + 4], 4); memcpy(&patY0, &d[at + 8], 4); memcpy(&pc, &d[at + 12], 4); memcpy(&w2, &d[at + 16], 4); memcpy(&h2, &d[at + 20], 4);
          if (w2 > 0 && h2 > 0 && w2 <= 4096 && h2 <= 4096 && d.size() >= at + 24 + (size_t)w2 * h2)
          {
              D3D11_TEXTURE2D_DESC pd = { (UINT)w2, (UINT)h2, 0, 1, DXGI_FORMAT_R8_UNORM, { 1, 0 }, D3D11_USAGE_DEFAULT, D3D11_BIND_SHADER_RESOURCE | D3D11_BIND_RENDER_TARGET, 0, D3D11_RESOURCE_MISC_GENERATE_MIPS };
              ID3D11Texture2D* pt = 0;
              if (SUCCEEDED(dev->CreateTexture2D(&pd, 0, &pt))) { ctx->UpdateSubresource(pt, 0, 0, &d[at + 24], w2, 0); if (SUCCEEDED(dev->CreateShaderResourceView(pt, 0, &srvPatch))) { ctx->GenerateMips(srvPatch); patW = w2 * pc; patH = h2 * pc; } pt->Release(); }
          }
      } }
    d.clear(); d.shrink_to_fit();

    D3D11_BUFFER_DESC bd = { sizeof(CB0), D3D11_USAGE_DEFAULT, D3D11_BIND_CONSTANT_BUFFER, 0, 0, 0 }; dev->CreateBuffer(&bd, 0, &cb0);
    bd.ByteWidth = sizeof(CB1); dev->CreateBuffer(&bd, 0, &cb1);
    D3D11_BUFFER_DESC rd = { RouteMax * 8, D3D11_USAGE_DYNAMIC, D3D11_BIND_VERTEX_BUFFER, D3D11_CPU_ACCESS_WRITE, 0, 0 }; dev->CreateBuffer(&rd, 0, &vbRoute);

    D3D11_INPUT_ELEMENT_DESC ilF[] = { { "POSITION", 0, DXGI_FORMAT_R32G32_FLOAT, 0, 0, D3D11_INPUT_PER_VERTEX_DATA, 0 } };
    D3D11_INPUT_ELEMENT_DESC ilC[] = {
        { "POSITION", 0, DXGI_FORMAT_R16G16_SINT, 0, 0, D3D11_INPUT_PER_VERTEX_DATA, 0 },
        { "HEIGHT", 0, DXGI_FORMAT_R16_UINT, 0, 4, D3D11_INPUT_PER_VERTEX_DATA, 0 },
        { "NORMAL", 0, DXGI_FORMAT_R8G8_SNORM, 0, 6, D3D11_INPUT_PER_VERTEX_DATA, 0 },
        { "BOX", 0, DXGI_FORMAT_R16G16B16A16_SINT, 0, 8, D3D11_INPUT_PER_VERTEX_DATA, 0 } };
    if (!VS(HL_FS_VS, "fs", &vsFs, 0, 0, 0) || !VS(HL_FLAT_VS, "flat", &vsFlat, ilF, 1, &ilFlat) || !VS(HL_CITY_VS, "city", &vsCity, ilC, 4, &ilCity) || !VS(HL_SHADOW_VS, "shadow", &vsShadow, ilC, 4, &ilCity)
        || !PS(HL_GROUND_PS, "ground", &psGround) || !PS(HL_FLAT_PS, "flatp", &psFlat) || !PS(HL_CITY_PS, "cityp", &psCity) || !PS(HL_ONE_PS, "one", &psOne)
        || !PS(HL_BLUR_PS, "blur", &psBlur) || !PS(HL_SHADE_PS, "shade", &psShade) || !PS(HL_FINAL_PS, "final", &psFinal)) { Close(); return 5; }

    D3D11_SAMPLER_DESC sd = {}; sd.Filter = D3D11_FILTER_ANISOTROPIC; sd.MaxAnisotropy = 8; sd.AddressU = sd.AddressV = sd.AddressW = D3D11_TEXTURE_ADDRESS_CLAMP; sd.MaxLOD = D3D11_FLOAT32_MAX;
    dev->CreateSamplerState(&sd, &samp);
    D3D11_RASTERIZER_DESC rz = {}; rz.FillMode = D3D11_FILL_SOLID; rz.CullMode = D3D11_CULL_NONE; rz.DepthClipEnable = TRUE; dev->CreateRasterizerState(&rz, &rs);
    D3D11_DEPTH_STENCIL_DESC dd = {}; dd.DepthEnable = FALSE; dev->CreateDepthStencilState(&dd, &dsOff);
    dd.DepthEnable = TRUE; dd.DepthWriteMask = D3D11_DEPTH_WRITE_MASK_ALL; dd.DepthFunc = D3D11_COMPARISON_LESS; dev->CreateDepthStencilState(&dd, &dsOn);
    D3D11_BLEND_DESC b = {}; b.RenderTarget[0].RenderTargetWriteMask = 15; b.RenderTarget[1].RenderTargetWriteMask = 15; dev->CreateBlendState(&b, &bsOpaque);
    auto& r = b.RenderTarget[0]; r.BlendEnable = TRUE; r.BlendOp = r.BlendOpAlpha = D3D11_BLEND_OP_ADD;
    r.SrcBlend = D3D11_BLEND_SRC_ALPHA; r.DestBlend = D3D11_BLEND_INV_SRC_ALPHA; r.SrcBlendAlpha = D3D11_BLEND_ZERO; r.DestBlendAlpha = D3D11_BLEND_ONE; dev->CreateBlendState(&b, &bsAlpha);
    r.SrcBlend = D3D11_BLEND_ZERO; r.DestBlend = D3D11_BLEND_INV_SRC_COLOR; dev->CreateBlendState(&b, &bsMul);
    r.SrcBlend = D3D11_BLEND_ONE; r.DestBlend = D3D11_BLEND_ONE; r.BlendOp = D3D11_BLEND_OP_MAX; r.SrcBlendAlpha = D3D11_BLEND_ONE; r.BlendOpAlpha = D3D11_BLEND_OP_MAX; dev->CreateBlendState(&b, &bsMax);
    return 0;
}

VM_API int VM_Init(const wchar_t* dataDir) { Hold h; if (!dataDir) { Err("no data folder"); return 1; } return Init(dataDir); }

static bool Target(int w, int h, DXGI_FORMAT fmt, ID3D11Texture2D** t, ID3D11RenderTargetView** rt, ID3D11ShaderResourceView** sr)
{
    D3D11_TEXTURE2D_DESC td = { (UINT)w, (UINT)h, 1, 1, fmt, { 1, 0 }, D3D11_USAGE_DEFAULT, D3D11_BIND_RENDER_TARGET | D3D11_BIND_SHADER_RESOURCE, 0, 0 };
    if (FAILED(dev->CreateTexture2D(&td, 0, t))) return false;
    if (FAILED(dev->CreateRenderTargetView(*t, 0, rt))) return false;
    if (sr && FAILED(dev->CreateShaderResourceView(*t, 0, sr))) return false;
    return true;
}
static bool Targets(int pw, int ph, int ss)
{
    int w = pw * ss, h = ph * ss;
    if (w == tW && h == tH && pw == tPW && ph == tPH) return true;
    Rel(texC); Rel(texG); Rel(rtG); Rel(srG); Rel(texD); Rel(texZ); Rel(texS); Rel(texS2); Rel(texOut); Rel(texRead);
    Rel(rtC); Rel(rtD); Rel(rtS); Rel(rtS2); Rel(rtOut); Rel(srC); Rel(srD); Rel(srS); Rel(srS2); Rel(dsv); tW = tH = 0;
    ID3D11ShaderResourceView* none = 0;
    if (!Target(w, h, DXGI_FORMAT_B8G8R8A8_UNORM, &texC, &rtC, &srC) || !Target(w, h, DXGI_FORMAT_B8G8R8A8_UNORM, &texG, &rtG, &srG) || !Target(w, h, DXGI_FORMAT_R16G16_FLOAT, &texD, &rtD, &srD)
        || !Target(w, h, DXGI_FORMAT_R8_UNORM, &texS, &rtS, &srS) || !Target(w, h, DXGI_FORMAT_R8_UNORM, &texS2, &rtS2, &srS2)
        || !Target(pw, ph, DXGI_FORMAT_B8G8R8A8_UNORM, &texOut, &rtOut, 0)) { Err("render targets %d x %d", w, h); return false; }
    D3D11_TEXTURE2D_DESC zd = { (UINT)w, (UINT)h, 1, 1, DXGI_FORMAT_D32_FLOAT, { 1, 0 }, D3D11_USAGE_DEFAULT, D3D11_BIND_DEPTH_STENCIL, 0, 0 };
    if (FAILED(dev->CreateTexture2D(&zd, 0, &texZ)) || FAILED(dev->CreateDepthStencilView(texZ, 0, &dsv))) { Err("depth target"); return false; }
    D3D11_TEXTURE2D_DESC sd = { (UINT)pw, (UINT)ph, 1, 1, DXGI_FORMAT_B8G8R8A8_UNORM, { 1, 0 }, D3D11_USAGE_STAGING, 0, D3D11_CPU_ACCESS_READ, 0 };
    if (FAILED(dev->CreateTexture2D(&sd, 0, &texRead))) { Err("read-back texture"); return false; }
    tW = w; tH = h; tPW = pw; tPH = ph; (void)none; return true;
}

// ---------------------------------------------------------------- palettes
#define RGB3(r, g, b) { r / 255.f, g / 255.f, b / 255.f }
static const VMPalette PalDay = {
    RGB3(158, 153, 146), RGB3(186, 186, 189), RGB3(196, 192, 182), RGB3(206, 206, 208), RGB3(171, 168, 164), RGB3(140, 136, 132),
    RGB3(120, 160, 166), RGB3(196, 178, 142), RGB3(137, 152, 128),
    RGB3(128, 136, 154), RGB3(101, 109, 129), RGB3(196, 194, 196), RGB3(28, 192, 168), RGB3(142, 224, 212), RGB3(176, 196, 196) };
static const VMPalette PalNight = {
    RGB3(60, 68, 92), RGB3(158, 162, 176), RGB3(164, 166, 178), RGB3(186, 190, 202), RGB3(102, 110, 132), RGB3(46, 52, 72),      // roads stay light: the map is half see-through at night
    RGB3(26, 66, 98), RGB3(98, 94, 98), RGB3(52, 84, 88),
    RGB3(108, 124, 164), RGB3(72, 85, 122), RGB3(58, 62, 88), RGB3(28, 192, 168), RGB3(20, 110, 100), RGB3(30, 46, 66) };
static const VMPalette GpsDay = {
    RGB3(206, 207, 210), RGB3(240, 239, 234), RGB3(236, 230, 212), RGB3(214, 215, 217), RGB3(226, 226, 224), RGB3(178, 180, 186),
    RGB3(86, 168, 182), RGB3(232, 222, 192), RGB3(178, 211, 172),
    RGB3(170, 176, 190), RGB3(140, 147, 164), RGB3(222, 226, 230), RGB3(28, 192, 168), RGB3(142, 224, 212), RGB3(150, 200, 206) };
static const VMPalette GpsNight = {
    RGB3(41, 47, 66), RGB3(152, 156, 168), RGB3(158, 160, 170), RGB3(180, 184, 196), RGB3(86, 92, 112), RGB3(34, 40, 58),      // as PalNight: light roads
    RGB3(16, 26, 44), RGB3(60, 60, 72), RGB3(31, 48, 54),
    RGB3(66, 78, 108), RGB3(46, 55, 80), RGB3(52, 58, 84), RGB3(28, 192, 168), RGB3(20, 110, 100), RGB3(26, 30, 74) };
static const VMPalette SoftDay = {
    RGB3(170, 165, 158), RGB3(190, 189, 190), RGB3(196, 193, 186), RGB3(194, 193, 194), RGB3(180, 177, 173), RGB3(158, 154, 150),
    RGB3(128, 164, 168), RGB3(198, 182, 150), RGB3(152, 162, 144),
    RGB3(148, 154, 168), RGB3(126, 132, 148), RGB3(202, 200, 200), RGB3(28, 192, 168), RGB3(142, 224, 212), RGB3(176, 196, 196) };
VM_API const VMPalette* VM_Palette(int which, int night) { return which == 1 ? (night ? &GpsNight : &GpsDay) : which == 2 ? (night ? &PalNight : &SoftDay) : (night ? &PalNight : &PalDay); }

VM_API void VM_Defaults(VMFrame* f)
{
    memset(f, 0, sizeof *f);
    f->s = 3.87f; f->pw = 302; f->ph = 168; f->den0 = 1; f->anchor = 0.85f; f->tk = 0.8f; f->lift = 0.34f; f->persp = 0.25f; f->tilt = 50; f->hscale = 1; f->hmax = 38;
    f->sink0 = 0.5f; f->sink1 = 7; f->haze = 0.55f; f->shadow = 0.30f; f->outline = 1; f->hill = 1; f->routeW = 6; f->ss = 3; f->lanes = 1;
}

static void Mix(float* o, const float* a, const float* b, float t, float alpha) { for (int i = 0; i < 3; i++) o[i] = a[i] + (b[i] - a[i]) * t; o[3] = alpha; }
static void FullScreen(ID3D11PixelShader* ps) { ctx->IASetInputLayout(0); ctx->VSSetShader(vsFs, 0, 0); ctx->PSSetShader(ps, 0, 0); ctx->Draw(3, 0); }
static void Cb1(float cx, float cy, const float* tint, float a)
{
    CB1 c = { { cx, cy, 0, 0 }, { tint ? tint[0] : 0, tint ? tint[1] : 0, tint ? tint[2] : 0, a } }; ctx->UpdateSubresource(cb1, 0, 0, &c, 0, 0);
}

// the route as triangles on the ground: a quad a segment and a disc at each point
static int RouteMesh(const VMFrame* f, float half, std::vector<float>& v)
{
    v.clear(); int n = f->routeN; const float* p = f->route;
    for (int i = 0; i < n && (int)v.size() / 2 + 6 + 30 < RouteMax; i++)
    {
        float x = p[i * 2], y = p[i * 2 + 1];
        for (int k = 0; k < 10; k++)
        {
            float a0 = k * 0.6283185f, a1 = (k + 1) * 0.6283185f;
            float t[6] = { x, y, x + cosf(a0) * half, y + sinf(a0) * half, x + cosf(a1) * half, y + sinf(a1) * half }; v.insert(v.end(), t, t + 6);
        }
        if (i + 1 >= n) break;
        float dx = p[i * 2 + 2] - x, dy = p[i * 2 + 3] - y, l = sqrtf(dx * dx + dy * dy); if (l < 1e-4f) continue;
        float nx = -dy / l * half, ny = dx / l * half, x2 = x + dx, y2 = y + dy;
        float q[12] = { x + nx, y + ny, x - nx, y - ny, x2 + nx, y2 + ny, x2 + nx, y2 + ny, x - nx, y - ny, x2 - nx, y2 - ny }; v.insert(v.end(), q, q + 12);
    }
    return (int)v.size() / 2;
}

static int Render(const VMFrame* f, void* bgra, int stride, unsigned char* cover)
{
    if (!dev) { Err("not started"); return 1; }
    if (!f || !bgra || f->pw < 8 || f->ph < 8 || f->pw > 4096 || f->ph > 4096 || !(f->s > 0.01f)) { Err("bad frame"); return 2; }
    int ss = f->ss < 1 ? 1 : f->ss > 4 ? 4 : f->ss;
    if (!Targets(f->pw, f->ph, ss)) return 3;
    const VMPalette* pd = f->day ? f->day : &PalDay; const VMPalette* pn = f->dark ? f->dark : &PalNight; float nt = f->night < 0 ? 0 : f->night > 1 ? 1 : f->night;

    float PW = (float)f->pw, PH = (float)f->ph, OX = PW * 0.5f, OY = f->ortho > 0.5f ? PH * 0.5f : PH * (f->anchor > 0.3f && f->anchor < 0.98f ? f->anchor : 0.85f), tk = f->ortho > 0.5f ? 0 : f->tk > 0.05f && f->tk < 0.97f ? f->tk : 0.8f, S = f->s, Tm = tk * S / OY, den0 = f->den0 > 0.01f ? f->den0 : 1;
    float th = f->heading * 3.14159265f / 180;
    float gTop = (OY * den0 + f->altA) / (S - OY * Tm);
    CB0 c = {};
    c.view[0] = f->x; c.view[1] = f->y; c.view[2] = cosf(th); c.view[3] = sinf(th);
    c.pr[0] = den0; c.pr[1] = Tm / S * S; c.pr[2] = Tm * tanf(f->tilt * 3.14159265f / 180) * f->persp; c.pr[3] = S;
    c.pn[0] = PW; c.pn[1] = PH; c.pn[2] = OX; c.pn[3] = OY;
    c.hg[0] = f->hmax > 0.5f ? f->hmax : 0.5f; c.hg[1] = f->hscale; c.hg[2] = f->sink0; c.hg[3] = f->sink1 > f->sink0 + 0.1f ? f->sink1 : f->sink0 + 0.1f;
    c.lt[0] = -0.7071f; c.lt[1] = 0.7071f; c.lt[2] = 0.75f; c.lt[3] = f->lift;
    c.fx[0] = f->haze; c.fx[1] = f->shadow * (1 - 0.45f * nt); c.fx[2] = f->outline; c.fx[3] = f->hill;
    c.mk[0] = maskX0; c.mk[1] = maskY0; c.mk[2] = 1 / maskW; c.mk[3] = 1 / maskH;
    if (srvPatch) { c.pa[0] = patX0; c.pa[1] = patY0; c.pa[2] = 1 / patW; c.pa[3] = 1 / patH; }
    c.ox[0] = f->ortho > 0.5f ? 1.f : 0.f;
    c.ms[0] = f->altA; c.ms[1] = gTop; c.ms[2] = (float)ss; c.ms[3] = 0;
    // Tm above is per metre: num = den0 + Tm * g with g in metres
    c.pr[1] = Tm;
    Mix(c.cLand, pd->land, pn->land, nt, 1); Mix(c.cRoad, pd->road, pn->road, nt, 1); Mix(c.cHwy, pd->hwy, pn->hwy, nt, 1); Mix(c.cLane, pd->lane, pn->lane, nt, 1);
    Mix(c.cPath, pd->path, pn->path, nt, 1); Mix(c.cRail, pd->rail, pn->rail, nt, 1); Mix(c.cWater, pd->water, pn->water, nt, 1); Mix(c.cSand, pd->sand, pn->sand, nt, 1);
    Mix(c.cGreen, pd->green, pn->green, nt, 0.85f); Mix(c.cRoof, pd->roof, pn->roof, nt, 1); Mix(c.cWall, pd->wall, pn->wall, nt, 1); Mix(c.cHaze, pd->haze, pn->haze, nt, 1);
    Mix(c.cRoute, pd->route, pn->route, nt, 1); Mix(c.cRim, pd->rim, pn->rim, nt, 1); Mix(c.cShore, pd->shore, pn->shore, nt, 0.55f);
    c.cFlood[0] = f->flood[0]; c.cFlood[1] = f->flood[1]; c.cFlood[2] = f->flood[2]; c.cFlood[3] = f->flood[3];
    ctx->UpdateSubresource(cb0, 0, 0, &c, 0, 0);

    ID3D11Buffer* cbs[2] = { cb0, cb1 }; ctx->VSSetConstantBuffers(0, 2, cbs); ctx->PSSetConstantBuffers(0, 2, cbs);
    ctx->PSSetSamplers(0, 1, &samp); ctx->RSSetState(rs); ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
    D3D11_VIEWPORT vp = { 0, 0, (float)tW, (float)tH, 0, 1 }; ctx->RSSetViewports(1, &vp);
    float white[4] = { 1, 1, 1, 1 }, zero[4] = { 0, 0, 0, 0 }, farD[4] = { 10000, 0, 0, 0 };
    ID3D11ShaderResourceView* nul[2] = { 0, 0 };

    // which cells of buildings are in reach: everything the panel can show, plus what a cell's triangles may stick out
    float reach = sqrtf((0.5f * PW / (1 - tk)) * (0.5f * PW / (1 - tk)) + (OY / (1 - tk)) * (OY / (1 - tk))) / S * den0 + 160;
    int cx0 = (int)floorf((f->x - reach - cityX0) / cityCell), cx1 = (int)floorf((f->x + reach - cityX0) / cityCell);
    int cy0 = (int)floorf((f->y - reach - cityY0) / cityCell), cy1 = (int)floorf((f->y + reach - cityY0) / cityCell);
    if (cx0 < 0) cx0 = 0; if (cy0 < 0) cy0 = 0; if (cx1 >= cityCols) cx1 = cityCols - 1; if (cy1 >= cityRows) cy1 = cityRows - 1;
    UINT strideC = 16, strideF = 8, off = 0;

    // 1. the shadow mask
    ctx->OMSetRenderTargets(1, &rtS, 0); ctx->ClearRenderTargetView(rtS, zero); ctx->OMSetDepthStencilState(dsOff, 0); ctx->OMSetBlendState(bsOpaque, 0, ~0u);
    if (f->shadow > 0.001f)
    {
        ctx->IASetInputLayout(ilCity); ctx->IASetVertexBuffers(0, 1, &vbCity, &strideC, &off); ctx->VSSetShader(vsShadow, 0, 0); ctx->PSSetShader(psOne, 0, 0);
        for (int y = cy0; y <= cy1; y++) for (int x = cx0; x <= cx1; x++)
        {
            const Cell& k = cells[(size_t)y * cityCols + x]; if (!k.count) continue;
            Cb1(cityX0 + (x + 0.5f) * cityCell, cityY0 + (y + 0.5f) * cityCell, 0, 0); ctx->Draw(k.count, k.first);
        }
        int step = ss > 1 ? ss - 1 : 1; float dir[3] = { 0, 0, 0 };
        ctx->OMSetRenderTargets(1, &rtS2, 0); ctx->PSSetShaderResources(0, 1, &srS); Cb1((float)step, 0, dir, 0); FullScreen(psBlur);
        ctx->PSSetShaderResources(0, 2, nul); ctx->OMSetRenderTargets(1, &rtS, 0); ctx->PSSetShaderResources(0, 1, &srS2); Cb1(0, (float)step, dir, 0); FullScreen(psBlur);
        ctx->PSSetShaderResources(0, 2, nul);
    }

    // 2. the ground
    ID3D11RenderTargetView* both[2] = { rtC, rtD };
    ctx->OMSetRenderTargets(2, both, dsv); ctx->ClearRenderTargetView(rtD, farD); ctx->ClearDepthStencilView(dsv, D3D11_CLEAR_DEPTH, 1, 0);
    ctx->OMSetRenderTargets(1, &rtC, 0); ID3D11ShaderResourceView* gr[2] = { srvMasks, srvPatch }; ctx->PSSetShaderResources(0, 2, gr); FullScreen(psGround);
    ctx->IASetInputLayout(ilFlat); ctx->IASetVertexBuffers(0, 1, &vbGround, &strideF, &off); ctx->VSSetShader(vsFlat, 0, 0); ctx->PSSetShader(psFlat, 0, 0);
    const int order[5] = { 3, 1, 2, 4, 5 }; const float* col[6] = { 0, c.cRail, c.cRoad, c.cPath, c.cHwy, c.cLane };
    for (int i = 0; i < 5; i++)
    {
        int l = order[i]; if (!layerCount[l]) continue;
        float a = 1; if (l == 5) { a = (S - 1.2f) / 1.6f; a = a < 0 ? 0 : a > 1 ? 1 : a; a *= 0.6f * (f->lanes < 0 ? 0 : f->lanes > 1 ? 1 : f->lanes); if (a <= 0.01f) continue; }
        if (l == 1) a = 0.8f;
        ctx->OMSetBlendState(a < 1 ? bsAlpha : bsOpaque, 0, ~0u); Cb1(0, 0, col[l], a); ctx->Draw(layerCount[l], layerFirst[l]);
    }
    // 3. shadows over all of it
    if (f->shadow > 0.001f)
    {
        float tintD[3] = { 1.0f, 0.92f, 0.80f }, tintN[3] = { 0.9f, 0.9f, 0.9f }, t[4]; Mix(t, tintD, tintN, nt, 1);
        ctx->OMSetBlendState(bsMul, 0, ~0u); ctx->PSSetShaderResources(0, 1, &srS); Cb1(0, 0, t, 1); FullScreen(psShade); ctx->PSSetShaderResources(0, 2, nul);
    }
    // 4. the route, on the ground: buildings will stand in front of it
    if (f->route && f->routeN > 1)
    {
        static std::vector<float> v; ctx->IASetInputLayout(ilFlat); ctx->VSSetShader(vsFlat, 0, 0); ctx->PSSetShader(psFlat, 0, 0); ctx->OMSetBlendState(bsOpaque, 0, ~0u);
        for (int pass = 0; pass < 2; pass++)
        {
            int n = RouteMesh(f, (pass == 0 ? 0.5f : 0.34f) * f->routeW / S * den0, v); if (n < 3) break;
            D3D11_MAPPED_SUBRESOURCE m; if (FAILED(ctx->Map(vbRoute, 0, D3D11_MAP_WRITE_DISCARD, 0, &m))) break;
            memcpy(m.pData, v.data(), (size_t)n * 8); ctx->Unmap(vbRoute, 0);
            ctx->IASetVertexBuffers(0, 1, &vbRoute, &strideF, &off); Cb1(0, 0, pass == 0 ? c.cRim : c.cRoute, 1); ctx->Draw(n, 0);
        }
    }
    // 5. the buildings (the picture without them is kept, for the see-through ring round the marker)
    ctx->OMSetRenderTargets(0, 0, 0); ctx->CopyResource(texG, texC);
    ctx->OMSetRenderTargets(2, both, dsv); ctx->OMSetDepthStencilState(dsOn, 0); ctx->OMSetBlendState(bsOpaque, 0, ~0u);
    ctx->IASetInputLayout(ilCity); ctx->IASetVertexBuffers(0, 1, &vbCity, &strideC, &off); ctx->VSSetShader(vsCity, 0, 0); ctx->PSSetShader(psCity, 0, 0);
    for (int y = cy0; y <= cy1; y++) for (int x = cx0; x <= cx1; x++)
    {
        const Cell& k = cells[(size_t)y * cityCols + x]; if (!k.count) continue;
        Cb1(cityX0 + (x + 0.5f) * cityCell, cityY0 + (y + 0.5f) * cityCell, 0, 0); ctx->Draw(k.count, k.first);
    }
    // 6. down to the picture
    D3D11_VIEWPORT vo = { 0, 0, PW, PH, 0, 1 }; ctx->RSSetViewports(1, &vo);
    ctx->OMSetRenderTargets(1, &rtOut, 0); ctx->OMSetDepthStencilState(dsOff, 0);
    ID3D11ShaderResourceView *in2[3] = { srC, srD, srG }, *nul3[3] = { 0, 0, 0 }; ctx->PSSetShaderResources(0, 3, in2); FullScreen(psFinal); ctx->PSSetShaderResources(0, 3, nul3);
    ctx->OMSetRenderTargets(0, 0, 0);

    ctx->CopyResource(texRead, texOut);
    D3D11_MAPPED_SUBRESOURCE m; HRESULT hr = ctx->Map(texRead, 0, D3D11_MAP_READ, 0, &m);
    if (FAILED(hr))
    {
        HRESULT why = dev->GetDeviceRemovedReason(); Err("read back: %08lx (device: %08lx)", hr, why);
        if (FAILED(why)) Close();       // the device is gone (driver restart): the caller starts again with VM_Init
        return 4;
    }
    for (int y = 0; y < f->ph; y++)
    {
        const unsigned char* src = (const unsigned char*)m.pData + (size_t)y * m.RowPitch; unsigned char* dst = (unsigned char*)bgra + (size_t)y * stride;
        memcpy(dst, src, (size_t)f->pw * 4);
        for (int x = 0; x < f->pw; x++) { if (cover) cover[(size_t)y * f->pw + x] = src[x * 4 + 3]; dst[x * 4 + 3] = 255; }
    }
    ctx->Unmap(texRead, 0);
    (void)white; return 0;
}

VM_API int VM_Render(const VMFrame* f, void* bgra, int stride) { Hold h; return Render(f, bgra, stride, 0); }

// The call the game side makes: every value in one float array (see vimap.h), no structs or pointers to line up.
VM_API int VM_Draw(const float* a, int n, void* bgra, int stride, unsigned char* cover)
{
    Hold h;
    if (!a || n < VM_A_COUNT) { Err("VM_Draw: %d values, %d wanted", n, VM_A_COUNT); return 2; }
    VMFrame f; VM_Defaults(&f);
    f.x = a[VM_A_X]; f.y = a[VM_A_Y]; f.heading = atan2f(a[VM_A_SIN], a[VM_A_COS]) * 180 / 3.14159265f; f.s = a[VM_A_S];
    f.pw = (int)(a[VM_A_PW] + 0.5f); f.ph = (int)(a[VM_A_PH] + 0.5f); f.den0 = a[VM_A_DEN0]; f.altA = a[VM_A_ALTA]; f.anchor = a[VM_A_ANCHOR]; f.tk = a[VM_A_TK];
    f.night = a[VM_A_NIGHT]; f.lift = a[VM_A_LIFT]; f.persp = a[VM_A_PERSP]; f.tilt = a[VM_A_TILT]; f.hscale = a[VM_A_HSCALE]; f.hmax = a[VM_A_HMAX];
    f.sink0 = a[VM_A_SINK0]; f.sink1 = a[VM_A_SINK1]; f.haze = a[VM_A_HAZE]; f.shadow = a[VM_A_SHADOW]; f.outline = a[VM_A_OUTLINE]; f.hill = a[VM_A_HILL];
    f.ss = (int)(a[VM_A_SS] + 0.5f); f.lanes = a[VM_A_LANES];
    int pal = (int)(a[VM_A_PALETTE] + 0.5f); f.day = VM_Palette(pal, 0); f.dark = VM_Palette(pal, 1);
    return Render(&f, bgra, stride, cover);
}
