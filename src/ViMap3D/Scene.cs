// ViMap3D scene: what one pause-map frame sends to the game, with no game calls (the offline harness in
// build\c7_zoom\harness renders exactly this through its own sink). Map3D.Frame feeds it the view and a sink that
// calls DRAW_POLY / DRAW_TEXTURED_POLY.
//
// Every face is sent once, front = counter-clockwise seen from outside (roofs and room floors from above, walls from
// outside), so the game's back-face culling hides the far sides. Which screen winding the game keeps is a probe
// question: the sink's Flip swaps it in one place.
//
// Rooms (interiors): at most 3 at a time, from ViInteriors.bin.gz. The player's own room first (on the player's
// floor), then the placements nearest the view target that are on screen, only from zoom MinZoom up. One new room
// is decoded per frame at most (~4 ms); rooms that are no longer wanted are dropped at once, and all of them go with
// the map (Clear; placements with nothing to draw are remembered in Failed until then). A room is drawn as a cutaway at ground level: the building around it is left out, its floor laid
// on the ground, walls (2.6 m) raised and, from FurnitureZoom up, furniture (1.2 m), in the minimap's VI greys. Memory: the mesh only,
// ~30-80 KB a room (vertices in mini space), so at most ~250 KB.
using System;
using System.Collections.Generic;

namespace ViMap3D
{
    public interface ISink
    {
        void Poly(V3 a, V3 b, V3 c, int r, int g, int bl, int al);
        void Tex(V3 a, V3 b, V3 c, string txd, string tex, float ua, float va, float ub, float vb, float uc, float vc, int al);
        /// <summary>A texture dictionary wanted this frame (d: distance from the view target, nearer first); true when it is
        /// loaded and may be drawn. The sink streams it (asks, holds at most a cap, lets go of what isn't wanted).</summary>
        bool Want(string dict, float d);
    }

    public sealed class Room
    {
        public int Place;              // index into Interiors.Places
        public int Floor;
        public V3[] Tri;               // 3 vertices a triangle, mini space, front faces counter-clockwise from outside
        public byte[] Col;             // r, g, b a triangle
        public float Mx, My;           // map units (for the cutaway)
    }

    public static class Scene
    {
        public const float MinZoom = 8f;          // canvas px per map unit (the map opens at ~2.4, its max is 14)
        public const int MaxRooms = 3;
        public const float RoomZ = 2.5f;              // a room's floor, world metres over the ground (over the cells, 1.5 m)
        public const float FurnitureZoom = 24f;   // furniture only from here (a room is ~30 px at the map's max zoom 14)
        public const float BaseMaxZoom = 14f, RoomFill = 0.58f;

        /// <summary>The pause map's zoom limit at a map point. Over a room (its floors' extent + 5 m): the zoom at which that
        /// room's larger side fills RoomFill of the screen height, so each room can be looked into as a plan (a 24/7 goes
        /// deeper than Franklin's house). Elsewhere BaseMaxZoom (the ground and buildings gain no detail past it).</summary>
        public static float MaxZoomAt(float mx, float my)
        {
            float side;
            int p = Interiors.At(Units.WorldX(mx), Units.WorldY(my), 5f, out side);
            if (p < 0) return BaseMaxZoom;
            return Math.Max(BaseMaxZoom, RoomFill * 1080f * Units.K / Math.Max(4f, side));   // px per map unit
        }

        /// <summary>The rooms' share of the triangle budget: a quarter, half once zoomed in enough for furniture (few buildings
        /// are in view then).</summary>
        public static int RoomShare(int budget, float zoom) { return zoom >= FurnitureZoom ? budget / 2 : budget / 4; }
        public static readonly HashSet<int> Failed = new HashSet<int>();   // placements not shown this opening: nothing to draw, or over the rooms' budget
        // [PauseMap] CityStyle (beta 15): the city minimap's look, slate buildings on the vic_ tiles (tools\mapbake\citytiles.py);
        // False: as before, the vix_ tiles and their blue-grey buildings. Set each frame (Map3D.CityNow).
        public static bool CityStyle;
        public static string Px { get { return CityStyle ? "vic_" : "vix_"; } }
        static readonly byte[] Roof0 = { 164, 180, 206 }, Wall0 = { 132, 147, 180 }, RoofN0 = { 50, 66, 112 }, WallN0 = { 42, 56, 101 };
        static readonly byte[] Roof1 = { 134, 142, 160 }, Wall1 = { 101, 109, 129 }, RoofN1 = { 108, 124, 164 }, WallN1 = { 72, 85, 122 };
        static byte[] Roof { get { return CityStyle ? Roof1 : Roof0; } }
        static byte[] Wall { get { return CityStyle ? Wall1 : Wall0; } }
        static byte[] RoofN { get { return CityStyle ? RoofN1 : RoofN0; } }
        static byte[] WallN { get { return CityStyle ? WallN1 : WallN0; } }
        static byte Mix(byte d, byte n, float t) { return (byte)(d + (n - d) * t); }

