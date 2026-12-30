// For the preview pictures: a route along the game's own road nodes, as the GPS would draw it.
//   mapbake route <game folder> <out folder> name:x0,y0:x1,y1 ...
// Writes <name>.route.txt (x,y;x,y;...) and prints, for a few places along it, the position and the heading of travel.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CodeWalker.GameFiles;
using CodeWalker.World;
using SharpDX;

namespace MapBake
{
    public static class RouteCmd
    {
        public static void Run(string[] a)
        {
            var c = Extract.Open(a[1]);
            var space = new Space(); space.Init(c, s => { });
            var nodes = new List<YndNode>();
            foreach (var cell in space.NodeGrid.Cells) if (cell?.Ynd?.Nodes != null) foreach (var n in cell.Ynd.Nodes) if (n != null && !n.IsPedNode && n.Links != null && n.Links.Length > 0) nodes.Add(n);
            Console.WriteLine("road nodes " + nodes.Count);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            for (int k = 3; k < a.Length; k++)
            {
                var parts = a[k].Split(':'); var p0 = parts[1].Split(','); var p1 = parts[2].Split(',');
                var s = Near(nodes, float.Parse(p0[0], inv), float.Parse(p0[1], inv)); var e = Near(nodes, float.Parse(p1[0], inv), float.Parse(p1[1], inv));
                var dist = new Dictionary<YndNode, float>(); var prev = new Dictionary<YndNode, YndNode>(); var pq = new PriorityQueue<YndNode, float>();
                dist[s] = 0; pq.Enqueue(s, 0);
                while (pq.Count > 0)
                {
                    pq.TryDequeue(out var n, out float d); if (d > dist[n]) continue; if (n == e) break;
                    foreach (var l in n.Links)
                    {
                        var m = l.Node2; if (m == null || m.IsPedNode) continue;
                        float nd = d + (m.Position - n.Position).Length();
                        if (!dist.TryGetValue(m, out float od) || nd < od) { dist[m] = nd; prev[m] = n; pq.Enqueue(m, nd); }
                    }
                }
                if (!dist.ContainsKey(e)) { Console.WriteLine(parts[0] + ": no way"); continue; }
                var path = new List<Vector3>(); for (var n = e; ; n = prev[n]) { path.Add(n.Position); if (n == s) break; }
                path.Reverse();
                var sb = new StringBuilder(); foreach (var p in path) sb.Append(p.X.ToString("0.0", inv)).Append(',').Append(p.Y.ToString("0.0", inv)).Append(';');
                File.WriteAllText(Path.Combine(a[2], parts[0] + ".route.txt"), sb.ToString());
                Console.WriteLine(parts[0] + ": " + path.Count + " points, " + dist[e].ToString("0", inv) + " m");
                foreach (float frac in new[] { 0.1f, 0.25f, 0.4f, 0.55f, 0.7f })
                {
                    int i = Math.Min(path.Count - 2, (int)(path.Count * frac)); var d = path[i + 1] - path[i];
                    Console.WriteLine(string.Format(inv, "  at {0:0.00}: x={1:0.0} y={2:0.0} heading={3:0.0}", frac, path[i].X, path[i].Y, Math.Atan2(-d.X, d.Y) * 180 / Math.PI));
                }
            }
        }
        static YndNode Near(List<YndNode> nodes, float x, float y)
        {
            YndNode b = null; float bd = float.MaxValue;
            foreach (var n in nodes) { float dx = n.Position.X - x, dy = n.Position.Y - y, d = dx * dx + dy * dy; if (d < bd) { bd = d; b = n; } }
            return b;
        }
    }
}
