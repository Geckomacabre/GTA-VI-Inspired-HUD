// Interior floor plans (C7): vector floors, walls and furniture of the game's interiors, shared by the 3D minimap and
// the 3D pause map. Data: ViInteriors.bin.gz next to this DLL (built offline by build\c7_int\pack.py from each
// interior's collision; the layout is described there and read back by readvin.py).
//
// Resources: only the placement table stays in memory (132 entries, a few KB). An interior's geometry is decoded on
// demand (Get) and dropped by the caller when the player leaves it / the pause map moves away (Drop). Nothing here
// touches the game; callers place the result with Placement.ToWorld.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;

namespace ViMap3D
{
    public sealed class InteriorPoly
    {
        public float[] X, Y;          // all rings' points, local metres (outer ring first, then holes)
        public int[] RingStart;       // RingStart[i]..RingStart[i+1] is ring i; RingStart.Length = rings + 1
        public ushort[] Tris;         // the cap: 3 indices per triangle into X/Y
    }

    public sealed class InteriorFloor
    {
        public float Z, WallHeight, FurnitureHeight;
        public InteriorPoly[] Floor, Walls, Furniture;
    }

    public sealed class InteriorPlan
    {
        public uint Hash; public string Name;
        public InteriorFloor[] Floors;

        /// <summary>The floor the player stands on: the highest floor at or below z + 0.5 (local z).</summary>
        public int FloorAt(float localZ)
        {
            int best = 0;
            for (int i = 0; i < Floors.Length; i++) if (Floors[i].Z <= localZ + 0.5f) best = i;
            return best;
        }

        public int Triangles
        {
            get
            {
                int n = 0;
                foreach (var f in Floors)
                    foreach (var layer in new[] { f.Floor, f.Walls, f.Furniture })
                        foreach (var p in layer) n += p.Tris.Length / 3 + (layer == f.Floor ? 0 : 2 * p.X.Length + p.Tris.Length / 3);
                return n;
            }
        }
    }

    public struct Placement
    {
        public int Arch; public uint Hash; public float X, Y, Z, Heading;
        public void ToWorld(float lx, float ly, out float wx, out float wy)
        {
            float c = (float)Math.Cos(Heading), s = (float)Math.Sin(Heading);
            wx = X + lx * c - ly * s; wy = Y + lx * s + ly * c;
        }
        public void ToLocal(float wx, float wy, out float lx, out float ly)
        {
            float c = (float)Math.Cos(Heading), s = (float)Math.Sin(Heading), dx = wx - X, dy = wy - Y;
            lx = dx * c + dy * s; ly = -dx * s + dy * c;
        }
    }

    public static class Interiors
    {
        public static string Path;
        static Placement[] _places;
        static uint[] _archHash; static string[] _archName; static long[] _archAt;
        static float[] _archBox;      // per arch: x0 y0 x1 y1 of all its floors (local metres), read with the index
        static bool _failed;

        static readonly object _gate = new object();
        static WeakReference _rawRef;
        static int _mpArch = -1;
        static InteriorPlan _mpPlan;

        public static Placement[] Places { get { return Index() ? _places : new Placement[0]; } }

        /// <summary>Reads the small index (names, offsets, placements) once. False if the file is missing or bad.</summary>
        public static bool Index()
        {
            if (_places != null) return true;
            lock (_gate) return IndexLocked();
        }

        static bool IndexLocked()
        {
            if (_places != null) return true;
            if (_failed) return false;
            try
            {
                if (Path == null) Path = System.IO.Path.Combine(Dir(), "ViInteriors.bin.gz");
                byte[] b = RawCached();
                var r = new BinaryReader(new MemoryStream(b));
                if (r.ReadUInt32() != 0x314E4956) throw new InvalidDataException("not VIN1");    // 'VIN1'
                int na = r.ReadInt32(), ni = r.ReadInt32();
                _archHash = new uint[na]; _archName = new string[na]; _archAt = new long[na]; _archBox = new float[na * 4];
                for (int a = 0; a < na; a++)
                {
                    _archAt[a] = r.BaseStream.Position;
                    _box = new float[] { float.MaxValue, float.MaxValue, float.MinValue, float.MinValue };
                    ReadArch(r, false, out _archHash[a], out _archName[a]);
                    Array.Copy(_box, 0, _archBox, a * 4, 4);
                }
                var pl = new Placement[ni];
                for (int i = 0; i < ni; i++)
                {
                    pl[i].Arch = r.ReadUInt16(); pl[i].X = r.ReadSingle(); pl[i].Y = r.ReadSingle(); pl[i].Z = r.ReadSingle(); pl[i].Heading = r.ReadSingle();
                    pl[i].Hash = _archHash[pl[i].Arch];
                }
                if (r.BaseStream.Position != b.Length) throw new InvalidDataException("trailing bytes");
                _places = pl;
                _box = null;
                return true;
            }
            catch (Exception) { _failed = true; return false; }
        }