        // ---------------------------------------------------------------- ground
        // lifts over the ground (world metres; the GPU's depth test sorts them): coarse tiles day 0 / night 0.5, middle
        // tiles day 0.67 / night 0.83, zoom cells day 1 / night 1.5, rooms RoomZ
        public const float LiftN = 0.5f, LiftM = 0.67f, LiftMN = 0.83f, LiftZ = 1f, LiftZN = 1.5f;
        public const float CellOn = 5.5f, CellFull = 6f;   // map zoom where step 30's cells start / are fully in
        // the middle level (C7 (b)): 128-unit tiles vix_mm_ / vix_mmn_<ty>_<tx> (m_ / mn_, 1024 px, 7.875 px a unit, the
        // cells' 8 px gutter), sharp from zoom 3 to 6 where the hd tiles (4 px a unit) go soft; fades in 3 -> 3.5 and
        // stays under the cells
        public const float MidOn = 3f, MidFull = 3.5f;
        // 12 rows (ty) of 8 (tx): '1' where the pack has the tile (build\c7_zoom\mid.py: the 128-unit blocks under the cells)
        public const string MidMask =
            "00000000" + "00010000" + "00000000" + "00000100" + "00000110" + "00000000" +
            "00110010" + "01111000" + "00111000" + "00111000" + "00111000" + "00000000";
        public const float CellU0 = 8f / 1024f, CellU1 = 1016f / 1024f;
        // 24 rows (cy) of 16 (cx): '1' where the vihudfonts pack has the cell (build\c7_zoom\cells.py; as step 30's)
        public const string CellMask =
            "0000000000000000" + "0000000000000000" + "0000000000000000" + "0000001100000000" +
            "0000000000000000" + "0000000000000000" + "0000000000110000" + "0000000000000000" +
            "0000000000100100" + "0000000000000000" + "0000000000000000" + "0000000000000000" +
            "0000000000001000" + "0000011100000000" + "0001111111000000" + "0000111111000000" +
            "0000111111000000" + "0000011111000000" + "0000011111000000" + "0000011111000000" +
            "0000010111000000" + "0000010000000000" + "0000000000000000" + "0000000000000000";

        public static int Ground(ISink s, ref View v, float n, int alpha)
        {
            int tris = Tiles(s, n, alpha);
            if (v.Zoom < MidOn) return tris;
            float x0, y0, x1, y1;
            if (!Lod.Covered(ref v, out x0, out y0, out x1, out y1)) return tris;
            tris += Mid(s, ref v, n, alpha, x0, y0, x1, y1);
            if (v.Zoom < CellOn) return tris;
            // step 30's 64-unit cells (vix_mz_ / vix_mzn_<cy>_<cx>, 15.75 px a unit) in the ground the view covers
            float fade = Math.Min(1f, (v.Zoom - CellOn) / (CellFull - CellOn));
            bool day = n < 0.999f, night = n > 0.001f;
            for (int gy = Math.Max(0, (int)(y0 / 64f)); gy <= Math.Min(23, (int)(y1 / 64f)); gy++)
                for (int gx = Math.Max(0, (int)(x0 / 64f)); gx <= Math.Min(15, (int)(x1 / 64f)); gx++)
                {
                    if (CellMask[gy * 16 + gx] != '1') continue;
                    string rc = gy + "_" + gx;
                    float dx = gx * 64f + 32f - v.Mx, dy = gy * 64f + 32f - v.My, d = dx * dx + dy * dy;
                    bool ok = true;
                    if (day) ok &= s.Want(Px + "mz_" + rc, d);
                    if (night) ok &= s.Want(Px + "mzn_" + rc, d);
                    if (!ok) continue;
                    V3 a = City.Mini(Units.WorldX(gx * 64), Units.WorldY(gy * 64), 0), b = City.Mini(Units.WorldX(gx * 64 + 64), Units.WorldY(gy * 64), 0);
                    V3 dd = City.Mini(Units.WorldX(gx * 64), Units.WorldY(gy * 64 + 64), 0), e = City.Mini(Units.WorldX(gx * 64 + 64), Units.WorldY(gy * 64 + 64), 0);
                    if (day) { Quad(s, a, b, e, dd, Px + "mz_" + rc, "z_" + rc, CellU0, CellU1, (int)(alpha * fade), LiftZ * City.Scale); tris += 2; }
                    if (night) { Quad(s, a, b, e, dd, Px + "mzn_" + rc, "zn_" + rc, CellU0, CellU1, (int)(alpha * fade * n), LiftZN * City.Scale); tris += 2; }
                }
            return tris;
        }

