// VI Map: the 3D minimap picture, drawn on its own off-screen Direct3D 11 device and handed back as pixels.
// The same code draws in the game (called by ViMinimap.dll) and in the offline preview tool.
#pragma once
#ifdef VIMAP_DLL
#define VM_API extern "C" __declspec(dllexport)
#else
#define VM_API extern "C"
#endif

// Colours are 0..1, in display space.
struct VMPalette
{
    float land[3], road[3], hwy[3], lane[3], path[3], rail[3], water[3], sand[3], green[3];
    float roof[3], wall[3], haze[3], route[3], rim[3], shore[3];
};

struct VMFrame
{
    float x, y;             // the player, world metres
    float heading;          // map rotation in degrees (the old minimap's View theta)
    float s;                // pixels a metre at the player (zoom * unit)
    int   pw, ph;           // picture size in pixels
    float den0, altA;       // HeightCamera: the denominator's base (1 when off) and the upward shift in pixels (0 when off)
    float anchor, tk;       // the player sits this far down the panel (0.85), and the far side is squeezed by this much (0.8): the old View's two constants
    float night;            // 0 day .. 1 night
    float lift;             // a metre of height moves a point this many ground metres up the panel
    float persp;            // 0 = roofs keep their footprint's size, 1 = they grow as a real camera at that tilt would show
    float tilt;             // that camera's tilt below the horizon, degrees (only its tangent is used, with persp)
    float hscale, hmax;     // heights: scale, and the ceiling they are squeezed under (metres): z = h / (1 + h / hmax)
    float sink0, sink1;     // a building lies nearly flat when the player is within sink0 metres of it and stands full from sink1
    float haze, shadow, outline, hill;      // strengths 0..1
    float flood[4];         // wanted flood: colour and amount
    const float* route;     // world x, y pairs
    int   routeN;           // number of points
    float routeW;           // route width in pixels at the player
    int   ss;               // supersampling 1..4
    const VMPalette* day;   // 0 = the built-in ones
    const VMPalette* dark;
    float lanes;            // lane lines 0..1 (they also fade out as the map zooms out)
    float ortho;            // 1: straight down, north up, no perspective (the pause map's tiles are baked with it)
};

VM_API int VM_Init(const wchar_t* dataDir);                 // 0 = ready
VM_API int VM_Render(const VMFrame* f, void* bgra, int stride);   // 0 = drawn; premultiplied BGRA, top row first

// The game side's call. a[] holds VM_A_COUNT values in this order; cover (may be 0) gets pw * ph bytes: how much of each
// pixel a standing building covers. The route and the wanted colour are the caller's: this draws neither.
enum { VM_A_X, VM_A_Y, VM_A_COS, VM_A_SIN, VM_A_S, VM_A_PW, VM_A_PH, VM_A_DEN0, VM_A_ALTA, VM_A_ANCHOR, VM_A_TK, VM_A_NIGHT, VM_A_LIFT, VM_A_PERSP, VM_A_TILT,
       VM_A_HSCALE, VM_A_HMAX, VM_A_SINK0, VM_A_SINK1, VM_A_HAZE, VM_A_SHADOW, VM_A_OUTLINE, VM_A_HILL, VM_A_SS, VM_A_PALETTE, VM_A_LANES, VM_A_COUNT };
VM_API int VM_Draw(const float* a, int n, void* bgra, int stride, unsigned char* cover);
VM_API void VM_Defaults(VMFrame* f);
VM_API const VMPalette* VM_Palette(int which, int night);
VM_API const char* VM_Error();
VM_API void VM_Close();
