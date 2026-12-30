// Stage 3: what the ground is drawn from.
//  ground.bin  "VMG1", int32 nLayers(6), 6 x int32 vertex count, then the vertices of every layer in turn (3 a triangle,
//              float x, y): MiniMap.Data's layers 0 building footprints, 1 rail, 2 roads, 3 alleys and paths, 4 freeways,
//              5 lane lines.
//  masks.bin   "VMM1", float x0, y0, cell, int32 w, h, then w*h RGBA8 rows from the south: R water, G sand, B greenery
//              (all three blurred, so a shader's threshold at one half gives a smooth edge), A hill shading (128 = level).
using System;
using System.IO;
using System.IO.Compression;

namespace MapBake
{
    public static class Masks
    {
        public const float MCell = 4f;
        public static void Write(string outDir, string dataPath, float[] ground, float[] P, byte[] cls, int n, string waterPath)
        {
            int W = (int)(Classify.GW * Classify.Cell / MCell), H = (int)(Classify.GH * Classify.Cell / MCell);
            byte[] d;
            using (var gz = new GZipStream(File.OpenRead(dataPath), CompressionMode.Decompress)) using (var ms = new MemoryStream()) { gz.CopyTo(ms); d = ms.ToArray(); }
            float mnx = BitConverter.ToSingle(d, 4), mny = BitConverter.ToSingle(d, 8), mxx = BitConverter.ToSingle(d, 12), mxy = BitConverter.ToSingle(d, 16);

            // ---- vector layers
            int p = 20; int layers = BitConverter.ToInt32(d, p); p += 4;
            var lv = new float[6][];
            for (int l = 0; l < layers; l++)
            {
                int idx = d[p]; p++; int nv = BitConverter.ToInt32(d, p), nt = BitConverter.ToInt32(d, p + 4); p += 8;
                int vp = p, tp = p + nv * 8; p = tp + nt * 12;
                if (idx > 5) continue;
                var o = new float[nt * 6];
                for (int t = 0; t < nt * 3; t++) { int vi = BitConverter.ToInt32(d, tp + t * 4); o[t * 2] = BitConverter.ToSingle(d, vp + vi * 8); o[t * 2 + 1] = BitConverter.ToSingle(d, vp + vi * 8 + 4); }
                lv[idx] = o;
            }
            using (var w = new BinaryWriter(File.Create(Path.Combine(outDir, "ground.bin"))))
            {
                w.Write(new[] { (byte)'V', (byte)'M', (byte)'G', (byte)'1' }); w.Write(6);
                for (int l = 0; l < 6; l++) w.Write(lv[l] == null ? 0 : lv[l].Length / 2);
                for (int l = 0; l < 6; l++) if (lv[l] != null) foreach (float f in lv[l]) w.Write(f);
                Console.WriteLine("ground.bin: " + w.BaseStream.Length + " bytes");
            }

            // ---- water and sand: 4 m cells in 32 x 32 tiles, key = column + row * columns of a 128 m grid from the bounds
            int GWt = (int)Math.Ceiling((mxx - mnx) / 128f) + 1;
            int wp = BitConverter.ToInt32(d, d.Length - 8); int wl = BitConverter.ToInt32(d, wp + 4); int wb = wp + 8;
            int tiles = BitConverter.ToInt32(d, wb + 8);
            var water = new float[W * H]; var sand = new float[W * H];
            // outside the old map's bounds it is open sea
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float wx = Classify.X0 + (x + 0.5f) * MCell, wy = Classify.Y0 + (y + 0.5f) * MCell;
                if (wx < mnx || wy < mny || wx > mxx || wy > mxy) water[y * W + x] = 1;
            }
            int o2 = wb + 12;
            for (int t = 0; t < tiles; t++)
            {
                int k = BitConverter.ToInt32(d, o2); o2 += 4; int gx = k % GWt, gy = k / GWt;
                for (int i = 0; i < 1024; i++)
                {
                    byte s = d[o2 + i]; if (s != 2 && s != 4 && s != 6) continue;
                    float wx = mnx + (gx * 32 + i % 32 + 0.5f) * 4f, wy = mny + (gy * 32 + i / 32 + 0.5f) * 4f;
                    int cx = (int)((wx - Classify.X0) / MCell), cy = (int)((wy - Classify.Y0) / MCell);
                    if (cx < 0 || cy < 0 || cx >= W || cy >= H) continue;
                    if (s == 4) sand[cy * W + cx] = 1; else water[cy * W + cx] = 1;
                }
                o2 += 1024;
            }
            // rivers and streams: the far-away models' water triangles
            int riv = 0, quadCells = 0;
            for (int t = 0; t < n; t++)
            {
                if (cls[t] != Extract.Water) continue; int o = t * 9;
                float ax = P[o], ay = P[o + 1], bx = P[o + 3], by = P[o + 4], cx = P[o + 6], cy = P[o + 7];
                int x0 = Math.Max(0, (int)((Math.Min(ax, Math.Min(bx, cx)) - Classify.X0) / MCell)), x1 = Math.Min(W - 1, (int)((Math.Max(ax, Math.Max(bx, cx)) - Classify.X0) / MCell));
                int y0 = Math.Max(0, (int)((Math.Min(ay, Math.Min(by, cy)) - Classify.Y0) / MCell)), y1 = Math.Min(H - 1, (int)((Math.Max(ay, Math.Max(by, cy)) - Classify.Y0) / MCell));
                float den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy); if (Math.Abs(den) < 1e-6f) continue;
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                {
                    float qx = Classify.X0 + (x + 0.5f) * MCell, qy = Classify.Y0 + (y + 0.5f) * MCell;
                    float w0 = ((by - cy) * (qx - cx) + (cx - bx) * (qy - cy)) / den, w1 = ((cy - ay) * (qx - cx) + (ax - cx) * (qy - cy)) / den, w2 = 1 - w0 - w1;
                    if (w0 < -0.05f || w1 < -0.05f || w2 < -0.05f) continue;
                    if (water[y * W + x] == 0) { water[y * W + x] = 1; riv++; }
                }
            }
            // the game's water rectangles reach under the land: it is water only where the ground lies below their level
            if (File.Exists(waterPath))
            {
                var inv = System.Globalization.CultureInfo.InvariantCulture; int rr = (int)(MCell / Classify.Cell);
                foreach (string line in File.ReadAllLines(waterPath))
                {
                    var q = line.Split(' '); if (q.Length < 5) continue;
                    float qx0 = float.Parse(q[0], inv), qy0 = float.Parse(q[1], inv), qx1 = float.Parse(q[2], inv), qy1 = float.Parse(q[3], inv), qz = float.Parse(q[4], inv);
                    int x0 = Math.Max(0, (int)((qx0 - Classify.X0) / MCell)), x1 = Math.Min(W - 1, (int)((qx1 - Classify.X0) / MCell) - 1);
                    int y0 = Math.Max(0, (int)((qy0 - Classify.Y0) / MCell)), y1 = Math.Min(H - 1, (int)((qy1 - Classify.Y0) / MCell) - 1);
                    for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                    {
                        if (water[y * W + x] != 0) continue;
                        float gmax = float.MinValue; for (int dy = 0; dy < rr; dy++) for (int dx = 0; dx < rr; dx++) gmax = Math.Max(gmax, ground[(y * rr + dy) * Classify.GW + x * rr + dx]);
                        if (gmax < qz - 0.35f) { water[y * W + x] = 1; sand[y * W + x] = 0; quadCells++; }
                    }
                }
            }
            Console.WriteLine("water added: " + riv + " cells of rivers, " + quadCells + " cells from the game's water rectangles");
            Blur(water, W, H, 1); Blur(sand, W, H, 1);