        // the middle tiles in the ground the view covers (x0..y1 in map units)
        static int Mid(ISink s, ref View v, float n, int alpha, float x0, float y0, float x1, float y1)
        {
            int tris = 0;
            float fade = Math.Min(1f, (v.Zoom - MidOn) / (MidFull - MidOn));
            bool day = n < 0.999f, night = n > 0.001f;
            for (int gy = Math.Max(0, (int)(y0 / 128f)); gy <= Math.Min(11, (int)(y1 / 128f)); gy++)
                for (int gx = Math.Max(0, (int)(x0 / 128f)); gx <= Math.Min(7, (int)(x1 / 128f)); gx++)
                {
                    if (MidMask[gy * 8 + gx] != '1') continue;
                    // hidden under four full cells: not streamed
                    if (v.Zoom >= CellFull && CellMask[gy * 32 + gx * 2] == '1' && CellMask[gy * 32 + gx * 2 + 1] == '1'
                        && CellMask[gy * 32 + 16 + gx * 2] == '1' && CellMask[gy * 32 + 16 + gx * 2 + 1] == '1') continue;
                    string rc = gy + "_" + gx;
                    float dx = gx * 128f + 64f - v.Mx, dy = gy * 128f + 64f - v.My, d = dx * dx + dy * dy;
                    bool ok = true;
                    if (day) ok &= s.Want(Px + "mm_" + rc, d);
                    if (night) ok &= s.Want(Px + "mmn_" + rc, d);
                    if (!ok) continue;
                    V3 a = City.Mini(Units.WorldX(gx * 128), Units.WorldY(gy * 128), 0), b = City.Mini(Units.WorldX(gx * 128 + 128), Units.WorldY(gy * 128), 0);
                    V3 dd = City.Mini(Units.WorldX(gx * 128), Units.WorldY(gy * 128 + 128), 0), e = City.Mini(Units.WorldX(gx * 128 + 128), Units.WorldY(gy * 128 + 128), 0);
                    if (day) { Quad(s, a, b, e, dd, Px + "mm_" + rc, "m_" + rc, CellU0, CellU1, (int)(alpha * fade), LiftM * City.Scale); tris += 2; }
                    if (night) { Quad(s, a, b, e, dd, Px + "mmn_" + rc, "mn_" + rc, CellU0, CellU1, (int)(alpha * fade * n), LiftMN * City.Scale); tris += 2; }
                }
            return tris;
        }