        /// <summary>The placement whose floors' extent (grown by margin metres) holds the world point, or -1.</summary>
        public static int At(float wx, float wy, float margin) { float side; return At(wx, wy, margin, out side); }

        /// <summary>As At, with the larger side of that placement's floors' extent (metres).</summary>
        public static int At(float wx, float wy, float margin, out float side)
        {
            side = 0f;
            if (!Index()) return -1;
            for (int i = 0; i < _places.Length; i++)
            {
                int a = _places[i].Arch * 4;
                if (_archBox[a] > _archBox[a + 2]) continue;           // no floors
                float lx, ly; _places[i].ToLocal(wx, wy, out lx, out ly);
                if (lx >= _archBox[a] - margin && lx <= _archBox[a + 2] + margin && ly >= _archBox[a + 1] - margin && ly <= _archBox[a + 3] + margin)
                {
                    side = Math.Max(_archBox[a + 2] - _archBox[a], _archBox[a + 3] - _archBox[a + 1]);
                    return i;
                }
            }
            return -1;
        }

        /// <summary>The placement nearest to a world point among those whose MLO hash matches (0 = any).</summary>
        public static int Nearest(float wx, float wy, float wz, uint hash, float maxDist)
        {
            if (!Index()) return -1;
            int best = -1; float bd = maxDist * maxDist;
            for (int i = 0; i < _places.Length; i++)
            {
                if (hash != 0 && _places[i].Hash != hash) continue;
                float dx = _places[i].X - wx, dy = _places[i].Y - wy, dz = _places[i].Z - wz, d = dx * dx + dy * dy + dz * dz;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>Decodes one interior's geometry (a fresh object: the caller keeps it while needed and lets it go).</summary>
        public static InteriorPlan Get(int arch)
        {
            if (!Index() || arch < 0 || arch >= _archAt.Length) return null;
            lock (_gate)
            {
                try
                {
                    var r = new BinaryReader(new MemoryStream(RawCached()));
                    r.BaseStream.Position = _archAt[arch];
                    uint h; string n;
                    return ReadArch(r, true, out h, out n);
                }
                catch (Exception) { return null; }
            }
        }

        /// <summary>The minimap's copy of an interior: the last one decoded is kept (only MinimapPlan reads it).</summary>
        static InteriorPlan GetForMinimap(int arch)
        {
            lock (_gate)
            {
                if (_mpPlan != null && _mpArch == arch) return _mpPlan;
                InteriorPlan plan = Get(arch);
                if (plan != null) { _mpArch = arch; _mpPlan = plan; }
                return plan;
            }
        }

        /// <summary>
        /// For the minimap (bound by reflection, so it needs no types from here): the plan of the interior whose MLO hash
        /// is <paramref name="mloHash"/> and whose placement is within 3 m of the interior position (x, y, z), on the floor
        /// at the player's height pz. Null if it isn't one of ours. Flat:
        ///   [0..3] placement x y z heading  [4] floor z (local)  [5] floor index  [6] the floor's largest side (m)
        ///   [7] record count, then records: kind (0 floor, 1 wall, 2 furniture), height, rings, per ring: n, n x (x, y) local.
        /// </summary>
        public static float[] MinimapPlan(int mloHash, float x, float y, float z, float pz)
        {
            int pi = Nearest(x, y, z, unchecked((uint)mloHash), 3f);
            if (pi < 0) return null;
            Placement p = _places[pi];
            InteriorPlan plan = GetForMinimap(p.Arch);
            if (plan == null || plan.Floors.Length == 0) return null;
            int fi = plan.FloorAt(pz - p.Z);
            InteriorFloor f = plan.Floors[fi];
            var o = new List<float> { p.X, p.Y, p.Z, p.Heading, f.Z, fi, 0f, 0f };
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue; int recs = 0;
            InteriorPoly[][] layers = { f.Floor, f.Walls, f.Furniture };
            float[] heights = { 0f, f.WallHeight, f.FurnitureHeight };
            for (int k = 0; k < 3; k++)
                foreach (InteriorPoly q in layers[k])
                {
                    o.Add(k); o.Add(heights[k]); o.Add(q.RingStart.Length - 1); recs++;
                    for (int r = 0; r + 1 < q.RingStart.Length; r++)
                    {
                        o.Add(q.RingStart[r + 1] - q.RingStart[r]);
                        for (int i = q.RingStart[r]; i < q.RingStart[r + 1]; i++)
                        {
                            o.Add(q.X[i]); o.Add(q.Y[i]);
                            if (k == 0) { x0 = Math.Min(x0, q.X[i]); x1 = Math.Max(x1, q.X[i]); y0 = Math.Min(y0, q.Y[i]); y1 = Math.Max(y1, q.Y[i]); }
                        }
                    }
                }
            o[6] = x1 > x0 ? Math.Max(x1 - x0, y1 - y0) : 10f;
            o[7] = recs;
            return o.ToArray();
        }

        /// <summary>The folder this DLL really is in (scripts\), not Script Hook V .NET's shadow copy in Windows' cache.</summary>
        public static string Dir()
        {
            Assembly a = typeof(Interiors).Assembly;
            try { return System.IO.Path.GetDirectoryName(new Uri(a.CodeBase).LocalPath); }
            catch (Exception) { return System.IO.Path.GetDirectoryName(a.Location); }
        }

        // the decompressed file: the kept copy while the GC hasn't taken it back, else read again (callers hold _gate)
        static byte[] RawCached()
        {
            byte[] b = _rawRef != null ? _rawRef.Target as byte[] : null;
            if (b == null) { b = Raw(); _rawRef = new WeakReference(b); }
            return b;
        }

        static byte[] Raw()
        {
            using (var f = File.OpenRead(Path))
            using (var z = new GZipStream(f, CompressionMode.Decompress))
            using (var m = new MemoryStream()) { z.CopyTo(m); return m.ToArray(); }
        }

        static InteriorPlan ReadArch(BinaryReader r, bool keep, out uint hash, out string name)
        {
            hash = r.ReadUInt32();
            int ln = r.ReadByte(); name = new string(r.ReadChars(ln));
            int nf = r.ReadByte();
            var plan = keep ? new InteriorPlan { Hash = hash, Name = name, Floors = new InteriorFloor[nf] } : null;
            for (int f = 0; f < nf; f++)
            {
                var fl = new InteriorFloor { Z = r.ReadSingle(), WallHeight = r.ReadSingle(), FurnitureHeight = r.ReadSingle() };
                fl.Floor = Layer(r, keep, _box); fl.Walls = Layer(r, keep, null); fl.Furniture = Layer(r, keep, null);
                if (keep) plan.Floors[f] = fl;
            }
            return plan;
        }

        static float[] _box;          // while indexing: the arch being read's floor extent

        static InteriorPoly[] Layer(BinaryReader r, bool keep, float[] box)
        {
            int np = r.ReadUInt16();
            var polys = keep ? new InteriorPoly[np] : null;
            var xs = new List<float>(); var ys = new List<float>(); var rs = new List<int>();
            for (int p = 0; p < np; p++)
            {
                int nr = r.ReadByte();
                xs.Clear(); ys.Clear(); rs.Clear();
                for (int k = 0; k < nr; k++)
                {
                    rs.Add(xs.Count);
                    int n = r.ReadUInt16();
                    for (int i = 0; i < n; i++)
                    {
                        float x = r.ReadInt16() / 100f, y = r.ReadInt16() / 100f;
                        xs.Add(x); ys.Add(y);
                        if (box != null) { if (x < box[0]) box[0] = x; if (y < box[1]) box[1] = y; if (x > box[2]) box[2] = x; if (y > box[3]) box[3] = y; }
                    }
                }
                rs.Add(xs.Count);
                int nt = r.ReadUInt16();
                var t = new ushort[nt * 3];
                for (int i = 0; i < t.Length; i++) t[i] = r.ReadUInt16();
                if (keep) polys[p] = new InteriorPoly { X = xs.ToArray(), Y = ys.ToArray(), RingStart = rs.ToArray(), Tris = t };
            }
            return polys;
        }
    }
}
