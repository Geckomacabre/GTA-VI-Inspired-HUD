using System;
using System.Diagnostics;
using GTA;
using GTA.Native;

namespace ViExtras
{

    public sealed class SelfCheck : Script
    {
        private const string S = "SelfCheck";
        // warn levels: the ped / vehicle pools hold a few hundred in story mode; scripts rarely hold more than tens
        private const int WarnMissionPeds = 60, WarnMissionVehicles = 60, WarnMissionProps = 400, WarnBlips = 600;
        private const long WarnPrivateMb = 14000;

        private readonly int _everyMs;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private long _next = 15000;          // the first line 15 s in, once the world is there
        private int _errors, _warned;
        private int _peds0 = -1, _mPeds0, _mVehs0, _mProps0, _blips0;
        private long _priv0;

        public SelfCheck()
        {
            Paths.Init(this);
            if (!Config.Get(S, "Enabled", true)) return;
            int s = Config.Get(S, "EverySeconds", 60);
            _everyMs = Math.Max(15, s) * 1000;
            Interval = 1000;
            Tick += OnTick;
        }

        private void OnTick(object sender, EventArgs e)
        {
            long now = _clock.ElapsedMilliseconds;
            if (now < _next) return;
            _next = now + _everyMs;
            try
            {
                if (!GameReady.Now) return;
                Sample(now);
            }
            catch (Exception ex)
            {
                if (_errors++ < 3) Log.Write("SelfCheck", ex.GetType().Name + ": " + ex.Message);
            }
        }

        private void Sample(long now)
        {
            Ped[] peds = World.GetAllPeds();
            Vehicle[] vehs = World.GetAllVehicles();
            Prop[] props = World.GetAllProps();
            int blips = World.GetAllBlips().Length;
            int mPeds = Held(peds), mVehs = Held(vehs), mProps = Held(props);

            long privMb, wsMb; int handles, threads;
            using (Process me = Process.GetCurrentProcess())
            {
                privMb = me.PrivateMemorySize64 >> 20;
                wsMb = me.WorkingSet64 >> 20;
                handles = me.HandleCount;
                threads = me.Threads.Count;
            }
            long heapMb = GC.GetTotalMemory(false) >> 20;
            float ft = Game.LastFrameTime;
            int fps = ft > 0f ? (int)Math.Round(1f / ft) : 0;

            if (_peds0 < 0) { _peds0 = peds.Length; _mPeds0 = mPeds; _mVehs0 = mVehs; _mProps0 = mProps; _blips0 = blips; _priv0 = privMb; }

            Log.Write("SelfCheck", (now / 60000) + " min: mem " + privMb + " MB private (" + Signed(privMb - _priv0) + "), "
                + wsMb + " MB in use, .NET heap " + heapMb + " MB, " + handles + " handles, " + threads + " threads | peds "
                + peds.Length + " (held " + mPeds + Since(mPeds, _mPeds0) + "), vehicles " + vehs.Length + " (held " + mVehs
                + Since(mVehs, _mVehs0) + "), props " + props.Length + " (held " + mProps + Since(mProps, _mProps0)
                + "), blips " + blips + Since(blips, _blips0) + " | " + fps + " fps"
                + (Game.IsMissionActive ? ", in a mission" : ""));

            Warn(1, mPeds >= WarnMissionPeds, mPeds + " peds held by scripts (a mod isn't letting them go)");
            Warn(2, mVehs >= WarnMissionVehicles, mVehs + " vehicles held by scripts");
            Warn(4, mProps >= WarnMissionProps, mProps + " props held by scripts");
            Warn(8, blips >= WarnBlips, blips + " blips");
            Warn(16, privMb >= WarnPrivateMb, "the game is using " + privMb + " MB");
        }

        private static int Held(Entity[] all)
        {
            int n = 0;
            foreach (Entity x in all)
                if (x != null && Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, x.Handle)) n++;
            return n;
        }

        private void Warn(int bit, bool now, string what)
        {
            if (!now || (_warned & bit) != 0) return;
            _warned |= bit;
            Log.Write("SelfCheck", "WARN " + what);
        }

        private static string Signed(long d) => (d >= 0 ? "+" : "") + d;
        private static string Since(int v, int v0) => v == v0 ? "" : ", " + Signed(v - v0) + " since start";
    }
}