        static int Tiles(ISink s, float n, int alpha)
        {

            const float u0 = 2f / 516f, u1 = 514f / 516f;
            bool hd = s.Want(Px + "maphd", -1f);
            bool hdn = n > 0.001f && s.Want(Px + "maphdn", -1f);
            int tris = 0;
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 2; c++)
                {
                    V3 a = City.Mini(Units.WorldX(c * 512), Units.WorldY(r * 512), 0), b = City.Mini(Units.WorldX(c * 512 + 512), Units.WorldY(r * 512), 0);
                    V3 d = City.Mini(Units.WorldX(c * 512), Units.WorldY(r * 512 + 512), 0), e = City.Mini(Units.WorldX(c * 512 + 512), Units.WorldY(r * 512 + 512), 0);
                    string rc = r + "_" + c;
                    if (n < 0.999f || !hdn)
                    {
                        if (hd) tris += Split(s, a, b, e, d, Px + "maphd", "h_" + rc, u0, u1, alpha, 0f);
                        else tris += Split(s, a, b, e, d, "vipause", "m_" + rc, 0f, 1f, alpha, 0f);
                    }
                    if (hdn) tris += Split(s, a, b, e, d, Px + "maphdn", "hn_" + rc, u0, u1, (int)(alpha * n), LiftN * City.Scale);
                }
            return tris;
        }

        // Beta 14 (the ground and roads gone, grey with the near buildings left, Enhanced): a coarse tile is half the city
        // wide, so zoomed in its two triangles reach far past the screen and behind the camera, and are lost whole when the
        // game drops one. In pieces only what is out of view can go.
        public const int Pieces = 4;
        static int Split(ISink s, V3 a, V3 b, V3 e, V3 d, string txd, string tex, float u0, float u1, int alpha, float lift)
        {
            for (int i = 0; i < Pieces; i++)
                for (int j = 0; j < Pieces; j++)
                {
                    float l = (float)i / Pieces, r = (float)(i + 1) / Pieces, t = (float)j / Pieces, m = (float)(j + 1) / Pieces;
                    V3 p0 = At(a, b, e, d, l, t), p1 = At(a, b, e, d, r, t), p2 = At(a, b, e, d, r, m), p3 = At(a, b, e, d, l, m);
                    p0.Z += lift; p1.Z += lift; p2.Z += lift; p3.Z += lift;
                    float ul = u0 + (u1 - u0) * l, ur = u0 + (u1 - u0) * r, vt = u0 + (u1 - u0) * t, vb = u0 + (u1 - u0) * m;
                    if ((p1.X - p0.X) * (p2.Y - p0.Y) - (p2.X - p0.X) * (p1.Y - p0.Y) > 0)
                    {
                        s.Tex(p0, p1, p2, txd, tex, ul, vt, ur, vt, ur, vb, alpha);
                        s.Tex(p0, p2, p3, txd, tex, ul, vt, ur, vb, ul, vb, alpha);
                    }
                    else
                    {
                        s.Tex(p0, p2, p1, txd, tex, ul, vt, ur, vb, ur, vt, alpha);
                        s.Tex(p0, p3, p2, txd, tex, ul, vt, ul, vb, ur, vb, alpha);
                    }
                }
            return Pieces * Pieces * 2;
        }

        static V3 At(V3 a, V3 b, V3 e, V3 d, float u, float v)
        {
            float wa = (1f - u) * (1f - v), wb = u * (1f - v), we = u * v, wd = (1f - u) * v;
            V3 p = a;
            p.X = a.X * wa + b.X * wb + e.X * we + d.X * wd;
            p.Y = a.Y * wa + b.Y * wb + e.Y * we + d.Y * wd;
            p.Z = a.Z * wa + b.Z * wb + e.Z * we + d.Z * wd;
            return p;
        }

        // a, b, e, d: the tile's corners at (u0,v0) (u1,v0) (u1,v1) (u0,v1); sent counter-clockwise from above
        static void Quad(ISink s, V3 a, V3 b, V3 e, V3 d, string txd, string tex, float u0, float u1, int alpha, float lift)
        {
            a.Z += lift; b.Z += lift; e.Z += lift; d.Z += lift;
            bool ccw = (b.X - a.X) * (e.Y - a.Y) - (e.X - a.X) * (b.Y - a.Y) > 0;
            if (ccw)
            {
                s.Tex(a, b, e, txd, tex, u0, u0, u1, u0, u1, u1, alpha);
                s.Tex(a, e, d, txd, tex, u0, u0, u1, u1, u0, u1, alpha);
            }
            else
            {
                s.Tex(a, e, b, txd, tex, u0, u0, u1, u1, u1, u0, alpha);
                s.Tex(a, d, e, txd, tex, u0, u0, u0, u1, u1, u1, alpha);
            }
        }

