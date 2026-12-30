// Stage 1: every SLOD1 model of the base map, in world space, as a triangle soup with a class per triangle.
// Output raw.bin: "MBR1", int32 nTris, then nTris x { float[9] xyz of 3 vertices, byte class, int32 entity }.
using System;
using System.Collections.Generic;
using System.IO;
using CodeWalker;
using CodeWalker.GameFiles;
using SharpDX;

namespace MapBake
{
    public static class Extract
    {
        public const byte Solid = 0, Terrain = 1, Trees = 2, Water = 3, Skip = 4;
        static GameFileCache c;
        static readonly Dictionary<uint, YddFile> Ydds = new Dictionary<uint, YddFile>();
        static readonly HashSet<ulong> seen = new HashSet<ulong>(); static int dup;

        static DrawableBase Find(Archetype arch)
        {
            uint dd = arch.DrawableDict;
            if (dd != 0 && c.YddDict.TryGetValue(dd, out var ydde))
            {
                if (!Ydds.TryGetValue(dd, out var ydd)) { ydd = c.RpfMan.GetFile<YddFile>(ydde); Ydds[dd] = ydd; }
                if (ydd != null && ydd.Dict != null && ydd.Dict.TryGetValue(arch.Hash, out var d)) return d;
                return null;
            }
            if (c.YdrDict.TryGetValue(arch.Hash, out var ydre)) { var ydr = c.RpfMan.GetFile<YdrFile>(ydre); return ydr?.Drawable; }
            return null;
        }

        static byte Class(string shader)
        {
            if (shader == null) return Solid;
            if (shader.Contains("terrain")) return Terrain;
            if (shader.StartsWith("trees")) return Trees;
            if (shader.StartsWith("water")) return Water;
            if (shader.Contains("emissive") || shader.StartsWith("decal") || shader.Contains("glass") || shader.Contains("cutout")) return Skip;
            return Solid;
        }

        public static GameFileCache Open(string game)
        {
            GTA5Keys.LoadFromPath(game, false, null);
            c = new GameFileCache(2L << 30, 10, game, false, "", false, "");
            c.EnableDlc = false; c.LoadVehicles = false; c.LoadPeds = false; c.LoadAudio = false; c.BuildExtendedJenkIndex = false;
            c.Init(s => { }, s => Console.Error.WriteLine("ERR " + s));
            return c;
        }

        public static void Run(string game, string outPath)
        {
            Open(game);
            int ents = 0, tris = 0, bad = 0;
            var names = new List<string>();
            using (var fs = File.Create(outPath))
            using (var w = new BinaryWriter(fs))
            {
                w.Write(new[] { (byte)'M', (byte)'B', (byte)'R', (byte)'1' }); w.Write(0);
                foreach (var kv in c.AllYmapsDict)
                {
                    var e = kv.Value;
                    if (e.Path.IndexOf("levels\\gta5", StringComparison.OrdinalIgnoreCase) < 0) continue;   // the base map, also where an update patched it; no add-on maps
                    YmapFile ymap = null;
                    try { ymap = c.RpfMan.GetFile<YmapFile>(e); } catch { }
                    if (ymap?.AllEntities == null) continue;
                    foreach (var ent in ymap.AllEntities)
                    {
                        var d = ent._CEntityDef;
                        if (d.lodLevel != rage__eLodType.LODTYPES_DEPTH_SLOD1) continue;
                        var arch = c.GetArchetype(d.archetypeName);
                        DrawableBase dr = arch != null ? Find(arch) : null;
                        var models = dr?.DrawableModels?.High;
                        if (models == null) { bad++; continue; }
                        Vector3 pos = ent.Position, scl = ent.Scale; Quaternion q = ent.Orientation;
                        // hei_/lr_/apa_/bkr_ copies of a map file place the same model again
                        if (!seen.Add(((ulong)d.archetypeName.Hash << 32) ^ (ulong)(uint)((int)Math.Round(pos.X) * 73856093 ^ (int)Math.Round(pos.Y) * 19349663 ^ (int)Math.Round(pos.Z) * 83492791))) { dup++; continue; }
                        int id = names.Count; names.Add(e.Name + "/" + (arch.Name ?? d.archetypeName.ToString()));
                        ents++;
                        foreach (var m in models)
                        {
                            if (m.Geometries == null) continue;
                            foreach (var g in m.Geometries)
                            {
                                byte cls = Class(g.Shader?.Name.ToString());
                                if (cls == Skip) continue;
                                var vd = g.VertexData; var ib = g.IndexBuffer?.Indices;
                                if (vd?.VertexBytes == null || ib == null) { bad++; continue; }
                                int stride = vd.VertexStride, n = vd.VertexCount; byte[] vb = vd.VertexBytes;
                                var p = new Vector3[n];
                                for (int i = 0; i < n; i++)
                                {
                                    int o = i * stride;
                                    var v = new Vector3(BitConverter.ToSingle(vb, o), BitConverter.ToSingle(vb, o + 4), BitConverter.ToSingle(vb, o + 8));
                                    p[i] = pos + q.Multiply(v * scl);
                                }
                                for (int i = 0; i + 2 < ib.Length; i += 3)
                                {
                                    int a = ib[i], b = ib[i + 1], cc = ib[i + 2];
                                    if (a >= n || b >= n || cc >= n) continue;
                                    W(w, p[a]); W(w, p[b]); W(w, p[cc]); w.Write(cls); w.Write(id);
                                    tris++;
                                }
                            }
                        }
                    }
                }
                fs.Position = 4; w.Write(tris);
            }
            File.WriteAllLines(Path.ChangeExtension(outPath, ".names.txt"), names);
            // the game's water rectangles (sea, canals, lakes, pools): x0 y0 x1 y1 z type
            var water = new CodeWalker.World.Water(); water.Init(c, st => { });
            var inv = System.Globalization.CultureInfo.InvariantCulture; var wl = new List<string>();
            foreach (var q in water.WaterQuads) wl.Add(string.Format(inv, "{0} {1} {2} {3} {4} {5}", q.minX, q.minY, q.maxX, q.maxY, q.z ?? 0f, q.Type));
            File.WriteAllLines(Path.ChangeExtension(outPath, ".water.txt"), wl);
            Console.WriteLine("water rectangles " + wl.Count);
            Console.WriteLine("extract: " + ents + " SLOD1 models, " + tris + " triangles, " + bad + " without geometry, " + dup + " repeats left out -> " + outPath);
        }

        static void W(BinaryWriter w, Vector3 v) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }
    }
}
