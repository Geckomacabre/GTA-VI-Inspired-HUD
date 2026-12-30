// ViMap3D core: the city's vectors as a 3D miniature, the view, and the projection the HUD uses for its blips.
// No game calls in this file (the offline harness in build\c7_zoom\harness compiles it as it is).
//
// Data: ViMinimap's map data (MMV1 layers + BLD1 building heights), the same file the 3D minimap draws from.
// Units: world metres (wx, wy, wz) and the pause map's map units (mx = (wx + 4118.697) / 8.724844,
// my = (8361.491 - wy) / 8.724844). The miniature is the world scaled by Scale round WorldC and placed at Origin, high
// above the sea, so no game geometry is near it.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace ViMap3D
{
    public struct V3
    {
        public float X, Y, Z;
        public V3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static V3 operator +(V3 a, V3 b) { return new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static V3 operator -(V3 a, V3 b) { return new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static V3 operator *(V3 a, float s) { return new V3(a.X * s, a.Y * s, a.Z * s); }
        public static float Dot(V3 a, V3 b) { return a.X * b.X + a.Y * b.Y + a.Z * b.Z; }
        public static V3 Cross(V3 a, V3 b) { return new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X); }
        public V3 Norm() { float l = (float)Math.Sqrt(X * X + Y * Y + Z * Z); return l > 1e-9f ? this * (1f / l) : this; }
    }

    public static class Units
    {
        public const float K = 8.724844f, X0 = -4118.697f, YT = 8361.491f;
        public static float MapX(float wx) { return (wx - X0) / K; }
        public static float MapY(float wy) { return (YT - wy) / K; }
        public static float WorldX(float mx) { return mx * K + X0; }
        public static float WorldY(float my) { return YT - my * K; }
    }

    /// <summary>The miniature: every vertex already in mini space; buildings bucketed by 32-unit map cells.</summary>
    public sealed class City
    {
        public const float Scale = 1f / 25f;
        public static readonly V3 Origin = new V3(-3300f, -2900f, 1400f);   // above open sea, south-west of the city
        public static readonly V3 WorldC = new V3(Units.WorldX(512f), Units.WorldY(768f), 0f);

        public static V3 Mini(float wx, float wy, float wz) { return new V3(Origin.X + (wx - WorldC.X) * Scale, Origin.Y + (wy - WorldC.Y) * Scale, Origin.Z + wz * Scale); }

        // building b: roof triangles RoofStart[b]..RoofStart[b+1] (3 vertices each in Roof), walls WallStart[b].. (4 each, quads)
        public V3[] Roof, Wall;
        public float[] WallShade;            // per quad, 0..1 (light from the south-west, high)
        public int[] RoofStart, WallStart;
        public float[] Cx, Cy, Size, Height; // map units (centre), extent in map units, height in metres
        public int Count;
        public const int Cell = 32, GW = 1024 / Cell, GH = 1536 / Cell;
        public List<int>[] Grid;
        public int Triangles;

        public static byte[] Unzip(Stream s)
        {
            using (var g = new GZipStream(s, CompressionMode.Decompress))
            using (var m = new MemoryStream()) { g.CopyTo(m); return m.ToArray(); }
        }

        public static City Parse(byte[] d)
        {
            if (d.Length < 28 || Encoding.ASCII.GetString(d, 0, 4) != "MMV1") throw new InvalidDataException("not MMV1");
            int o = 20, n = BitConverter.ToInt32(d, o); o += 4;
            float[] bx = null; int[] btri = null;
            for (int i = 0; i < n; i++)
            {
                int li = d[o++], nv = BitConverter.ToInt32(d, o), nt = BitConverter.ToInt32(d, o + 4); o += 8;
                if (li == 0)
                {
                    bx = new float[nv * 2]; Buffer.BlockCopy(d, o, bx, 0, nv * 8);
                    btri = new int[nt * 3]; Buffer.BlockCopy(d, o + nv * 8, btri, 0, nt * 12);
                }
                o += nv * 8 + nt * 12;
            }
            if (bx == null || o + 8 > d.Length || Encoding.ASCII.GetString(d, o, 4) != "BLD1") throw new InvalidDataException("no buildings");
            o += 4;
            int nb = BitConverter.ToInt32(d, o); o += 4;
            float[] hts = new float[nb]; Buffer.BlockCopy(d, o, hts, 0, nb * 4); o += nb * 4;
            int nt0 = BitConverter.ToInt32(d, o); o += 4;
            int[] comp = new int[nt0]; Buffer.BlockCopy(d, o, comp, 0, nt0 * 4);
            return Build(bx, btri, hts, comp);
        }

        static void AddWall(float[] xy, int a, int e, float h, float mxc, float myc, V3 light, List<V3> wall, List<float> shade)
        {
            float ax = xy[a * 2], ay = xy[a * 2 + 1], ex = xy[e * 2], ey = xy[e * 2 + 1];
            if (Math.Abs(ex - ax) + Math.Abs(ey - ay) < 1e-4f) return;
            V3 nrm = new V3(ey - ay, -(ex - ax), 0f).Norm();
            if (((ax + ex) / 2 - mxc) * nrm.X + ((ay + ey) / 2 - myc) * nrm.Y < 0) nrm = nrm * -1f;
            // one winding for every face (front = counter-clockwise seen from outside), so the game's culling can be used
            V3 p0 = Mini(ax, ay, 0), p1 = Mini(ex, ey, 0), p2 = Mini(ex, ey, h), p3 = Mini(ax, ay, h);
            V3 outM = Mini((ax + ex) / 2 + nrm.X, (ay + ey) / 2 + nrm.Y, 0) - Mini((ax + ex) / 2, (ay + ey) / 2, 0);
            if (V3.Dot(V3.Cross(p1 - p0, p3 - p0), outM) < 0) { V3 t = p0; p0 = p1; p1 = t; t = p2; p2 = p3; p3 = t; }
            wall.Add(p0); wall.Add(p1); wall.Add(p2); wall.Add(p3);
            shade.Add(0.72f + 0.28f * Math.Max(0f, V3.Dot(nrm, light)));
        }

        // drop points closer than Tol to the line through their neighbours, smallest first
        const float Tol = 0.35f;
        static void Simplify(float[] xy, List<int> p, bool closed)
        {
            bool changed = true;
            while (changed && p.Count > (closed ? 3 : 2))
            {
                changed = false;
                int best = -1; float bestD = Tol;
                int from = closed ? 0 : 1, to = closed ? p.Count : p.Count - 1;
                for (int i = from; i < to; i++)
                {
                    int a = p[(i - 1 + p.Count) % p.Count], b = p[i], c = p[(i + 1) % p.Count];
                    float ax = xy[a * 2], ay = xy[a * 2 + 1], bx = xy[b * 2], by = xy[b * 2 + 1], cx = xy[c * 2], cy = xy[c * 2 + 1];
                    float lx = cx - ax, ly = cy - ay, len = (float)Math.Sqrt(lx * lx + ly * ly);
                    float d = len < 1e-4f ? (float)Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay)) : Math.Abs((bx - ax) * ly - (by - ay) * lx) / len;
                    if (d < bestD) { bestD = d; best = i; }
                }
                if (best >= 0) { p.RemoveAt(best); changed = true; }
            }
        }

        static City Build(float[] xy, int[] tri, float[] hts, int[] comp)
        {
            // the footprints are a triangle soup: weld vertices at the same spot (1 cm) so shared edges are found
            {
                var weld = new Dictionary<long, int>();
                int nv = xy.Length / 2;
                int[] remap = new int[nv];
                for (int v = 0; v < nv; v++)
                {
                    long key = ((long)Math.Round(xy[v * 2] * 100f) << 32) ^ (long)(uint)Math.Round(xy[v * 2 + 1] * 100f);
                    int w; if (!weld.TryGetValue(key, out w)) weld[key] = w = v;
                    remap[v] = w;
                }
                int[] t2 = new int[tri.Length];
                for (int i = 0; i < tri.Length; i++) t2[i] = remap[tri[i]];
                tri = t2;
            }
            int nt = tri.Length / 3, nb = hts.Length;
            var byComp = new List<int>[nb];
            for (int t = 0; t < nt; t++) { int c = comp[t]; if (c < 0 || c >= nb) continue; (byComp[c] ?? (byComp[c] = new List<int>())).Add(t); }
            var c3 = new City { Grid = new List<int>[GW * GH] };
            var roof = new List<V3>(); var wall = new List<V3>(); var shade = new List<float>();
            var rs = new List<int>(); var ws = new List<int>();
            var cx = new List<float>(); var cy = new List<float>(); var sz = new List<float>(); var hh = new List<float>();
            V3 light = new V3(-0.45f, 0.35f, 0.82f).Norm();
            var edgeCount = new Dictionary<long, int>();
            var adj = new Dictionary<int, List<int>>();
            for (int b = 0; b < nb; b++)
            {
                List<int> ts = byComp[b];
                if (ts == null) continue;
                float minx = 1e9f, maxx = -1e9f, miny = 1e9f, maxy = -1e9f;
                foreach (int t in ts) for (int k = 0; k < 3; k++) { int v = tri[t * 3 + k]; float x = xy[v * 2], y = xy[v * 2 + 1]; if (x < minx) minx = x; if (x > maxx) maxx = x; if (y < miny) miny = y; if (y > maxy) maxy = y; }
                if (Math.Max(maxx - minx, maxy - miny) > 400f) continue;     // as the tiles (vecraster.py)
                float h = Math.Max(3f, hts[b]);
                int id = cx.Count;
                rs.Add(roof.Count); ws.Add(wall.Count);
                foreach (int t in ts)
                {
                    int v0 = tri[t * 3], v1 = tri[t * 3 + 1], v2 = tri[t * 3 + 2];
                    V3 r0 = Mini(xy[v0 * 2], xy[v0 * 2 + 1], h), r1 = Mini(xy[v1 * 2], xy[v1 * 2 + 1], h), r2 = Mini(xy[v2 * 2], xy[v2 * 2 + 1], h);
                    // counter-clockwise from above (the soup's windings vary)
                    if ((r1.X - r0.X) * (r2.Y - r0.Y) - (r2.X - r0.X) * (r1.Y - r0.Y) < 0) { V3 tt = r1; r1 = r2; r2 = tt; }
                    roof.Add(r0); roof.Add(r1); roof.Add(r2);
                }
                // outline: edges used once within this building
                edgeCount.Clear();
                foreach (int t in ts)
                    for (int k = 0; k < 3; k++)
                    {
                        int a = tri[t * 3 + k], e = tri[t * 3 + (k + 1) % 3];
                        long key = a < e ? ((long)a << 32) | (uint)e : ((long)e << 32) | (uint)a;
                        int c; edgeCount.TryGetValue(key, out c); edgeCount[key] = c + 1;
                    }
                float mxc = (minx + maxx) / 2, myc = (miny + maxy) / 2;
                // outline edges, directed as their triangle has them, chained into loops and simplified (collinear runs
                // of short segments become one wall: 0.35 m tolerance)
                // outline edges chained into loops (undirected: the triangles' windings vary), simplified
                adj.Clear();
                foreach (int t in ts)
                    for (int k = 0; k < 3; k++)
                    {
                        int a = tri[t * 3 + k], e = tri[t * 3 + (k + 1) % 3];
                        long key = a < e ? ((long)a << 32) | (uint)e : ((long)e << 32) | (uint)a;
                        if (edgeCount[key] != 1) continue;
                        List<int> la, le;
                        if (!adj.TryGetValue(a, out la)) adj[a] = la = new List<int>(2);
                        if (!adj.TryGetValue(e, out le)) adj[e] = le = new List<int>(2);
                        la.Add(e); le.Add(a);
                    }
                var loop = new List<int>();
                while (adj.Count > 0)
                {
                    int start = -1; foreach (int kk in adj.Keys) { start = kk; break; }
                    // prefer starting at a dead end or junction (degree != 2) so open chains are walked whole
                    foreach (var kv in adj) if (kv.Value.Count != 2) { start = kv.Key; break; }
                    loop.Clear(); loop.Add(start);
                    int cur = start; bool closed = false;
                    for (int guard = 0; guard < 100000; guard++)
                    {
                        List<int> ln;
                        if (!adj.TryGetValue(cur, out ln) || ln.Count == 0) break;
                        int nx = ln[ln.Count - 1]; ln.RemoveAt(ln.Count - 1);
                        if (ln.Count == 0) adj.Remove(cur);
                        List<int> lb; if (adj.TryGetValue(nx, out lb)) { lb.Remove(cur); if (lb.Count == 0) adj.Remove(nx); }
                        if (nx == start) { closed = true; break; }
                        loop.Add(nx); cur = nx;
                    }
                    if (loop.Count < 2) continue;
                    Simplify(xy, loop, closed);
                    int cnt = closed ? loop.Count : loop.Count - 1;
                    for (int i = 0; i < cnt; i++) AddWall(xy, loop[i], loop[(i + 1) % loop.Count], h, mxc, myc, light, wall, shade);
                }
                float mx = Units.MapX(mxc), my = Units.MapY(myc);
                cx.Add(mx); cy.Add(my); sz.Add(Math.Max(maxx - minx, maxy - miny) / Units.K); hh.Add(h);
                int gx = Math.Min(GW - 1, Math.Max(0, (int)(mx / Cell))), gy = Math.Min(GH - 1, Math.Max(0, (int)(my / Cell)));
                (c3.Grid[gy * GW + gx] ?? (c3.Grid[gy * GW + gx] = new List<int>())).Add(id);
            }
            rs.Add(roof.Count); ws.Add(wall.Count);
            c3.Roof = roof.ToArray(); c3.Wall = wall.ToArray(); c3.WallShade = shade.ToArray();
            c3.RoofStart = rs.ToArray(); c3.WallStart = ws.ToArray();
            c3.Cx = cx.ToArray(); c3.Cy = cy.ToArray(); c3.Size = sz.ToArray(); c3.Height = hh.ToArray();
            c3.Count = cx.Count;
            c3.Triangles = c3.Roof.Length / 3 + c3.Wall.Length / 2;
            return c3;
        }
    }

    /// <summary>The camera over the miniature, from the pause map's own state, and its projection to the HUD canvas.</summary>
    public struct View
    {
        public const float Fov = 40f;                 // vertical, degrees
        public float Mx, My, Zoom, Heading, Pitch, CanvasW;
        public V3 Pos, Fwd, Right, Up, Target;
        public float F;                               // canvas px (1080 high) per unit at distance 1
        public float Dist;

        public static View Make(float mx, float my, float zoom, float heading, float pitch, float canvasW)
        {
            var v = new View { Mx = mx, My = my, Zoom = zoom, Heading = heading, Pitch = pitch, CanvasW = canvasW };
            double h = heading * Math.PI / 180, p = pitch * Math.PI / 180;
            v.Fwd = new V3((float)(Math.Sin(h) * Math.Cos(p)), (float)(Math.Cos(h) * Math.Cos(p)), (float)-Math.Sin(p));
            v.Right = new V3((float)Math.Cos(h), (float)-Math.Sin(h), 0f);
            v.Up = V3.Cross(v.Right, v.Fwd);
            v.F = 540f / (float)Math.Tan(Fov * Math.PI / 360);
            // zoom = canvas px per map unit at the target: unit = K m = K * Scale mini m
            v.Dist = v.F * Units.K * City.Scale / Math.Max(0.2f, zoom);
            v.Target = City.Mini(Units.WorldX(mx), Units.WorldY(my), 0f);
            v.Pos = v.Target - v.Fwd * v.Dist;
            return v;
        }

        /// <summary>GTA's camera rotation for this view (SET_CAM_ROT order 2): pitch (up +), roll, yaw (degrees, ccw from north).</summary>
        public V3 Rot() { return new V3(-Pitch, 0f, -Heading); }

        public bool ProjectMini(V3 m, out float sx, out float sy)
        {
            V3 d = m - Pos; float z = V3.Dot(d, Fwd);
            if (z < 1e-3f) { sx = sy = -1e6f; return false; }
            sx = CanvasW * 0.5f + F * V3.Dot(d, Right) / z;
            sy = 540f - F * V3.Dot(d, Up) / z;
            return true;
        }

        public bool Project(float wx, float wy, float wz, out float sx, out float sy) { return ProjectMini(City.Mini(wx, wy, wz), out sx, out sy); }

        /// <summary>Canvas point to the ground (wz 0), world metres.</summary>
        public bool Unproject(float sx, float sy, out float wx, out float wy)
        {
            float a = (sx - CanvasW * 0.5f) / F, b = (540f - sy) / F;
            V3 ray = Fwd + Right * a + Up * b;
            wx = wy = 0;
            if (ray.Z > -1e-5f) return false;
            float t = (City.Origin.Z - Pos.Z) / ray.Z;
            V3 g = Pos + ray * t;
            wx = (g.X - City.Origin.X) / City.Scale + City.WorldC.X;
            wy = (g.Y - City.Origin.Y) / City.Scale + City.WorldC.Y;
            return true;
        }

        /// <summary>The projection as a 3x4 matrix on world metres (rows sx*w, sy*w, w): for GTA6Hud, which has no ViMap3D types.</summary>
        public void Matrix(float[] m, int o)
        {
            // mini = Origin + (world - WorldC) * Scale  ->  d = mini - Pos = world * S + (Origin - WorldC*S - Pos)
            float s = City.Scale;
            V3 c = City.Origin - City.WorldC * s - Pos;
            V3[] rows = { Right * F, Up * -F, Fwd };
            float[] add = { CanvasW * 0.5f, 540f, 0f };
            for (int r = 0; r < 3; r++)
            {
                // sx*w = F*(d.Right) + (W/2)*(d.Fwd); sy*w = -F*(d.Up) + 540*(d.Fwd); w = d.Fwd
                V3 row = rows[r] + Fwd * add[r];
                m[o + r * 4 + 0] = row.X * s; m[o + r * 4 + 1] = row.Y * s; m[o + r * 4 + 2] = row.Z * s;
                m[o + r * 4 + 3] = V3.Dot(row, c);
            }
        }
    }

    /// <summary>What to draw this frame: buildings nearest the target first, within a triangle budget, on screen, not tiny.</summary>
    public static class Lod
    {
        /// <summary>The ground the view covers, map units: the four canvas corners on the ground (far ones clamped).</summary>
        public static bool Covered(ref View v, out float minx, out float miny, out float maxx, out float maxy)
        {
            minx = 1e9f; maxx = -1e9f; miny = 1e9f; maxy = -1e9f;
            float[] xs = { 0, v.CanvasW, v.CanvasW, 0 }, ys = { 0, 0, 1080, 1080 };
            for (int i = 0; i < 4; i++)
            {
                float wx, wy;
                float sy = ys[i];
                bool ok = v.Unproject(xs[i], sy, out wx, out wy);
                for (int k = 0; !ok && k < 20; k++) { sy += 54f; ok = v.Unproject(xs[i], sy, out wx, out wy); }
                if (!ok) continue;
                float mx = Units.MapX(wx), my = Units.MapY(wy);
                float dx = mx - v.Mx, dy = my - v.My, r = (float)Math.Sqrt(dx * dx + dy * dy);
                float lim = 2.5f * 1080f / Math.Max(0.2f, v.Zoom);       // horizon cap
                if (r > lim) { mx = v.Mx + dx * lim / r; my = v.My + dy * lim / r; }
                minx = Math.Min(minx, mx); maxx = Math.Max(maxx, mx); miny = Math.Min(miny, my); maxy = Math.Max(maxy, my);
            }
            return minx <= maxx;
        }

        public static int Pick(City city, ref View v, int budget, List<int> outIds)
        {
            outIds.Clear();
            int tris = 0;
            float minx, miny, maxx, maxy;
            if (!Covered(ref v, out minx, out miny, out maxx, out maxy)) return 0;
            int gx0 = Math.Max(0, (int)(minx / City.Cell) - 1), gx1 = Math.Min(City.GW - 1, (int)(maxx / City.Cell) + 1);
            int gy0 = Math.Max(0, (int)(miny / City.Cell) - 1), gy1 = Math.Min(City.GH - 1, (int)(maxy / City.Cell) + 1);
            // cells by distance from the target
            var cells = new List<long>();
            for (int gy = gy0; gy <= gy1; gy++)
                for (int gx = gx0; gx <= gx1; gx++)
                {
                    if (city.Grid[gy * City.GW + gx] == null) continue;
                    float dx = (gx + 0.5f) * City.Cell - v.Mx, dy = (gy + 0.5f) * City.Cell - v.My;
                    cells.Add(((long)(dx * dx + dy * dy) << 20) | (long)(gy * City.GW + gx));
                }
            cells.Sort();
            foreach (long key in cells)
            {
                foreach (int b in city.Grid[(int)(key & 0xFFFFF)])
                {
                    float sx, sy;
                    if (!v.Project(Units.WorldX(city.Cx[b]), Units.WorldY(city.Cy[b]), city.Height[b] * 0.5f, out sx, out sy)) continue;
                    float pad = city.Size[b] * v.Zoom * 2f + 40f;
                    if (sx < -pad || sy < -pad || sx > v.CanvasW + pad || sy > 1080f + pad) continue;
                    if (city.Size[b] * v.Zoom < 2.5f && city.Height[b] < 40f) continue;   // too small to see
                    if (city.Height[b] * City.Scale > (v.Pos.Z - City.Origin.Z) * 0.85f) continue;   // would reach the camera (close zoom by towers)
                    int n = (city.RoofStart[b + 1] - city.RoofStart[b]) / 3 + (city.WallStart[b + 1] - city.WallStart[b]) / 2;
                    if (Scene.Outlined(city, b, v.Zoom)) n += (city.WallStart[b + 1] - city.WallStart[b]) / 2;   // its roof outline
                    if (tris + n > budget) return tris;
                    tris += n;
                    outIds.Add(b);
                }
            }
            return tris;
        }
    }
}