        // ---------------------------------------------------------------- buildings
        // GTA VI's roofs have a thin darker outline (vimap_6 / vimap_10): a band ~1.3 canvas px wide just inside each roof
        // edge, on the roof plane, lifted a little; only on buildings at least OutlineMinPx across (Lod counts it)
        public const float OutlinePx = 1.3f, OutlineMinPx = 8f;
        static readonly byte[] Line0 = { 116, 130, 166 }, LineN0 = { 38, 51, 95 }, Line1 = { 80, 86, 100 }, LineN1 = { 62, 72, 100 };
        static byte[] Line { get { return CityStyle ? Line1 : Line0; } }
        static byte[] LineN { get { return CityStyle ? LineN1 : LineN0; } }
        public static bool Outlined(City city, int b, float zoom) { return city.Size[b] * zoom >= OutlineMinPx; }

        public static int Buildings(ISink s, City city, List<int> ids, List<Room> rooms, float n, int alpha)
        {
            return Buildings(s, city, ids, rooms, n, alpha, 0f);
        }

        public static int Buildings(ISink s, City city, List<int> ids, List<Room> rooms, float n, int alpha, float zoom)
        {
            byte lr = Mix(Line[0], LineN[0], n), lg = Mix(Line[1], LineN[1], n), lb = Mix(Line[2], LineN[2], n);
            float w = zoom > 0f ? OutlinePx * Units.K * City.Scale / zoom : 0f;   // mini units per canvas px at the target
            float lift = 0.15f * City.Scale;
            byte rr = Mix(Roof[0], RoofN[0], n), rg = Mix(Roof[1], RoofN[1], n), rb = Mix(Roof[2], RoofN[2], n);
            byte wr = Mix(Wall[0], WallN[0], n), wg = Mix(Wall[1], WallN[1], n), wb = Mix(Wall[2], WallN[2], n);
            V3[] roof = city.Roof, wall = city.Wall;
            int tris = 0;
            foreach (int b in ids)
            {
                if (Encloses(city, b, rooms)) continue;          // drawn as a cut section below, picked or not
                for (int i = city.WallStart[b], q = i / 4; i < city.WallStart[b + 1]; i += 4, q++)
                {
                    float sh = city.WallShade[q];
                    int cr = (int)(wr * sh), cg = (int)(wg * sh), cb = (int)(wb * sh);
                    s.Poly(wall[i], wall[i + 1], wall[i + 2], cr, cg, cb, alpha);
                    s.Poly(wall[i], wall[i + 2], wall[i + 3], cr, cg, cb, alpha);
                    tris += 2;
                }
                for (int i = city.RoofStart[b]; i < city.RoofStart[b + 1]; i += 3, tris++)
                    s.Poly(roof[i], roof[i + 1], roof[i + 2], rr, rg, rb, alpha);
                if (w > 0f && Outlined(city, b, zoom)) tris += Outline(s, city, b, w, lift, lr, lg, lb, alpha);
            }
            return tris;
        }

        // the roof's outline: for each wall quad (a0, a1, t1, t0) the top edge t0 -> t1, a band of width w toward the
        // building's middle, wound as the roof's own triangles are (seen from above)
        static int Outline(ISink s, City city, int b, float w, float lift, byte r, byte g, byte bl, int alpha)
        {
            V3[] wall = city.Wall, roof = city.Roof;
            int r0 = city.RoofStart[b], w0 = city.WallStart[b], w1 = city.WallStart[b + 1];
            if (w1 <= w0) return 0;
            float up = 1f;
            if (city.RoofStart[b + 1] > r0) up = V3.Cross(roof[r0 + 1] - roof[r0], roof[r0 + 2] - roof[r0]).Z >= 0f ? 1f : -1f;
            float cx = 0f, cy = 0f; int k = 0;
            for (int i = w0; i < w1; i += 4, k++) { cx += wall[i + 3].X; cy += wall[i + 3].Y; }
            cx /= k; cy /= k;
            int tris = 0;
            for (int i = w0; i < w1; i += 4)
            {
                V3 t1 = wall[i + 2], t0 = wall[i + 3];
                float ex = t1.X - t0.X, ey = t1.Y - t0.Y, len = (float)Math.Sqrt(ex * ex + ey * ey);
                if (len < 1e-6f) continue;
                float nx = -ey / len, ny = ex / len;
                if (nx * (cx - t0.X) + ny * (cy - t0.Y) < 0f) { nx = -nx; ny = -ny; }
                float ww = Math.Min(w, len * 0.5f);
                V3 p0 = new V3(t0.X, t0.Y, t0.Z + lift), p1 = new V3(t1.X, t1.Y, t1.Z + lift);
                V3 p2 = new V3(t1.X + nx * ww, t1.Y + ny * ww, t1.Z + lift), p3 = new V3(t0.X + nx * ww, t0.Y + ny * ww, t0.Z + lift);
                bool keep = V3.Cross(p1 - p0, p2 - p0).Z * up >= 0f;
                if (keep) { s.Poly(p0, p1, p2, r, g, bl, alpha); s.Poly(p0, p2, p3, r, g, bl, alpha); }
                else { s.Poly(p0, p2, p1, r, g, bl, alpha); s.Poly(p0, p3, p2, r, g, bl, alpha); }
                tris += 2;
            }
            return tris;
        }