            // ---- greenery: where the far-away tree models stand
            var green = new float[W * H]; int trees = 0;
            for (int t = 0; t < n; t++)
            {
                if (cls[t] != Extract.Trees) continue; trees++;
                int o = t * 9; float mx = (P[o] + P[o + 3] + P[o + 6]) / 3f, my = (P[o + 1] + P[o + 4] + P[o + 7]) / 3f;
                for (int k = 0; k < 4; k++)
                {
                    float x = k < 3 ? P[o + k * 3] : mx, y = k < 3 ? P[o + k * 3 + 1] : my;
                    int cx = (int)((x - Classify.X0) / MCell), cy = (int)((y - Classify.Y0) / MCell);
                    if (cx >= 0 && cy >= 0 && cx < W && cy < H) green[cy * W + cx] = 1;
                }
            }
            Blur(green, W, H, 2); Blur(green, W, H, 2);
            for (int i = 0; i < green.Length; i++) green[i] = Math.Min(1f, green[i] * 1.6f);

            // ---- hill shading: the ground grid at 4 m, smoothed, lit from the north-west
            var z = new float[W * H]; int r = (int)(MCell / Classify.Cell);
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float s = 0; for (int dy = 0; dy < r; dy++) for (int dx = 0; dx < r; dx++) s += ground[(y * r + dy) * Classify.GW + x * r + dx];
                z[y * W + x] = s / (r * r);
            }
            Blur(z, W, H, 2); Blur(z, W, H, 2);      // small banks and ramps go, hills stay
            var px = new byte[W * H * 4];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                float gx = (z[y * W + Math.Min(W - 1, x + 1)] - z[y * W + Math.Max(0, x - 1)]) / (2 * MCell), gy = (z[Math.Min(H - 1, y + 1) * W + x] - z[Math.Max(0, y - 1) * W + x]) / (2 * MCell);
                float sh = (-gx * -0.7071f + -gy * 0.7071f);                // the slope toward the light (from the north-west)
                sh = sh / (0.8f + Math.Abs(sh));                             // soft limit: -1 .. 1
                if (water[i] > 0.5f) sh = 0;
                px[i * 4] = (byte)(water[i] * 255f + 0.5f); px[i * 4 + 1] = (byte)(sand[i] * 255f + 0.5f); px[i * 4 + 2] = (byte)(green[i] * 255f + 0.5f);
                px[i * 4 + 3] = (byte)Math.Max(0, Math.Min(255, 128f + sh * 127f));
            }
            using (var w = new BinaryWriter(File.Create(Path.Combine(outDir, "masks.bin"))))
            {
                w.Write(new[] { (byte)'V', (byte)'M', (byte)'M', (byte)'1' }); w.Write(Classify.X0); w.Write(Classify.Y0); w.Write(MCell); w.Write(W); w.Write(H); w.Write(px);
                Console.WriteLine("masks.bin: " + W + " x " + H + ", " + tiles + " water tiles, " + trees + " tree triangles");
            }
            // a look at it, 16 m a pixel
            int sw = W / 4, shh = H / 4; var rgb = new byte[sw * shh * 3];
            for (int y = 0; y < shh; y++) for (int x = 0; x < sw; x++)
            {
                int i = ((H - 1 - y * 4) * W + x * 4) * 4, o = (y * sw + x) * 3; float a = px[i + 3] / 128f;
                float R = 160 * a, G = 155 * a, B = 149 * a;
                float g = px[i + 2] / 255f; R += (120 * a - R) * g; G += (150 * a - G) * g; B += (110 * a - B) * g;
                float s = px[i + 1] / 255f; R += (200 - R) * s; G += (180 - G) * s; B += (140 - B) * s;
                float wv = px[i] / 255f; R += (110 - R) * wv; G += (160 - G) * wv; B += (170 - B) * wv;
                rgb[o] = (byte)Math.Min(255, R); rgb[o + 1] = (byte)Math.Min(255, G); rgb[o + 2] = (byte)Math.Min(255, B);
            }
            Png.Write(Path.Combine(outDir, "masks.png"), sw, shh, rgb);
        }

        static void Blur(float[] a, int w, int h, int r)
        {
            var t = new float[a.Length]; float k = 1f / (2 * r + 1);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float s = 0; for (int d = -r; d <= r; d++) s += a[y * w + Math.Max(0, Math.Min(w - 1, x + d))]; t[y * w + x] = s * k; }
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float s = 0; for (int d = -r; d <= r; d++) s += t[Math.Max(0, Math.Min(h - 1, y + d)) * w + x]; a[y * w + x] = s * k; }
        }
    }
}
