using System;
using System.Collections.Generic;
using System.Text;
using GTA;
using GTA.Native;

namespace ViExtras
{
    /// <summary>
    /// 3.0.3 (beta test 3, "LSC not saving": the paint (red pearlescent) was gone after saving and loading, and once
    /// mid-game). Leonida Customs fitted a build to the vehicle itself and kept only the nitrous kit and the Pro
    /// Build by plate. The game's own save keeps a car's mods only for the cars it keeps (garage, personal vehicle),
    /// and a car it creates again (after a load, or once it's streamed out and back) comes back as the game has it:
    /// stock. So the whole build is now kept by plate too (scripts\ViExtras\Save\customs_look.txt, written when a
    /// part is bought), and put back on any car with that plate near the player that doesn't have it:
    /// the car you drive and the ones parked around you. Nothing here runs while the shop is open.
    /// </summary>
    public sealed class CustomsKeeper : Script
    {
        internal static readonly PlateStore Look = new PlateStore("customs_look.txt");
        // what the shop may leave out: nitrous and the Pro Build live elsewhere
        private static readonly string[] Late = { "pearl", "wheelcolor", "xenon", "neon" };
        private readonly bool _enabled;
        private readonly Dictionary<int, string> _seen = new Dictionary<int, string>();   // vehicle handle -> look + what it read after
        private long _sweepAt;

        public CustomsKeeper()
        {
            _enabled = Config.Get("Customs", "Enabled", true) && Config.Get("Customs", "KeepBuilds", true);
            Interval = 1500;
            if (_enabled) Tick += OnTick;
        }

        /// <summary>The build as one line for a plate store: slot=value pairs, each escaped, joined with ';'.</summary>
        internal static string Pack(IDictionary<string, string> owned)
        {
            var sb = new StringBuilder();
            foreach (var kv in owned)
            {
                if (kv.Key == "nitrous" || kv.Key == "kit" || kv.Value == null) continue;
                if (sb.Length > 0) sb.Append(';');
                sb.Append(Uri.EscapeDataString(kv.Key)).Append(':').Append(Uri.EscapeDataString(kv.Value));
            }
            return sb.ToString();
        }

        private static Dictionary<string, string> Unpack(string line)
        {
            var d = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(line)) return d;
            foreach (string pair in line.Split(';'))
            {
                int c = pair.IndexOf(':');
                if (c <= 0) continue;
                d[Uri.UnescapeDataString(pair.Substring(0, c))] = Uri.UnescapeDataString(pair.Substring(c + 1));
            }
            return d;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (LeonidaCustoms.MenuUp || !GameReady.Now) return;
            long now = RealTime.Ms;
            try
            {
                Ped me = Game.Player.Character;
                if (me == null || !me.Exists()) return;
                Vehicle mine = me.CurrentVehicle;
                if (mine != null && mine.Exists()) Keep(mine);
                if (now < _sweepAt) return;
                _sweepAt = now + 4000;   // the cars parked around: every 4 s
                foreach (Vehicle v in World.GetNearbyVehicles(me, 70f)) Keep(v);
                if (_seen.Count > 200) _seen.Clear();
            }
            catch (Exception ex) { Log.Write("Customs", "keeping builds: " + ex.Message); }
        }

        private void Keep(Vehicle v)
        {
            if (v == null || !v.Exists() || Function.Call<int>(Hash.GET_NUM_MOD_KITS, v) <= 0) return;
            string plate = Function.Call<string>(Hash.GET_VEHICLE_NUMBER_PLATE_TEXT, v);
            string line = Look.Get(plate);
            if (string.IsNullOrEmpty(line)) return;
            Dictionary<string, string> want = Unpack(line);
            if (want.Count == 0) return;
            string sig = Signature(v, want);
            int h = v.Handle;
            string key = line + "|" + sig;
            if (_seen.TryGetValue(h, out string last) && last == key) return;   // same look wanted, same car as left
            var differ = new List<string>();
            foreach (var kv in want)
                if (CustomsCar.ReadSlot(v, kv.Key) != kv.Value && kv.Key != "window") differ.Add(kv.Key);
            if (differ.Count > 0)
            {
                Function.Call(Hash.SET_VEHICLE_MOD_KIT, v, 0);
                int stockWheel = Function.Call<int>(Hash.GET_VEHICLE_WHEEL_TYPE, v);
                // the paint first (a respray resets what's on it), then the colours that sit on it, then the rest
                foreach (string s in differ)
                    if (s == "paint1" || s == "paint2" || s == "rgb1" || s == "rgb2") { CustomsCar.Apply(v, s, want, stockWheel); break; }
                foreach (string s in differ)
                    if (Array.IndexOf(Late, s) < 0 && s != "paint1" && s != "paint2" && s != "rgb1" && s != "rgb2") CustomsCar.Apply(v, s, want, stockWheel);
                foreach (string s in differ)
                    if (Array.IndexOf(Late, s) >= 0) CustomsCar.Apply(v, s, want, stockWheel);
                Log.Write("Customs", "put " + plate.Trim() + "'s kept build back (" + string.Join(", ", differ.ToArray()) + ")");
                sig = Signature(v, want);
            }
            _seen[h] = line + "|" + sig;
        }

        private static string Signature(Vehicle v, Dictionary<string, string> want)
        {
            var sb = new StringBuilder();
            foreach (string s in want.Keys) sb.Append(CustomsCar.ReadSlot(v, s)).Append('/');
            return sb.ToString();
        }
    }
}