        /// <summary>The buildings round the shown rooms as cut sections (from the grid, so a tower the LOD left out still
        /// shows its section). Before Lod.Pick, so its budget counts them.</summary>
        public static int Sections(ISink s, City city, List<Room> rooms, float n, int alpha)
        {
            byte wr = Mix(Wall[0], WallN[0], n), wg = Mix(Wall[1], WallN[1], n), wb = Mix(Wall[2], WallN[2], n);
            int tris = 0;
            var done = new HashSet<int>();
            foreach (Room r in rooms)
            {
                int gx = (int)(r.Mx / City.Cell), gy = (int)(r.My / City.Cell);
                for (int y = Math.Max(0, gy - 1); y <= Math.Min(City.GH - 1, gy + 1); y++)
                    for (int x = Math.Max(0, gx - 1); x <= Math.Min(City.GW - 1, gx + 1); x++)
                    {
                        List<int> cell = city.Grid[y * City.GW + x];
                        if (cell == null) continue;
                        foreach (int b in cell)
                            if (done.Add(b) && Encloses(city, b, rooms)) tris += Section(s, city, b, wr, wg, wb, alpha);
                    }
            }
            return tris;
        }

        public const float SectionTop = RoomZ + 1f;           // the cut: the building's walls up to 1 m above the shown floor
        public const int GhostAlpha = 46;                     // the rest of its walls, faint, no roof

        // a building around a shown room, as a cut section: low walls seen from both sides (you look into the cut) and
        // a faint full-height ghost of the outside
        static int Section(ISink s, City city, int b, byte wr, byte wg, byte wb, int alpha)
        {
            V3[] wall = city.Wall; int tris = 0;
            float cut = SectionTop * City.Scale;
            int ga = alpha * GhostAlpha / 255;
            for (int i = city.WallStart[b], q = i / 4; i < city.WallStart[b + 1]; i += 4, q++)
            {
                float sh = city.WallShade[q];
                int cr = (int)(wr * sh), cg = (int)(wg * sh), cb = (int)(wb * sh);
                V3 a0 = wall[i], a1 = wall[i + 1], t1 = wall[i + 2], t0 = wall[i + 3];
                V3 c1 = a1, c0 = a0; c1.Z = a1.Z + cut; c0.Z = a0.Z + cut;
                s.Poly(a0, a1, c1, cr, cg, cb, alpha); s.Poly(a0, c1, c0, cr, cg, cb, alpha);
                s.Poly(a0, c1, a1, cr, cg, cb, alpha); s.Poly(a0, c0, c1, cr, cg, cb, alpha);    // the inside face
                if (t0.Z > c0.Z) { s.Poly(c0, c1, t1, cr, cg, cb, ga); s.Poly(c0, t1, t0, cr, cg, cb, ga); tris += 2; }
                tris += 4;
            }
            return tris;
        }

