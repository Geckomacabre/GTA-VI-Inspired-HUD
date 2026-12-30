// Offline preview: draws minimap pictures with the game's renderer, no game needed.
//   preview <data folder> <out folder> <shots.txt>
// A shot is one line: a name, then key=value pairs (see Set below). '#' starts a comment. route=x,y;x,y;... or route=@file.
#include <windows.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <string>
#include <vector>
#include "vimap.h"

static std::vector<float> route;
static void Route(const char* v)
{
    route.clear(); std::string s = v;
    if (!s.empty() && s[0] == '@') { FILE* f = fopen(s.c_str() + 1, "rb"); s.clear(); if (f) { char b[4096]; size_t n; while ((n = fread(b, 1, sizeof b, f)) > 0) s.append(b, n); fclose(f); } }
    const char* p = s.c_str();
    while (*p) { char* e; float x = strtof(p, &e); if (e == p) { p++; continue; } p = e; while (*p == ',' || *p == ' ') p++; float y = strtof(p, &e); if (e == p) break; p = e; route.push_back(x); route.push_back(y); }
}
static void Set(VMFrame& f, const char* k, const char* v)
{
    float x = (float)atof(v);
    if (!strcmp(k, "x")) f.x = x; else if (!strcmp(k, "y")) f.y = x; else if (!strcmp(k, "heading")) f.heading = x; else if (!strcmp(k, "s")) f.s = x;
    else if (!strcmp(k, "pw")) f.pw = (int)x; else if (!strcmp(k, "ph")) f.ph = (int)x; else if (!strcmp(k, "den0")) f.den0 = x; else if (!strcmp(k, "alta")) f.altA = x;
    else if (!strcmp(k, "night")) f.night = x; else if (!strcmp(k, "lift")) f.lift = x; else if (!strcmp(k, "persp")) f.persp = x; else if (!strcmp(k, "tilt")) f.tilt = x;
    else if (!strcmp(k, "hscale")) f.hscale = x; else if (!strcmp(k, "hmax")) f.hmax = x; else if (!strcmp(k, "sink0")) f.sink0 = x; else if (!strcmp(k, "sink1")) f.sink1 = x;
    else if (!strcmp(k, "haze")) f.haze = x; else if (!strcmp(k, "shadow")) f.shadow = x; else if (!strcmp(k, "outline")) f.outline = x; else if (!strcmp(k, "hill")) f.hill = x;
    else if (!strcmp(k, "ortho")) f.ortho = x; else if (!strcmp(k, "routew")) f.routeW = x; else if (!strcmp(k, "ss")) f.ss = (int)x;
    else if (!strcmp(k, "flood")) sscanf(v, "%f,%f,%f,%f", &f.flood[0], &f.flood[1], &f.flood[2], &f.flood[3]);
    else if (!strcmp(k, "route")) Route(v);
    else if (!strcmp(k, "anchor")) f.anchor = x; else if (!strcmp(k, "tk")) f.tk = x;
    else if (!strcmp(k, "pal")) { f.day = VM_Palette((int)x, 0); f.dark = VM_Palette((int)x, 1); }
    else printf("  unknown key %s\n", k);
}
int wmain(int argc, wchar_t** argv)
{
    if (argc < 4) { printf("preview <data folder> <out folder> <shots.txt>\n"); return 2; }
    if (VM_Init(argv[1])) { printf("init: %s\n", VM_Error()); return 1; }
    FILE* sf = _wfopen(argv[3], L"rb"); if (!sf) { printf("no shots file\n"); return 1; }
    static char line[1 << 20]; int made = 0; LARGE_INTEGER qf; QueryPerformanceFrequency(&qf);
    while (fgets(line, sizeof line, sf))
    {
        char* h = strchr(line, '#'); if (h) *h = 0;
        char* name = strtok(line, " \t\r\n"); if (!name) continue;
        VMFrame f; VM_Defaults(&f); route.clear();
        for (char* t = strtok(0, " \t\r\n"); t; t = strtok(0, " \t\r\n")) { char* e = strchr(t, '='); if (!e) continue; *e = 0; Set(f, t, e + 1); }
        f.route = route.empty() ? 0 : route.data(); f.routeN = (int)route.size() / 2;
        std::vector<unsigned char> px((size_t)f.pw * f.ph * 4);
        LARGE_INTEGER a, b; int r = 0; double best = 1e9;
        for (int i = 0; i < 4 && !r; i++) { QueryPerformanceCounter(&a); r = VM_Render(&f, px.data(), f.pw * 4); QueryPerformanceCounter(&b); double ms = (b.QuadPart - a.QuadPart) * 1000.0 / qf.QuadPart; if (ms < best) best = ms; }
        if (r) { printf("%s: %s\n", name, VM_Error()); continue; }
        wchar_t path[1024]; swprintf(path, 1024, L"%ls\\%hs.bmp", argv[2], name);
        FILE* o = _wfopen(path, L"wb"); if (!o) { printf("cannot write %ls\n", path); continue; }
        BITMAPFILEHEADER bf = { 0x4D42, (DWORD)(54 + px.size()), 0, 0, 54 }; BITMAPINFOHEADER bi = { 40, f.pw, -f.ph, 1, 32, 0, 0, 0, 0, 0, 0 };
        fwrite(&bf, 14, 1, o); fwrite(&bi, 40, 1, o); fwrite(px.data(), 1, px.size(), o); fclose(o);
        printf("%s: %d x %d, %.2f ms\n", name, f.pw, f.ph, best); made++;
    }
    fclose(sf); VM_Close(); printf("%d pictures\n", made); return 0;
}
