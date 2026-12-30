using System;
using GTA;
using GTA.Native;

namespace ViExtras
{

    public sealed class PhoneScreen : Script
    {
        internal static bool On, White;
        private readonly bool _whitePack;
        private readonly bool _celsius;
        private readonly int _everyMs;
        private readonly bool _standAside;   // GTA V Enhanced without [Phone] EnhancedScreenCalls (N2)

        private static readonly int Michael = Game.GenerateHash("player_zero"), Franklin = Game.GenerateHash("player_one"),
            Trevor = Game.GenerateHash("player_two");

        private int _movie;            // our reference to the phone movie, 0 = none
        private string _movieName;
        private long _next;
        private bool _lastStage, _failed;

        public PhoneScreen()
        {
            Paths.Init(this);
            On = Config.Get("Phone", "Weather", true);
            _celsius = Config.Get("Phone", "Celsius", false);
            _everyMs = Math.Max(250, Config.Get("Phone", "WeatherEveryMs", 2000));
            White = Config.Get("Phone", "WhiteBody", true);

            _standAside = Canvas.Enhanced && !Config.Get("Phone", "EnhancedScreenCalls", false);
            if (_standAside) Log.Write("PhoneScreen", "GTA V Enhanced: the phone's weather, stage flag and white body are left out ([Phone] EnhancedScreenCalls = False)");
            try
            {
                string game = System.IO.Path.GetDirectoryName(Paths.Scripts.TrimEnd('\\', '/'));
                _whitePack = System.IO.File.Exists(System.IO.Path.Combine(game, "mods", "update", "x64", "dlcpacks", "viphone", "dlc.rpf"));
            }
            catch { _whitePack = false; }
            Tick += OnTick;
            Aborted += (s, e) => Release();
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (_standAside) return;
            try
            {
                Ped me = Game.Player.Character;
                bool out_ = !_failed && GameReady.Now && me != null && me.Exists() && !me.IsDead &&
                            Function.Call<bool>(Hash.IS_PED_RUNNING_MOBILE_PHONE_TASK, me.Handle);
                if (!out_) { Release(); return; }
                if (White && (_whitePack || me.Model.Hash == Trevor))
                    Function.Call(Hash.SET_PLAYER_PHONE_PALETTE_IDX, Game.Player.Handle, 7);

                string name = MovieFor(me.Model.Hash);
                if (_movie != 0 && name != _movieName) Release();
                if (_movie == 0)
                {
                    _movie = Function.Call<int>(Hash.REQUEST_SCALEFORM_MOVIE, name);
                    _movieName = name;
                    _next = 0;
                }
                if (_movie == 0 || !Function.Call<bool>(Hash.HAS_SCALEFORM_MOVIE_LOADED, _movie)) return;

                // the stage flag at once when it changes; both again every _everyMs (a call that lands before the
                // home screen has hooked its methods is lost, so nothing relies on a single send)
                bool stage = PhoneStage.Up;
                long now = Game.GameTime;
                bool due = now >= _next;
                if (stage != _lastStage || due)
                {
                    Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, _movie, "VI_SET_STAGE");
                    Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_BOOL, stage);
                    Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);
                    _lastStage = stage;
                }
                if (!due) return;
                _next = now + _everyMs;

                int glyph = 0, temp = 0;
                if (On) Weather(out glyph, out temp);   // off: 0 clears the icon, the day shows
                Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, _movie, "VI_SET_WEATHER");
                Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, glyph);
                Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, temp);
                Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);
            }
            catch (Exception ex)
            {
                Log.Write("PhoneScreen", ex.ToString());
                Release();
                _failed = true;
            }
        }

        private static string MovieFor(int model) =>
            model == Franklin ? "cellphone_badger" : model == Trevor ? "cellphone_facade" : "cellphone_ifruit";

        // our reference only: the phone scripts keep their own
        private void Release()
        {
            if (_movie == 0) return;
            int m = _movie;
            _movie = 0;
            _movieName = null;
            try
            {
                var arg = new OutputArgument(m);
                Function.Call(Hash.SET_SCALEFORM_MOVIE_AS_NO_LONGER_NEEDED, arg);
            }
            catch { }
        }

        // ---- the weather: the type the sky is mostly showing now, and a temperature for it

        private struct Kind
        {
            public readonly int Day, Night;
            public readonly float Low, High;   // degrees F: about 5 am, about 3 pm
            public Kind(int day, int night, float low, float high) { Day = day; Night = night; Low = low; High = high; }
        }

        private static readonly System.Collections.Generic.Dictionary<int, Kind> Kinds = Build();

        private static System.Collections.Generic.Dictionary<int, Kind> Build()
        {
            var d = new System.Collections.Generic.Dictionary<int, Kind>();
            void K(string n, int day, int night, float lo, float hi) => d[Game.GenerateHash(n)] = new Kind(day, night, lo, hi);
            K("EXTRASUNNY", 1, 2, 78, 96);
            K("CLEAR", 1, 2, 72, 90);
            K("NEUTRAL", 3, 4, 70, 86);
            K("CLOUDS", 3, 4, 68, 82);
            K("OVERCAST", 5, 5, 66, 78);
            K("SMOG", 3, 4, 74, 88);
            K("FOGGY", 9, 9, 62, 74);
            K("CLEARING", 3, 4, 66, 80);
            K("RAIN", 6, 6, 62, 74);
            K("THUNDER", 7, 7, 64, 76);
            K("SNOW", 8, 8, 24, 34);
            K("SNOWLIGHT", 8, 8, 24, 34);
            K("BLIZZARD", 8, 8, 14, 26);
            K("XMAS", 8, 8, 26, 36);
            K("HALLOWEEN", 5, 5, 50, 60);
            return d;
        }

        private void Weather(out int glyph, out int temp)
        {
            var prev = new OutputArgument();
            var next = new OutputArgument();
            var pct = new OutputArgument();
            Function.Call(Hash.GET_CURR_WEATHER_STATE, prev, next, pct);
            int type = pct.GetResult<float>() >= 0.5f ? next.GetResult<int>() : prev.GetResult<int>();
            if (!Kinds.TryGetValue(type, out Kind k)) k = new Kind(1, 2, 72, 90);

            int h = Function.Call<int>(Hash.GET_CLOCK_HOURS);
            float hour = h + Function.Call<int>(Hash.GET_CLOCK_MINUTES) / 60f;
            bool night = h >= 20 || h < 6;
            glyph = night ? k.Night : k.Day;

            // 0 at 5 am, 1 at 3 pm (rising over 10 h), back down to 0 by 5 am (falling over 14 h)
            float t;
            if (hour >= 5f && hour <= 15f) t = 0.5f - 0.5f * (float)Math.Cos(Math.PI * (hour - 5f) / 10f);
            else
            {
                float since = hour > 15f ? hour - 15f : hour + 9f;
                t = 0.5f + 0.5f * (float)Math.Cos(Math.PI * since / 14f);
            }
            float f = k.Low + (k.High - k.Low) * t;
            temp = (int)Math.Round(_celsius ? (f - 32f) * 5f / 9f : f);
        }
    }
}
