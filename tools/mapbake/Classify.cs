// Stage 2: buildings out of the SLOD1 soup.
//  1. A ground height grid (2 m cells): terrain-shader triangles are trusted; in town the ground is taken from where
//     walls meet it (wall bottom edges). A wall bottom that another one within reach says is in the air (a tower
//     standing on a podium) is dropped: ground can't rise faster than Slope. Holes are filled smoothly (pull-push).
//  2. Every solid triangle gets heights over that ground. What stays under MinHeight is ground and goes; so does what
//     faces down, and what hangs low over a road (bridge decks, their barriers), so the flat road map stays readable.
//  3. Output city.bin (see Write) and a top-down preview PNG.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace MapBake
{
    public static class Classify
    {
        public const float X0 = -4096f, Y0 = -4608f, Cell = 2f;
        public const int GW = 4352, GH = 6656;                 // 8704 x 13312 m
        const float Slope = 0.6f, MinHeight = 2.5f, DeckMax = 22f;
        static float[] G;
        static float[] Box;      // per triangle: the box of the part it belongs to (x0, y0, x1, y1)

        static int Cx(float x) { return (int)Math.Floor((x - X0) / Cell); }
        static int Cy(float y) { return (int)Math.Floor((y - Y0) / Cell); }

        public static void Run(string[] a)
        {
            string rawPath = a[1], dataPath = a[2], outDir = a[3];
            Directory.CreateDirectory(outDir);
            int n; float[] P; byte[] cls; int[] ent;
            using (var r = new BinaryReader(File.OpenRead(rawPath)))
            {
                r.ReadInt32(); n = r.ReadInt32();
                P = new float[n * 9]; cls = new byte[n]; ent = new int[n];
                for (int i = 0; i < n; i++) { for (int k = 0; k < 9; k++) P[i * 9 + k] = r.ReadSingle(); cls[i] = r.ReadByte(); ent[i] = r.ReadInt32(); }
            }
            Console.WriteLine("triangles " + n);
            float[] nz = new float[n], nx = new float[n], ny = new float[n];
            for (int i = 0; i < n; i++)
            {
                int o = i * 9;
                float ux = P[o + 3] - P[o], uy = P[o + 4] - P[o + 1], uz = P[o + 5] - P[o + 2];
                float vx = P[o + 6] - P[o], vy = P[o + 7] - P[o + 1], vz = P[o + 8] - P[o + 2];
                float cx = uy * vz - uz * vy, cy = uz * vx - ux * vz, cz = ux * vy - uy * vx;
                float l = (float)Math.Sqrt(cx * cx + cy * cy + cz * cz);
                if (l < 1e-9f) { nz[i] = float.NaN; continue; }
                nx[i] = cx / l; ny[i] = cy / l; nz[i] = cz / l;
            }

            // ---- 1. ground
            var trusted = new float[GW * GH]; var loose = new float[GW * GH];
            for (int i = 0; i < trusted.Length; i++) { trusted[i] = float.NaN; loose[i] = float.NaN; }
            int nTer = 0, nWall = 0;
            for (int i = 0; i < n; i++)
            {
                if (float.IsNaN(nz[i])) continue;
                int o = i * 9;
                if (cls[i] == Extract.Terrain && nz[i] > 0.3f) { RasterMin(trusted, P, o); nTer++; }
                else if (cls[i] == Extract.Solid && Math.Abs(nz[i]) < 0.35f)
                {
                    float z0 = Math.Min(P[o + 2], Math.Min(P[o + 5], P[o + 8])), z1 = Math.Max(P[o + 2], Math.Max(P[o + 5], P[o + 8]));
                    if (z1 - z0 < 1.5f) continue;
                    // the bottom edge: the vertices within 0.4 m of the lowest
                    int cnt = 0; float ax = 0, ay = 0, az = 0, bx = 0, by = 0, bz = 0;
                    for (int k = 0; k < 3; k++)
                    {
                        float z = P[o + k * 3 + 2];
                        if (z - z0 > 0.4f) continue;
                        if (cnt == 0) { ax = P[o + k * 3]; ay = P[o + k * 3 + 1]; az = z; }
                        else { bx = P[o + k * 3]; by = P[o + k * 3 + 1]; bz = z; }
                        cnt++;
                    }
                    if (cnt == 1) Stamp(loose, ax, ay, az);
                    else
                    {
                        float len = (float)Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
                        int steps = Math.Max(1, (int)(len / 1f));
                        for (int s = 0; s <= steps; s++) { float t = s / (float)steps; Stamp(loose, ax + (bx - ax) * t, ay + (by - ay) * t, az + (bz - az) * t); }
                    }
                    nWall++;
                }
            }
            Console.WriteLine("terrain triangles " + nTer + ", walls " + nWall);
            // sources: trusted wins; the cone envelope E = min over sources of z + Slope * distance (chamfer sweeps)
            var src = new float[GW * GH];
            for (int i = 0; i < src.Length; i++) src[i] = !float.IsNaN(trusted[i]) ? trusted[i] : loose[i];
            var E = new float[GW * GH];
            for (int i = 0; i < E.Length; i++) E[i] = float.IsNaN(src[i]) ? float.MaxValue : src[i];
            float d1 = Slope * Cell, d2 = Slope * Cell * 1.41421356f;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int y = 0; y < GH; y++) for (int x = 0; x < GW; x++)
                {
                    int i = y * GW + x; float v = E[i];
                    if (x > 0) v = Math.Min(v, E[i - 1] + d1);
                    if (y > 0) { v = Math.Min(v, E[i - GW] + d1); if (x > 0) v = Math.Min(v, E[i - GW - 1] + d2); if (x < GW - 1) v = Math.Min(v, E[i - GW + 1] + d2); }
                    E[i] = v;
                }
                for (int y = GH - 1; y >= 0; y--) for (int x = GW - 1; x >= 0; x--)
                {
                    int i = y * GW + x; float v = E[i];
                    if (x < GW - 1) v = Math.Min(v, E[i + 1] + d1);
                    if (y < GH - 1) { v = Math.Min(v, E[i + GW] + d1); if (x < GW - 1) v = Math.Min(v, E[i + GW + 1] + d2); if (x > 0) v = Math.Min(v, E[i + GW - 1] + d2); }
                    E[i] = v;
                }
            }
            int dropped = 0, kept = 0;
            G = new float[GW * GH];
            for (int i = 0; i < G.Length; i++)
            {
                G[i] = float.NaN;
                if (!float.IsNaN(trusted[i])) { G[i] = trusted[i]; kept++; }
                else if (!float.IsNaN(loose[i])) { if (loose[i] - E[i] > 0.75f) dropped++; else { G[i] = loose[i]; kept++; } }
            }
            trusted = null; loose = null; src = null; E = null;
            Console.WriteLine("ground cells known " + kept + ", wall bottoms judged in the air " + dropped);
            PullPush(G, GW, GH);
            Grow(P, cls, nz, n);
            for (int pass = 0; pass < 2; pass++) Patches(P, cls, nz, ent, n);

            // ---- 2. heights, what stays
            byte[] road = RoadMask(dataPath);
            var cand = new List<int>(); var H = new float[n * 3]; var Hmin = new float[n];
            int gGround = 0, gDown = 0, gDeck = 0, gOther = 0;
            for (int i = 0; i < n; i++)
            {
                if (cls[i] != Extract.Solid || float.IsNaN(nz[i])) { gOther++; continue; }
                if (nz[i] < -0.3f) { gDown++; continue; }
                int o = i * 9; float lo = float.MaxValue;
                for (int k = 0; k < 3; k++) { float h = P[o + k * 3 + 2] - Ground(P[o + k * 3], P[o + k * 3 + 1]); lo = Math.Min(lo, h); H[i * 3 + k] = Math.Max(0f, h); }
                Hmin[i] = lo; cand.Add(i);
            }
            Box = new float[n * 4];
            var gone = Parts(cand, P, H, Hmin, nz, ent, road);
            var keep = new List<int>();
            foreach (int i in cand)
            {
                if (gone.Contains(i)) continue;
                int o = i * 9; float hmax = Math.Max(H[i * 3], Math.Max(H[i * 3 + 1], H[i * 3 + 2]));
                if (hmax < MinHeight) { gGround++; continue; }
                float mx = (P[o] + P[o + 3] + P[o + 6]) / 3f, my = (P[o + 1] + P[o + 4] + P[o + 7]) / 3f;
                if (road != null && (hmax < DeckMax || (nz[i] > 0.7f && hmax < 45f)) && Road(road, mx, my)) { gDeck++; continue; }
                keep.Add(i);
            }
            Console.WriteLine("kept " + keep.Count + "; ground " + gGround + ", facing down " + gDown + ", over a road " + gDeck + ", not solid " + gOther);
            string dbg = Environment.GetEnvironmentVariable("MAPBAKE_BOX");
            if (!string.IsNullOrEmpty(dbg))
            {
                var q = dbg.Split(','); float bx0 = float.Parse(q[0]), by0 = float.Parse(q[1]), bx1 = float.Parse(q[2]), by1 = float.Parse(q[3]);
                var names = File.ReadAllLines(Path.ChangeExtension(rawPath, ".names.txt")); var per = new Dictionary<int, float[]>();
                foreach (int i in keep)
                {
                    int o = i * 9; float mx = (P[o] + P[o + 3] + P[o + 6]) / 3f, my = (P[o + 1] + P[o + 4] + P[o + 7]) / 3f; if (mx < bx0 || my < by0 || mx > bx1 || my > by1) continue;
                    if (!per.TryGetValue(ent[i], out var v)) per[ent[i]] = v = new float[] { 0, 0, 999, 0, 0 };
                    float fa = Math.Abs((P[o + 3] - P[o]) * (P[o + 7] - P[o + 1]) - (P[o + 4] - P[o + 1]) * (P[o + 6] - P[o])) * 0.5f;
                    v[0]++; if (nz[i] > 0.3f) v[1] += fa; v[2] = Math.Min(v[2], Hmin[i]); v[3] = Math.Max(v[3], Math.Max(H[i * 3], Math.Max(H[i * 3 + 1], H[i * 3 + 2]))); v[4] = Math.Max(v[4], fa);
                }
                foreach (var kv in per) Console.WriteLine("  box: " + names[kv.Key] + " tris " + kv.Value[0] + " roof m2 " + kv.Value[1].ToString("0") + " h " + kv.Value[2].ToString("0.0") + ".." + kv.Value[3].ToString("0.0") + " biggest tri " + kv.Value[4].ToString("0"));
            }
            Old(dataPath, keep, ref P, ref H, ref nx, ref ny, ref nz);
            Write(Path.Combine(outDir, "city.bin"), keep, P, H, nx, ny, nz);
            Masks.Write(outDir, dataPath, G, P, cls, n, Path.ChangeExtension(rawPath, ".water.txt"));
            if (a.Length >= 9)
                Preview(Path.Combine(outDir, a[8]), keep, P, H, nx, ny, nz, float.Parse(a[4]), float.Parse(a[5]), float.Parse(a[6]), float.Parse(a[7]), road);
        }

        // The first estimate only knows the ground at terrain and at walls. A hill, an embankment or a plaza modelled with a
        // plain shader would stand out of it like a building. So the ground is grown: every near-level surface that can be
        // reached from known ground without a step (GrowStep a cell, about 22 degrees) is ground too. A roof is cut off from
        // the ground by its walls and stays.
        const float GrowStep = 0.8f, SeedTol = 1.0f, Layer = 1.5f;
        static void Grow(float[] P, byte[] cls, float[] nz, int n)
        {
            int N = GW * GH; var c = new float[3][];
            for (int k = 0; k < 3; k++) { c[k] = new float[N]; for (int i = 0; i < N; i++) c[k][i] = float.NaN; }
            for (int t = 0; t < n; t++)
            {
                if ((cls[t] != Extract.Solid && cls[t] != Extract.Terrain) || float.IsNaN(nz[t]) || nz[t] < 0.75f) continue;
                RasterLayers(c, P, t * 9);
            }
            var gr = new float[N]; var queue = new Queue<int>(1 << 20); int seeds = 0, grown = 0;
            for (int i = 0; i < N; i++)
            {
                gr[i] = float.NaN; float best = float.NaN, bd = SeedTol;
                for (int k = 0; k < 3; k++) { float z = c[k][i]; if (float.IsNaN(z)) break; float d = Math.Abs(z - G[i]); if (d <= bd) { bd = d; best = z; } }
                if (!float.IsNaN(best)) { gr[i] = best; queue.Enqueue(i); seeds++; }
            }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue(); float z0 = gr[i]; int x = i % GW, y = i / GW;
                for (int d = 0; d < 4; d++)
                {
                    int xx = x + (d == 0 ? 1 : d == 1 ? -1 : 0), yy = y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (xx < 0 || yy < 0 || xx >= GW || yy >= GH) continue;
                    int j = yy * GW + xx; if (!float.IsNaN(gr[j])) continue;
                    float best = float.NaN, bd = GrowStep;
                    for (int k = 0; k < 3; k++) { float z = c[k][j]; if (float.IsNaN(z)) break; float dz = Math.Abs(z - z0); if (dz <= bd) { bd = dz; best = z; } }
                    if (float.IsNaN(best)) continue;
                    gr[j] = best; queue.Enqueue(j); grown++;
                }
            }
            // where a surface was found it is the ground; elsewhere the first estimate stands, smoothed in again from the new one
            int ch = 0;
            for (int i = 0; i < N; i++) if (!float.IsNaN(gr[i])) { if (Math.Abs(gr[i] - G[i]) > 1f) ch++; G[i] = gr[i]; }
            Console.WriteLine("ground grown: " + seeds + " seed cells, " + grown + " reached, " + ch + " moved more than 1 m");
        }

        // What the grid cannot follow (steps, a steep bank) the mesh can: an upward-facing patch of a model (triangles sharing
        // corners, walls not counted) that touches the ground somewhere is ground all over. Its cells take its height, so
        // what stands on it is measured from it and its retaining walls measure nothing.
        static void Patches(float[] P, byte[] cls, float[] nz, int[] ent, int n)
        {
            var list = new List<int>();
            for (int t = 0; t < n; t++) if (cls[t] == Extract.Solid && !float.IsNaN(nz[t]) && nz[t] > 0.5f) list.Add(t);
            var parent = new int[list.Count]; for (int i = 0; i < parent.Length; i++) parent[i] = i;
            Func<int, int> find = null; find = x => { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; };
            var at = new Dictionary<(int, int, int, int), int>(list.Count * 2);
            for (int i = 0; i < list.Count; i++)
            {
                int t = list[i], o = t * 9;
                for (int k = 0; k < 3; k++)
                {
                    var key = (ent[t], (int)Math.Round(P[o + k * 3] * 20f), (int)Math.Round(P[o + k * 3 + 1] * 20f), (int)Math.Round(P[o + k * 3 + 2] * 20f));
                    if (at.TryGetValue(key, out int j)) { int a = find(i), b = find(j); if (a != b) parent[a] = b; } else at[key] = i;
                }
            }
            var touches = new HashSet<int>();
            for (int i = 0; i < list.Count; i++)
            {
                int o = list[i] * 9;
                for (int k = 0; k < 3; k++) if (Math.Abs(P[o + k * 3 + 2] - Ground(P[o + k * 3], P[o + k * 3 + 1])) < 0.7f) { touches.Add(find(i)); break; }
            }
            var lay = new float[1][]; lay[0] = new float[GW * GH]; for (int i = 0; i < lay[0].Length; i++) lay[0][i] = float.NaN;
            int tris = 0;
            for (int i = 0; i < list.Count; i++) if (touches.Contains(find(i))) { RasterMin(lay[0], P, list[i] * 9); tris++; }
            int moved = 0;
            for (int i = 0; i < G.Length; i++) if (!float.IsNaN(lay[0][i])) { if (Math.Abs(lay[0][i] - G[i]) > 1f) moved++; G[i] = lay[0][i]; }
            Console.WriteLine("ground patches: " + touches.Count + " of " + at.Count + " corners' worth, " + tris + " triangles, " + moved + " cells moved more than 1 m");
        }

        static void RasterLayers(float[][] c, float[] P, int o)
        {
            float ax = P[o], ay = P[o + 1], az = P[o + 2], bx = P[o + 3], by = P[o + 4], bz = P[o + 5], cx = P[o + 6], cy = P[o + 7], cz = P[o + 8];
            int x0 = Math.Max(0, Cx(Math.Min(ax, Math.Min(bx, cx)))), x1 = Math.Min(GW - 1, Cx(Math.Max(ax, Math.Max(bx, cx))));
            int y0 = Math.Max(0, Cy(Math.Min(ay, Math.Min(by, cy)))), y1 = Math.Min(GH - 1, Cy(Math.Max(ay, Math.Max(by, cy))));
            float den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy);
            if (Math.Abs(den) < 1e-6f) return;
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
            {
                float px = X0 + (x + 0.5f) * Cell, py = Y0 + (y + 0.5f) * Cell;
                float w0 = ((by - cy) * (px - cx) + (cx - bx) * (py - cy)) / den, w1 = ((cy - ay) * (px - cx) + (ax - cx) * (py - cy)) / den, w2 = 1 - w0 - w1;
                const float e = -0.02f;
                if (w0 < e || w1 < e || w2 < e) continue;
                float z = w0 * az + w1 * bz + w2 * cz; int i = y * GW + x;
                for (int k = 0; k < 3; k++)
                {
                    float v = c[k][i];
                    if (float.IsNaN(v)) { c[k][i] = z; break; }
                    if (Math.Abs(v - z) < Layer) { if (z < v) c[k][i] = z; break; }
                }
            }
        }

        // The solid triangles are cut into connected parts (triangles that share a corner, within one model).
        //  - A part with hardly any roof is no building: a pole, a palm trunk, a fence, a retaining wall, a sign.
        //  - A part whose top lies mostly on a road is a road bridge; the flat road map already shows it.
        //  - A part with roof but no walls that comes down to the ground is ground: a bank, a raised lawn, a plaza whose
        //    high end would otherwise be left standing as a spiky sheet.
        static HashSet<int> Parts(List<int> cand, float[] P, float[] H, float[] Hmin, float[] nz, int[] ent, byte[] road)
        {
            var parent = new int[cand.Count]; for (int i = 0; i < parent.Length; i++) parent[i] = i;
            Func<int, int> find = null; find = x => { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; };
            var at = new Dictionary<(int, int, int, int), int>(cand.Count * 2);
            for (int i = 0; i < cand.Count; i++)
            {
                int t = cand[i], o = t * 9;
                for (int k = 0; k < 3; k++)
                {
                    var key = (ent[t], (int)Math.Round(P[o + k * 3] * 20f), (int)Math.Round(P[o + k * 3 + 1] * 20f), (int)Math.Round(P[o + k * 3 + 2] * 20f));
                    if (at.TryGetValue(key, out int j)) { int a = find(i), b = find(j); if (a != b) parent[a] = b; } else at[key] = i;
                }
            }
            // per part: roof area (seen from above), wall area, box, lowest and highest point over the ground, triangles
            var st = new Dictionary<int, float[]>();
            for (int i = 0; i < cand.Count; i++)
            {
                int t = cand[i], o = t * 9, r = find(i);
                if (!st.TryGetValue(r, out var b)) st[r] = b = new[] { 0f, 0f, float.MaxValue, float.MaxValue, float.MinValue, float.MinValue, float.MaxValue, 0f, 0f, 0f };
                float ux = P[o + 3] - P[o], uy = P[o + 4] - P[o + 1], uz = P[o + 5] - P[o + 2], vx = P[o + 6] - P[o], vy = P[o + 7] - P[o + 1], vz = P[o + 8] - P[o + 2];
                if (nz[t] > 0.3f) { float fa = Math.Abs(ux * vy - uy * vx) * 0.5f; b[0] += fa; if (road != null && Road(road, (P[o] + P[o + 3] + P[o + 6]) / 3f, (P[o + 1] + P[o + 4] + P[o + 7]) / 3f)) b[9] += fa; }
                else { float cx = uy * vz - uz * vy, cy = uz * vx - ux * vz, cz = ux * vy - uy * vx; b[1] += 0.5f * (float)Math.Sqrt(cx * cx + cy * cy + cz * cz); }
                for (int k = 0; k < 3; k++) { float x = P[o + k * 3], y = P[o + k * 3 + 1]; if (x < b[2]) b[2] = x; if (y < b[3]) b[3] = y; if (x > b[4]) b[4] = x; if (y > b[5]) b[5] = y; if (H[t * 3 + k] > b[7]) b[7] = H[t * 3 + k]; }
                if (Hmin[t] < b[6]) b[6] = Hmin[t];
                b[8]++;
            }
            var bad = new HashSet<int>(); int small = 0, sheets = 0, decks = 0;
            foreach (var kv in st)
            {
                var b = kv.Value; float area = (b[4] - b[2]) * (b[5] - b[3]);
                if (b[0] < 9f) { bad.Add(kv.Key); small += (int)b[8]; }
                else if (b[6] < MinHeight && b[1] < 0.3f * (float)Math.Sqrt(b[0]) * Math.Max(b[7], 1f)) { bad.Add(kv.Key); sheets += (int)b[8]; }
                else if (b[9] > 0.5f * b[0] && b[7] < 60f) { bad.Add(kv.Key); decks += (int)b[8]; }      // most of its top lies on a road: a bridge, with its walls and legs
            }
            var gone = new HashSet<int>();
            for (int i = 0; i < cand.Count; i++) { int r = find(i); if (bad.Contains(r)) gone.Add(cand[i]); else { var b = st[r]; int t = cand[i]; Box[t * 4] = b[2]; Box[t * 4 + 1] = b[3]; Box[t * 4 + 2] = b[4]; Box[t * 4 + 3] = b[5]; } }
            Console.WriteLine("parts " + st.Count + "; left out: " + small + " triangles of small things, " + sheets + " of wall-less sheets on the ground, " + decks + " of road bridges");
            return gone;
        }

        // Far from town the simplified models leave out most small buildings. The old minimap's own list (footprint, height)
        // has them: every one of its buildings that the models do not cover is stood up as a plain block.
        static void Old(string dataPath, List<int> keep, ref float[] P, ref float[] H, ref float[] nx, ref float[] ny, ref float[] nz)
        {
            if (!File.Exists(dataPath)) return;
            byte[] d;
            using (var gz = new GZipStream(File.OpenRead(dataPath), CompressionMode.Decompress)) using (var ms = new MemoryStream()) { gz.CopyTo(ms); d = ms.ToArray(); }
            int p = 20; int layers = BitConverter.ToInt32(d, p); p += 4; int v0 = 0, t0 = 0, n0 = 0;
            for (int l = 0; l < layers; l++)
            {
                int idx = d[p]; p++; int nv = BitConverter.ToInt32(d, p), nt = BitConverter.ToInt32(d, p + 4); p += 8;
                if (idx == 0) { v0 = p; t0 = p + nv * 8; n0 = nt; }
                p += nv * 8 + nt * 12;
            }
            if (d[p] != 'B' || d[p + 1] != 'L' || d[p + 2] != 'D' || d[p + 3] != '1') { Console.WriteLine("no building list in MiniMap.Data"); return; }
            p += 4; int nb = BitConverter.ToInt32(d, p); p += 4; int hp = p; p += nb * 4;
            int ntc = BitConverter.ToInt32(d, p); p += 4; int cp = p; p += ntc * 4;
            int npts = BitConverter.ToInt32(d, p); p += 4; int pp = p; p += npts * 8;
            int nr = BitConverter.ToInt32(d, p); p += 4; int rp = p;
            // where the models already have something standing
            var cov = new bool[GW * GH]; var tmp = new float[GW * GH]; for (int i = 0; i < tmp.Length; i++) tmp[i] = float.NaN;
            foreach (int t in keep) RasterMin(tmp, P, t * 9);
            for (int i = 0; i < tmp.Length; i++) cov[i] = !float.IsNaN(tmp[i]);
            tmp = null;
            var hit = new int[nb]; var tot = new int[nb];
            for (int t = 0; t < Math.Min(n0, ntc); t++)
            {
                int b = BitConverter.ToInt32(d, cp + t * 4); if (b < 0 || b >= nb) continue; float mx = 0, my = 0;
                for (int k = 0; k < 3; k++) { int vi = BitConverter.ToInt32(d, t0 + t * 12 + k * 4); mx += BitConverter.ToSingle(d, v0 + vi * 8); my += BitConverter.ToSingle(d, v0 + vi * 8 + 4); }
                int cx = Cx(mx / 3f), cy = Cy(my / 3f); tot[b]++;
                if (cx >= 0 && cy >= 0 && cx < GW && cy < GH && cov[cy * GW + cx]) hit[b]++;
            }
            var add = new List<float>();      // x, y, h per vertex, then the normal: 12 floats a triangle + 3
            var owner = new List<int>(); var bb = new float[nb * 4]; for (int b = 0; b < nb; b++) { bb[b * 4] = bb[b * 4 + 1] = float.MaxValue; bb[b * 4 + 2] = bb[b * 4 + 3] = float.MinValue; }
            int cur = 0;
            int stood = 0;
            Action<float, float, float, float, float, float, float, float, float, float, float, float> tri = (ax, ay, ah, bx, by, bh, cx, cy, ch, qx, qy, qz) =>
            { add.Add(ax); add.Add(ay); add.Add(ah); add.Add(bx); add.Add(by); add.Add(bh); add.Add(cx); add.Add(cy); add.Add(ch); add.Add(qx); add.Add(qy); add.Add(qz); owner.Add(cur);
              bb[cur * 4] = Math.Min(bb[cur * 4], Math.Min(ax, Math.Min(bx, cx))); bb[cur * 4 + 1] = Math.Min(bb[cur * 4 + 1], Math.Min(ay, Math.Min(by, cy))); bb[cur * 4 + 2] = Math.Max(bb[cur * 4 + 2], Math.Max(ax, Math.Max(bx, cx))); bb[cur * 4 + 3] = Math.Max(bb[cur * 4 + 3], Math.Max(ay, Math.Max(by, cy))); };
            var need = new bool[nb];
            for (int b = 0; b < nb; b++) { float h = BitConverter.ToSingle(d, hp + b * 4); need[b] = tot[b] > 0 && hit[b] * 4 < tot[b] && h >= MinHeight; if (need[b]) stood++; }
            for (int t = 0; t < Math.Min(n0, ntc); t++)
            {
                int b = BitConverter.ToInt32(d, cp + t * 4); if (b < 0 || b >= nb || !need[b]) continue; float h = BitConverter.ToSingle(d, hp + b * 4); var q = new float[6];
                for (int k = 0; k < 3; k++) { int vi = BitConverter.ToInt32(d, t0 + t * 12 + k * 4); q[k * 2] = BitConverter.ToSingle(d, v0 + vi * 8); q[k * 2 + 1] = BitConverter.ToSingle(d, v0 + vi * 8 + 4); }
                cur = b;                 tri(q[0], q[1], h, q[2], q[3], h, q[4], q[5], h, 0, 0, 1);
            }
            for (int r = 0; r < nr; r++)
            {
                int b = BitConverter.ToInt32(d, rp + r * 12), st = BitConverter.ToInt32(d, rp + r * 12 + 4), cnt = BitConverter.ToInt32(d, rp + r * 12 + 8);
                if (b < 0 || b >= nb || !need[b] || cnt < 3) continue; float h = BitConverter.ToSingle(d, hp + b * 4);
                double area = 0;
                for (int k = 0; k < cnt; k++)
                {
                    int a = pp + (st + k) * 8, c = pp + (st + (k + 1) % cnt) * 8;
                    area += (double)BitConverter.ToSingle(d, a) * BitConverter.ToSingle(d, c + 4) - (double)BitConverter.ToSingle(d, c) * BitConverter.ToSingle(d, a + 4);
                }
                float sgn = area >= 0 ? 1f : -1f;
                for (int k = 0; k < cnt; k++)
                {
                    int a = pp + (st + k) * 8, c = pp + (st + (k + 1) % cnt) * 8;
                    float ax = BitConverter.ToSingle(d, a), ay = BitConverter.ToSingle(d, a + 4), bx = BitConverter.ToSingle(d, c), by = BitConverter.ToSingle(d, c + 4);
                    float dx = bx - ax, dy = by - ay, l = (float)Math.Sqrt(dx * dx + dy * dy); if (l < 0.01f) continue;
                    float qx = dy / l * sgn, qy = -dx / l * sgn;
                    cur = b;                     tri(ax, ay, 0, bx, by, 0, bx, by, h, qx, qy, 0); tri(ax, ay, 0, bx, by, h, ax, ay, h, qx, qy, 0);
                }
            }
            int extra = add.Count / 12, n = nz.Length;
            Array.Resize(ref Box, (n + extra) * 4);
            Array.Resize(ref P, (n + extra) * 9); Array.Resize(ref H, (n + extra) * 3); Array.Resize(ref nx, n + extra); Array.Resize(ref ny, n + extra); Array.Resize(ref nz, n + extra);
            for (int i = 0; i < extra; i++)
            {
                int t = n + i, o = i * 12;
                for (int k = 0; k < 3; k++) { P[t * 9 + k * 3] = add[o + k * 3]; P[t * 9 + k * 3 + 1] = add[o + k * 3 + 1]; H[t * 3 + k] = add[o + k * 3 + 2]; }
                nx[t] = add[o + 9]; ny[t] = add[o + 10]; nz[t] = add[o + 11]; keep.Add(t);
                int ob = owner[i]; Box[t * 4] = bb[ob * 4]; Box[t * 4 + 1] = bb[ob * 4 + 1]; Box[t * 4 + 2] = bb[ob * 4 + 2]; Box[t * 4 + 3] = bb[ob * 4 + 3];
            }
            Console.WriteLine("old building list: " + nb + " buildings, " + stood + " not covered by the models and stood up as blocks (" + extra + " triangles)");
        }

        static void Stamp(float[] g, float x, float y, float z)
        {
            int cx = Cx(x), cy = Cy(y);
            if (cx < 0 || cy < 0 || cx >= GW || cy >= GH) return;
            int i = cy * GW + cx;
            if (float.IsNaN(g[i]) || z < g[i]) g[i] = z;
        }

        // lowest z of a triangle in every cell whose centre it covers (and its three corners' cells)
        static void RasterMin(float[] g, float[] P, int o)
        {
            float ax = P[o], ay = P[o + 1], az = P[o + 2], bx = P[o + 3], by = P[o + 4], bz = P[o + 5], cx = P[o + 6], cy = P[o + 7], cz = P[o + 8];
            Stamp(g, ax, ay, az); Stamp(g, bx, by, bz); Stamp(g, cx, cy, cz);
            int x0 = Math.Max(0, Cx(Math.Min(ax, Math.Min(bx, cx)))), x1 = Math.Min(GW - 1, Cx(Math.Max(ax, Math.Max(bx, cx))));
            int y0 = Math.Max(0, Cy(Math.Min(ay, Math.Min(by, cy)))), y1 = Math.Min(GH - 1, Cy(Math.Max(ay, Math.Max(by, cy))));
            float den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy);
            if (Math.Abs(den) < 1e-6f) return;
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
            {
                float px = X0 + (x + 0.5f) * Cell, py = Y0 + (y + 0.5f) * Cell;
                float w0 = ((by - cy) * (px - cx) + (cx - bx) * (py - cy)) / den, w1 = ((cy - ay) * (px - cx) + (ax - cx) * (py - cy)) / den, w2 = 1 - w0 - w1;
                if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                float z = w0 * az + w1 * bz + w2 * cz; int i = y * GW + x;
                if (float.IsNaN(g[i]) || z < g[i]) g[i] = z;
            }
        }

        // fills NaN cells from the known ones: averages down a pyramid, then back up
        static void PullPush(float[] g, int w, int h)
        {
            if (w <= 1 && h <= 1) { if (float.IsNaN(g[0])) g[0] = 0; return; }
            int w2 = (w + 1) / 2, h2 = (h + 1) / 2; var lo = new float[w2 * h2];
            for (int y = 0; y < h2; y++) for (int x = 0; x < w2; x++)
            {
                float s = 0; int c = 0;
                for (int dy = 0; dy < 2; dy++) for (int dx = 0; dx < 2; dx++)
                {
                    int xx = x * 2 + dx, yy = y * 2 + dy; if (xx >= w || yy >= h) continue;
                    float v = g[yy * w + xx]; if (!float.IsNaN(v)) { s += v; c++; }
                }
                lo[y * w2 + x] = c > 0 ? s / c : float.NaN;
            }
            PullPush(lo, w2, h2);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int i = y * w + x; if (!float.IsNaN(g[i])) continue;
                // bilinear from the coarser level
                float fx = (x - 0.5f) / 2f, fy = (y - 0.5f) / 2f; int ix = (int)Math.Floor(fx), iy = (int)Math.Floor(fy); float tx = fx - ix, ty = fy - iy;
                int xa = Math.Max(0, Math.Min(w2 - 1, ix)), xb = Math.Max(0, Math.Min(w2 - 1, ix + 1)), ya = Math.Max(0, Math.Min(h2 - 1, iy)), yb = Math.Max(0, Math.Min(h2 - 1, iy + 1));
                g[i] = (lo[ya * w2 + xa] * (1 - tx) + lo[ya * w2 + xb] * tx) * (1 - ty) + (lo[yb * w2 + xa] * (1 - tx) + lo[yb * w2 + xb] * tx) * ty;
            }
        }

        public static float Ground(float x, float y)
        {
            float fx = (x - X0) / Cell - 0.5f, fy = (y - Y0) / Cell - 0.5f; int ix = (int)Math.Floor(fx), iy = (int)Math.Floor(fy); float tx = fx - ix, ty = fy - iy;
            int xa = Math.Max(0, Math.Min(GW - 1, ix)), xb = Math.Max(0, Math.Min(GW - 1, ix + 1)), ya = Math.Max(0, Math.Min(GH - 1, iy)), yb = Math.Max(0, Math.Min(GH - 1, iy + 1));
            return (G[ya * GW + xa] * (1 - tx) + G[ya * GW + xb] * tx) * (1 - ty) + (G[yb * GW + xa] * (1 - tx) + G[yb * GW + xb] * tx) * ty;
        }

        // roads and freeways of MiniMap.Data (layers 2 and 4), grown by one cell, as a bit per ground cell
        static byte[] RoadMask(string dataPath)
        {
            if (!File.Exists(dataPath)) { Console.WriteLine("no MiniMap.Data: decks stay"); return null; }
            byte[] d;
            using (var gz = new GZipStream(File.OpenRead(dataPath), CompressionMode.Decompress)) using (var ms = new MemoryStream()) { gz.CopyTo(ms); d = ms.ToArray(); }
            var m = new byte[GW * GH]; int p = 4 + 16; int layers = BitConverter.ToInt32(d, p); p += 4; int marked = 0;
            for (int l = 0; l < layers; l++)
            {
                int idx = d[p]; p++; int nv = BitConverter.ToInt32(d, p), nt = BitConverter.ToInt32(d, p + 4); p += 8;
                int vp = p, tp = p + nv * 8; p = tp + nt * 12;
                if (idx != 2 && idx != 4) continue;
                for (int t = 0; t < nt; t++)
                {
                    float[] q = new float[6];
                    for (int k = 0; k < 3; k++) { int vi = BitConverter.ToInt32(d, tp + t * 12 + k * 4); q[k * 2] = BitConverter.ToSingle(d, vp + vi * 8); q[k * 2 + 1] = BitConverter.ToSingle(d, vp + vi * 8 + 4); }
                    int x0 = Math.Max(0, Cx(Math.Min(q[0], Math.Min(q[2], q[4]))) - 1), x1 = Math.Min(GW - 1, Cx(Math.Max(q[0], Math.Max(q[2], q[4]))) + 1);
                    int y0 = Math.Max(0, Cy(Math.Min(q[1], Math.Min(q[3], q[5]))) - 1), y1 = Math.Min(GH - 1, Cy(Math.Max(q[1], Math.Max(q[3], q[5]))) + 1);
                    float den = (q[3] - q[5]) * (q[0] - q[4]) + (q[4] - q[2]) * (q[1] - q[5]);
                    if (Math.Abs(den) < 1e-6f) continue;
                    for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                    {
                        float px = X0 + (x + 0.5f) * Cell, py = Y0 + (y + 0.5f) * Cell;
                        float w0 = ((q[3] - q[5]) * (px - q[4]) + (q[4] - q[2]) * (py - q[5])) / den, w1 = ((q[5] - q[1]) * (px - q[4]) + (q[0] - q[4]) * (py - q[5])) / den, w2 = 1 - w0 - w1;
                        const float e = -0.02f;
                        if (w0 < e || w1 < e || w2 < e) continue;
                        if (m[y * GW + x] == 0) { m[y * GW + x] = 1; marked++; }
                    }
                }
            }
            var m2 = new byte[GW * GH];   // one cell wider: kerbs and barriers
            for (int y = 1; y < GH - 1; y++) for (int x = 1; x < GW - 1; x++)
            { int i = y * GW + x; if ((m[i] | m[i - 1] | m[i + 1] | m[i - GW] | m[i + GW]) != 0) m2[i] = 1; }
            Console.WriteLine("road cells " + marked);
            return m2;
        }

        static bool Road(byte[] m, float x, float y) { int cx = Cx(x), cy = Cy(y); return cx >= 0 && cy >= 0 && cx < GW && cy < GH && m[cy * GW + cx] != 0; }

        // city.bin: "VMC2", float x0, y0, cellSize, int32 cols, rows, then cols*rows x { uint32 firstVertex, uint32 vertexCount },
        // then vertices (3 a triangle), 16 bytes each: int16 x, y in 1/32 m from the cell's centre, uint16 height over the
        // ground in 1/50 m, sbyte nx, ny (x127; nz is the positive rest), then the box of the building part the vertex belongs
        // to: int16 x0, y0, x1, y1 in 1/4 m from the cell's centre (a whole part sinks together near the player).
        public const float CityCell = 256f;
        static short Q4(float v) { return (short)Math.Max(-32767, Math.Min(32767, Math.Round(v * 4f))); }
        static void Write(string path, List<int> keep, float[] P, float[] H, float[] nx, float[] ny, float[] nz)
        {
            int cols = (int)(GW * Cell / CityCell), rows = (int)(GH * Cell / CityCell);
            var cells = new List<int>[cols * rows];
            foreach (int i in keep)
            {
                int o = i * 9; float mx = (P[o] + P[o + 3] + P[o + 6]) / 3f, my = (P[o + 1] + P[o + 4] + P[o + 7]) / 3f;
                int cx = (int)((mx - X0) / CityCell), cy = (int)((my - Y0) / CityCell);
                if (cx < 0 || cy < 0 || cx >= cols || cy >= rows) continue;
                (cells[cy * cols + cx] ?? (cells[cy * cols + cx] = new List<int>())).Add(i);
            }
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write(new[] { (byte)'V', (byte)'M', (byte)'C', (byte)'2' }); w.Write(X0); w.Write(Y0); w.Write(CityCell); w.Write(cols); w.Write(rows);
                uint first = 0; int big = 0;
                for (int c = 0; c < cols * rows; c++) { uint cnt = cells[c] == null ? 0u : (uint)cells[c].Count * 3; w.Write(first); w.Write(cnt); first += cnt; }
                for (int c = 0; c < cols * rows; c++)
                {
                    if (cells[c] == null) continue;
                    float ox = X0 + (c % cols + 0.5f) * CityCell, oy = Y0 + (c / cols + 0.5f) * CityCell;
                    foreach (int i in cells[c])
                    {
                        int o = i * 9;
                        for (int k = 0; k < 3; k++)
                        {
                            float fx = (P[o + k * 3] - ox) * 32f, fy = (P[o + k * 3 + 1] - oy) * 32f;
                            if (Math.Abs(fx) > 32767 || Math.Abs(fy) > 32767) big++;
                            w.Write((short)Math.Max(-32767, Math.Min(32767, Math.Round(fx)))); w.Write((short)Math.Max(-32767, Math.Min(32767, Math.Round(fy))));
                            w.Write((ushort)Math.Max(0, Math.Min(65535, Math.Round(H[i * 3 + k] * 50f))));
                            w.Write((sbyte)Math.Round(nx[i] * 127f)); w.Write((sbyte)Math.Round(ny[i] * 127f));
                            w.Write(Q4(Box[i * 4] - ox)); w.Write(Q4(Box[i * 4 + 1] - oy)); w.Write(Q4(Box[i * 4 + 2] - ox)); w.Write(Q4(Box[i * 4 + 3] - oy));
                        }
                    }
                }
                Console.WriteLine("city.bin: " + first / 3 + " triangles, " + w.BaseStream.Length + " bytes" + (big > 0 ? ", " + big + " vertices clamped" : ""));
            }
        }

        // top-down look at the result: 1 px = 1 m, lit by the normal, darker with height near the ground; roads in white
        static void Preview(string path, List<int> keep, float[] P, float[] H, float[] nx, float[] ny, float[] nz, float x0, float y0, float x1, float y1, byte[] road)
        {
            int w = (int)(x1 - x0), h = (int)(y1 - y0); var z = new float[w * h]; var rgb = new byte[w * h * 3];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                bool rd = road != null && Road(road, x0 + x + 0.5f, y1 - y - 0.5f); int i = (y * w + x) * 3;
                rgb[i] = rgb[i + 1] = rgb[i + 2] = (byte)(rd ? 235 : 200); z[y * w + x] = -1;
            }
            foreach (int t in keep)
            {
                int o = t * 9;
                float ax = P[o] - x0, ay = y1 - P[o + 1], bx = P[o + 3] - x0, by = y1 - P[o + 4], cx = P[o + 6] - x0, cy = y1 - P[o + 7];
                int px0 = Math.Max(0, (int)Math.Min(ax, Math.Min(bx, cx))), px1 = Math.Min(w - 1, (int)Math.Max(ax, Math.Max(bx, cx)));
                int py0 = Math.Max(0, (int)Math.Min(ay, Math.Min(by, cy))), py1 = Math.Min(h - 1, (int)Math.Max(ay, Math.Max(by, cy)));
                if (px1 < px0 || py1 < py0) continue;
                float den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy); if (Math.Abs(den) < 1e-6f) continue;
                float lit = Math.Max(0.25f, Math.Min(1f, 0.55f + 0.45f * (nz[t] * 0.8f + nx[t] * -0.35f + ny[t] * 0.45f)));
                for (int y = py0; y <= py1; y++) for (int x = px0; x <= px1; x++)
                {
                    float qx = x + 0.5f, qy = y + 0.5f;
                    float w0 = ((by - cy) * (qx - cx) + (cx - bx) * (qy - cy)) / den, w1 = ((cy - ay) * (qx - cx) + (ax - cx) * (qy - cy)) / den, w2 = 1 - w0 - w1;
                    if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                    float zz = w0 * H[t * 3] + w1 * H[t * 3 + 1] + w2 * H[t * 3 + 2];
                    if (zz <= z[y * w + x]) continue; z[y * w + x] = zz;
                    float tall = Math.Min(1f, zz / 120f); int i = (y * w + x) * 3;
                    rgb[i] = (byte)(lit * (150 - 60 * tall)); rgb[i + 1] = (byte)(lit * (155 - 40 * tall)); rgb[i + 2] = (byte)(lit * (175 + 40 * tall));
                }
            }
            Png.Write(path, w, h, rgb);
            Console.WriteLine("preview " + path);
        }
    }

    public static class Png
    {
        public static void Write(string path, int w, int h, byte[] rgb)
        {
            using (var f = File.Create(path))
            {
                f.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
                var ihdr = new byte[13]; Be(ihdr, 0, w); Be(ihdr, 4, h); ihdr[8] = 8; ihdr[9] = 2;
                Chunk(f, "IHDR", ihdr);
                using (var ms = new MemoryStream())
                {
                    using (var z = new ZLibStream(ms, CompressionLevel.Fastest, true))
                        for (int y = 0; y < h; y++) { z.WriteByte(0); z.Write(rgb, y * w * 3, w * 3); }
                    Chunk(f, "IDAT", ms.ToArray());
                }
                Chunk(f, "IEND", new byte[0]);
            }
        }
        static void Be(byte[] b, int o, int v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }
        static readonly uint[] T = MakeT();
        static uint[] MakeT() { var t = new uint[256]; for (uint n = 0; n < 256; n++) { uint c = n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; t[n] = c; } return t; }
        static void Chunk(Stream f, string type, byte[] data)
        {
            var len = new byte[4]; Be(len, 0, data.Length); f.Write(len, 0, 4);
            var tb = System.Text.Encoding.ASCII.GetBytes(type); f.Write(tb, 0, 4); f.Write(data, 0, data.Length);
            uint c = 0xFFFFFFFFu; foreach (byte b in tb) c = T[(c ^ b) & 0xFF] ^ (c >> 8); foreach (byte b in data) c = T[(c ^ b) & 0xFF] ^ (c >> 8); c ^= 0xFFFFFFFFu;
            var cb = new byte[4]; Be(cb, 0, (int)c); f.Write(cb, 0, 4);
        }
    }
}