        public static bool Encloses(City city, int b, List<Room> rooms)
        {
            for (int k = 0; k < rooms.Count; k++)
            {
                float h = city.Size[b] * 0.5f;
                if (Math.Abs(rooms[k].Mx - city.Cx[b]) <= h && Math.Abs(rooms[k].My - city.Cy[b]) <= h) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- rooms
        public static int Rooms(ISink s, List<Room> rooms, int alpha)
        {
            int tris = 0;
            foreach (Room r in rooms)
            {
                for (int t = 0, c = 0; t < r.Tri.Length; t += 3, c += 3, tris++)
                    s.Poly(r.Tri[t], r.Tri[t + 1], r.Tri[t + 2], r.Col[c], r.Col[c + 1], r.Col[c + 2], alpha);
            }
            return tris;
        }

        /// <summary>
        /// Brings the room set up to date for this view: wanted = the player's room (playerPlace, or -1) then the nearest
        /// on-screen placements to the target, MaxRooms in all, none below minZoom except the player's. Drops the unwanted
        /// at once, decodes at most one new room per call. Returns true when it decoded one.
        /// </summary>
        public static bool UpdateRooms(List<Room> rooms, ref View v, int playerPlace, float playerZ, float minZoom, int maxTris)
        {
            Placement[] pl = Interiors.Places;
            var want = new List<int>(MaxRooms);
            if (playerPlace >= 0 && playerPlace < pl.Length) want.Add(playerPlace);
            if (v.Zoom >= minZoom)
            {
                // nearest first among those on screen
                var cand = new List<long>();
                for (int i = 0; i < pl.Length; i++)
                {
                    if (i == playerPlace) continue;
                    float sx, sy;
                    if (!v.Project(pl[i].X, pl[i].Y, 0f, out sx, out sy)) continue;
                    if (sx < 0 || sy < 0 || sx > v.CanvasW || sy > 1080f) continue;
                    float dx = Units.MapX(pl[i].X) - v.Mx, dy = Units.MapY(pl[i].Y) - v.My;
                    cand.Add(((long)(dx * dx + dy * dy) << 16) | (long)i);
                }
                cand.Sort();
                for (int k = 0; k < cand.Count && want.Count < MaxRooms; k++) want.Add((int)(cand[k] & 0xFFFF));
            }
            // the nearest MaxRooms only: one that failed (empty or over budget) isn't replaced by a farther one, so a
            // view costs at most MaxRooms decodes an opening
            for (int k = want.Count - 1; k >= 0; k--) if (Failed.Contains(want[k])) want.RemoveAt(k);
            for (int k = rooms.Count - 1; k >= 0; k--) if (!want.Contains(rooms[k].Place)) rooms.RemoveAt(k);
            foreach (int p in want)
            {
                bool have = false;
                foreach (Room r in rooms) if (r.Place == p) { have = true; break; }
                if (have) continue;
                Room nr = Build(p, p == playerPlace ? playerZ : float.NaN, v.Zoom >= FurnitureZoom);
                int have2 = 0; foreach (Room r in rooms) have2 += r.Tri.Length / 3;
                // the rooms' share of the budget (the player's own room always shows): one that doesn't fit is skipped for
                // this opening (a room is ~30 px at the map's max zoom; the city matters more)
                if (nr != null && (p == playerPlace || have2 + nr.Tri.Length / 3 <= maxTris)) rooms.Add(nr); else Failed.Add(p);
                return true;                                   // one decode a frame
            }
            return false;
        }

        static readonly byte[] FloorC = { 138, 136, 132 }, FurnC = { 128, 126, 122 }, FurnSide = { 104, 104, 101 }, WallTop = { 206, 205, 200 }, WallSide = { 172, 172, 169 };

        /// <summary>A placed interior's floor as a mesh in mini space (floor at the player's height, else the lowest).</summary>
        public static Room Build(int place, float worldZ, bool furniture)
        {
            Placement p = Interiors.Places[place];
            InteriorPlan plan = Interiors.Get(p.Arch);
            if (plan == null || plan.Floors.Length == 0) return null;
            int fi = float.IsNaN(worldZ) ? 0 : plan.FloorAt(worldZ - p.Z);
            InteriorFloor f = plan.Floors[fi];
            var tri = new List<V3>(); var col = new List<byte>();
            const float z0 = RoomZ;
            foreach (InteriorPoly q in f.Floor) Cap(p, q, z0, FloorC, tri, col);
            if (furniture) foreach (InteriorPoly q in f.Furniture) { Sides(p, q, z0, z0 + f.FurnitureHeight, FurnSide, tri, col); Cap(p, q, z0 + f.FurnitureHeight, FurnC, tri, col); }
            foreach (InteriorPoly q in f.Walls) { Sides(p, q, z0, z0 + f.WallHeight, WallSide, tri, col); Cap(p, q, z0 + f.WallHeight, WallTop, tri, col); }
            return new Room { Place = place, Floor = fi, Tri = tri.ToArray(), Col = col.ToArray(), Mx = Units.MapX(p.X), My = Units.MapY(p.Y) };
        }

        static V3 At(Placement p, float lx, float ly, float z)
        {
            float wx, wy; p.ToWorld(lx, ly, out wx, out wy);
            return City.Mini(wx, wy, z);
        }

        static void Cap(Placement p, InteriorPoly q, float z, byte[] c, List<V3> tri, List<byte> col)
        {
            for (int t = 0; t + 2 < q.Tris.Length; t += 3)
            {
                V3 a = At(p, q.X[q.Tris[t]], q.Y[q.Tris[t]], z), b = At(p, q.X[q.Tris[t + 1]], q.Y[q.Tris[t + 1]], z), d = At(p, q.X[q.Tris[t + 2]], q.Y[q.Tris[t + 2]], z);
                if ((b.X - a.X) * (d.Y - a.Y) - (d.X - a.X) * (b.Y - a.Y) < 0) { V3 tt = b; b = d; d = tt; }
                tri.Add(a); tri.Add(b); tri.Add(d); col.Add(c[0]); col.Add(c[1]); col.Add(c[2]);
            }
        }

        static void Sides(Placement p, InteriorPoly q, float z0, float z1, byte[] c, List<V3> tri, List<byte> col)
        {
            V3 light = new V3(-0.45f, 0.35f, 0.82f).Norm();
            for (int r = 0; r + 1 < q.RingStart.Length; r++)
            {
                int s0 = q.RingStart[r], n = q.RingStart[r + 1] - s0;
                if (n < 3) continue;
                // which side of the edges the solid is on: inside an outer ring (r == 0), outside a hole; left of the
                // edges when that ring runs counter-clockwise (area > 0) for an outer ring, clockwise for a hole
                float area = 0f;
                for (int i = 0; i < n; i++) { int j = (i + 1) % n; area += q.X[s0 + i] * q.Y[s0 + j] - q.X[s0 + j] * q.Y[s0 + i]; }
                bool solidLeft = (area > 0) == (r == 0);
                for (int i = 0; i < n; i++)
                {
                    int i0 = s0 + i, i1 = s0 + (i + 1) % n;
                    float dx = q.X[i1] - q.X[i0], dy = q.Y[i1] - q.Y[i0];
                    if (dx * dx + dy * dy < 1e-4f) continue;
                    // outward (local): right of the edge when the solid is on its left
                    float ox = solidLeft ? dy : -dy, oy = solidLeft ? -dx : dx;
                    V3 a0 = At(p, q.X[i0], q.Y[i0], z0), a1 = At(p, q.X[i1], q.Y[i1], z0), b1 = At(p, q.X[i1], q.Y[i1], z1), b0 = At(p, q.X[i0], q.Y[i0], z1);
                    V3 outM = At(p, (q.X[i0] + q.X[i1]) / 2 + ox, (q.Y[i0] + q.Y[i1]) / 2 + oy, z0) - At(p, (q.X[i0] + q.X[i1]) / 2, (q.Y[i0] + q.Y[i1]) / 2, z0);
                    if (V3.Dot(V3.Cross(a1 - a0, b0 - a0), outM) < 0) { V3 t = a0; a0 = a1; a1 = t; t = b0; b0 = b1; b1 = t; }
                    float sh = 0.72f + 0.28f * Math.Max(0f, V3.Dot(outM.Norm(), light));
                    byte cr = (byte)(c[0] * sh), cg = (byte)(c[1] * sh), cb = (byte)(c[2] * sh);
                    tri.Add(a0); tri.Add(a1); tri.Add(b1); col.Add(cr); col.Add(cg); col.Add(cb);
                    tri.Add(a0); tri.Add(b1); tri.Add(b0); col.Add(cr); col.Add(cg); col.Add(cb);
                }
            }
        }
    }
}
