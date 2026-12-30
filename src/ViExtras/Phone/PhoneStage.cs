using System;
using System.Drawing;
using GTA;
using GTA.Math;
using GTA.Native;

namespace ViExtras
{

    public sealed class PhoneStage : Script
    {
        private const int Select = 176, Cancel = 177, Option = 178;
        private const int FirstPerson = 4;

        internal static bool On;
        /// <summary>The phone is held up big: the HUD hides for it (ScreenCover.Covered), not the minimap.</summary>
        internal static bool Up { get; private set; }
        /// <summary>While Up: the scale and roll it was given this frame (FeedBesideMap keeps the feed left of it).</summary>
        internal static float Scale { get; private set; }
        internal static float RollDeg { get; private set; }
        /// <summary>[Phone] StockScale / StockHeight: GTA's own phone's scale and its height on screen (0..1).</summary>
        /// <summary>The depth StockHeight was measured at: the HD phone's. GTA holds it nearer on a screen under 720 lines
        /// (91.5), where the big phone came out 113 / 91.5 = 1.23 too big: cut off, over its own keys and the posts.</summary>
        internal static float StockDepth(bool hidef) => !_cleanS && !hidef ? 91.5f : 113f;
        private static bool _cleanS = true;

        internal static float StockScaleOf = 500f, StockHeightOf = 0.45f, TanHalfFovOf = 1f;

        private readonly float _screenX, _screenY, _height, _stockHeight, _tanHalfFov, _roll, _stockScale, _maxDepth, _bottom;
        private bool _placedLogged;
        private readonly int _blendMs;
        private readonly string _timecycle;
        private readonly float _timecycleStrength;
        private readonly bool _hideHud, _legend, _reminders;
        private readonly int _camera;

        // Beta 14 ("a graphical glitch when the phone opens"), seen frame by frame in game 2026-12-27: GTA's phone script runs
        // after this one in a frame. The frame it takes the phone back (to put it away, or to turn it for an email that
        // opens by itself as the phone comes up) it puts its own place back but leaves y where it was, so this still took
        // the phone for held up and gave it the big scale again, and GTA then drew that a frame at its own near depth:
        // the phone across the whole screen for one frame, every time. Now a phone that isn't where this left it is
        // GTA's (_theirs) till it leaves its up spot, and the email app, which turns it, is never held up big.
        // [Phone] CleanHandOver = False: as before.
        private readonly bool _clean;
        private readonly int _email, _mpEmail;
        private Vector3 _set, _stock;
        private bool _theirs;
        private long _theirsAt;
        private int _still;

        private long _since = -1;
        private bool _panelsHeld, _tcOurs;
        private int _tcIndex = -1;

        public PhoneStage()
        {
            Paths.Init(this);
            const string S = "Phone";
            On = Config.Get(S, "Enabled", true);
            _screenX = Config.Get(S, "ScreenX", 0.72f);
            _screenY = Config.Get(S, "ScreenY", 0.55f);
            _height = Config.Get(S, "Height", 0.85f);
            _stockHeight = Config.Get(S, "StockHeight", 0.45f);
            _tanHalfFov = Config.Get(S, "TanHalfFov", 1f);
            _roll = Config.Get(S, "Roll", -10f);
            _stockScale = Config.Get(S, "StockScale", 500f);
            _blendMs = Config.Get(S, "BlendMs", 180);
            _maxDepth = Math.Max(113f, Config.Get(S, "MaxDepth", 300f));
            _bottom = Math.Min(1f, Math.Max(0.6f, Config.Get(S, "Bottom", 0.98f)));
            _timecycle = Config.Get(S, "Timecycle", "hud_def_blur") ?? "";
            _timecycleStrength = Config.Get(S, "TimecycleStrength", 0.7f);
            _hideHud = Config.Get(S, "HideHud", true);
            _legend = Config.Get(S, "Legend", true);
            _reminders = Config.Get(S, "LegendReminders", false);
            _camera = Game.GenerateHash("appcamera");
            _clean = Config.Get(S, "CleanHandOver", true);
            _cleanS = _clean;
            _email = Game.GenerateHash("appemail");
            _mpEmail = Game.GenerateHash("appmpemail");
            StockScaleOf = _stockScale;
            StockHeightOf = _stockHeight;
            TanHalfFovOf = _tanHalfFov;

            Tick += OnTick;
            Aborted += (s, e) => StandDown();
        }

        private void OnTick(object sender, EventArgs e)
        {
            try
            {
                if (!On || !GameReady.Now || !Want(out Vector3 live, out float upY)) { StandDown(); return; }
                Frame(live, upY);
            }
            catch (Exception ex)
            {
                Log.Write("PhoneStage", ex.ToString());
                StandDown();
            }
        }

        // The phone is up and settled where flashhand leaves it: its live y is flashhand's "up" y.
        private bool Want(out Vector3 live, out float upY)
        {
            live = Vector3.Zero;
            upY = 0f;
            Ped me = Game.Player.Character;
            if (me == null || !me.Exists() || me.IsDead) return false;
            if (!Function.Call<bool>(Hash.IS_PED_RUNNING_MOBILE_PHONE_TASK, me.Handle)) { _theirs = false; _still = 0; return false; }
            if (HudBridge.Paused || HudBridge.Busy) return false;
            if (Function.Call<int>(Hash.GET_FOLLOW_PED_CAM_VIEW_MODE) == FirstPerson) return false;
            if (Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, _camera) > 0) return false;
            var pos = new OutputArgument();
            Function.Call(Hash.GET_MOBILE_PHONE_POSITION, pos);
            live = pos.GetResult<Vector3>();
            // cellphone_flashhand's Global_21602 (HD; SD: -35.3), times the safe zone
            float sz = Function.Call<float>(Hash.GET_SAFE_ZONE_SIZE);
            upY = sz * (Function.Call<bool>(Hash.GET_IS_HIDEF) ? -53.3f : -35.3f);
            if (Math.Abs(live.Y - upY) >= 0.01f) { _theirs = false; _still = 0; return false; }
            if (!_clean) return true;
            if (Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, _email) > 0 ||
                Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, _mpEmail) > 0) return false;
            long now = Game.GameTime;
            if (Up && (Math.Abs(live.X - _set.X) > 0.05f || Math.Abs(live.Z - _set.Z) > 0.05f)) { _theirs = true; _theirsAt = now; }
            if (_theirs && now - _theirsAt > 600) _theirs = false;   // put back up, and left there
            if (_theirs) return false;
            // on its way up it goes past the up spot and comes back: only once it rests there
            return Up || ++_still >= 3;
        }

        private void Frame(Vector3 live, float upY)
        {
            long now = Game.GameTime;
            bool hidef = Function.Call<bool>(Hash.GET_IS_HIDEF);
            float sz = Function.Call<float>(Hash.GET_SAFE_ZONE_SIZE);
            Vector3 stock = hidef ? new Vector3(sz * 117.2f, upY, -113f) : new Vector3(sz * 85.7f, upY, -91.5f);
            if (_since < 0) _since = now;
            float k = _blendMs <= 0 ? 1f : Num.EaseOut(Math.Min(1f, (now - _since) / (float)_blendMs));

            // where the centre goes: screen y = y / (-z * tan), screen x = x / (-z * tan * aspect), both -1..1
            float ndcY = Math.Min(-0.02f, 1f - 2f * _screenY);
            float depth = upY / (ndcY * _tanHalfFov);                 // > 0
            // The phone camera has a far clip plane: past roughly 360-440 the phone is cut off and then not drawn at all
            // (bug_2026-12-03_phone: ScreenY 0.55 wanted 533). With y held, a capped depth puts the centre a little
            // lower than ScreenY; the height then shrinks so the bottom stays on the screen.
            depth = Math.Max(-stock.Z, Math.Min(depth, _maxDepth));
            float centreY = 0.5f - 0.5f * upY / (depth * _tanHalfFov);   // 0..1 from the top
            float height = Math.Max(_stockHeight, Math.Min(_height, 2f * (_bottom - centreY)));
            float aspect = Function.Call<float>(Hash.GET_ASPECT_RATIO, false);
            float x = (2f * _screenX - 1f) * aspect * _tanHalfFov * depth;
            float scale = _stockScale * (height / _stockHeight) * (depth / StockDepth(hidef));
            if (!_placedLogged)
            {
                _placedLogged = true;
                Log.Write("PhoneStage", string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "big phone at ({0:0.#}, {1:0.#}, {2:0.#}) scale {3:0}: centre {4:0.000} x {5:0.000} y, height {6:0.00} " +
                    "(aspect {7:0.000}, safe zone {8:0.00}; stock ({9:0.#}, {1:0.#}, {10:0.#}) scale {11:0})",
                    x, upY, -depth, scale, _screenX, centreY, height, aspect, sz, stock.X, stock.Z, _stockScale));
            }

            var at = new Vector3(Lerp(stock.X, x, k), upY, Lerp(stock.Z, -depth, k));
            _set = at;
            _stock = stock;
            Function.Call(Hash.SET_MOBILE_PHONE_POSITION, at.X, at.Y, at.Z);
            Function.Call(Hash.SET_MOBILE_PHONE_ROTATION, -90f, _roll * k, 0f, 0);
            Function.Call(Hash.SET_MOBILE_PHONE_SCALE, Lerp(_stockScale, scale, k));
            Scale = Lerp(_stockScale, scale, k);
            RollDeg = _roll * k;

            Up = true;
            Dim(k);
            if (_hideHud) HideHud();
            // the phone's right side, as a share of the screen's width (measured 2026-12-27: 0.50 to 0.53 as wide as tall)
            _phoneRight = 0.5f + 0.5f * x / (depth * _tanHalfFov * 1.238f) + 0.265f * height / aspect;
            if (_legend && k >= 1f) Legend();
        }

        private static float Lerp(float a, float b, float k) => a + (b - a) * k;

        // the world behind the phone, as the radio wheel's: GTA's menu blur, eased in
        private void Dim(float k)
        {
            if (_timecycle.Length == 0) return;
            if (_tcOurs && Function.Call<int>(Hash.GET_TIMECYCLE_MODIFIER_INDEX) != _tcIndex) { _tcOurs = false; return; }   // someone else's now
            if (!_tcOurs)
            {
                if (Function.Call<int>(Hash.GET_TIMECYCLE_MODIFIER_INDEX) != -1) return;   // another one is on: leave it
                Function.Call(Hash.SET_TIMECYCLE_MODIFIER, _timecycle);
                _tcIndex = Function.Call<int>(Hash.GET_TIMECYCLE_MODIFIER_INDEX);
                _tcOurs = true;
            }
            Function.Call(Hash.SET_TIMECYCLE_MODIFIER_STRENGTH, _timecycleStrength * k);
        }

        // everything but the minimap and the feed: GTA6Hud's panels (held), ViExtras' own (ScreenCover.Covered reads
        // Up), GTA's own pieces this frame
        private void HideHud()
        {
            if (!_panelsHeld) { HudBridge.HoldGta6HudPanelsHidden(true); _panelsHeld = true; }
            foreach (int c in GtaHud) Function.Call(Hash.HIDE_HUD_COMPONENT_THIS_FRAME, c);
        }

        // wanted stars, weapon icon, cash, MP cash, vehicle name, area, vehicle class, street, cash change, weapon stats
        private static readonly int[] GtaHud = { 1, 2, 3, 4, 6, 7, 8, 9, 13, 20 };

        // bottom right, right-aligned rows: the word, then its button (vice_hud's #prompts, Prompts' metrics)
        private const float Px = 25.3f, GlyphH = 28f, Gap = 13f, RowH = 42f, RowGap = 10.8f;
        private static readonly float Right = 1.31f * 1.7778f * 10.8f;
        private const float Bottom = 3.75f * 10.8f;
        private static readonly Color White = Color.FromArgb(250, 250, 247);

        private float _phoneRight;

        // beta 14: SELECT's first letter was behind the phone at 1920 x 1080, so the rows shrink to the room there is
        private void Legend()
        {
            float y = Canvas.H - Bottom;
            _fit = 1f;
            if (_clean)
            {
                Art.Entry g = Glyphs.ForControl(Select);
                float need = TextKit.Measure("SELECT", TextFace.Display, Px) + Gap + (g != null && g.BoxH > 0f ? g.BoxW * GlyphH / g.BoxH : GlyphH);
                float room = Canvas.W - Right - _phoneRight * Canvas.W - 8f;
                _fit = Math.Max(0.6f, Math.Min(1f, room / need));
            }
            Row("EXIT", Cancel, ref y);
            Row("SELECT", Select, ref y);
            if (_reminders) Row("REMINDERS", Option, ref y);
        }

        private static float _fit = 1f;

        private static void Row(string word, int control, ref float bottom)
        {
            float Px = PhoneStage.Px * _fit, GlyphH = PhoneStage.GlyphH * _fit, Gap = PhoneStage.Gap * _fit;
            float top = bottom - RowH, cy = top + RowH * 0.5f;
            float x = Canvas.W - Right;
            Art.Entry g = Glyphs.ForControl(control);
            if (g != null && g.BoxH > 0f)
            {
                float s = GlyphH / g.BoxH, w = g.BoxW * s;
                x -= w;
                Art.Draw(g, x, cy - GlyphH * 0.5f, Color.White, s);
                x -= Gap;
            }
            float cap = TextKit.CapHeight(TextFace.Display, Px);
            float capTop = cy - cap * 0.5f;
            float textY = capTop - (TextKit.Baseline(TextFace.Display, Px) - cap);
            TextKit.Draw(word, TextFace.Display, Px, x, textY, White, TextAlign.Right, true);
            bottom = top - RowGap;
        }

        private void StandDown()
        {
            if (Up)
            {
                // flashhand doesn't set the scale when it lowers the phone: put GTA's back at once
                try { Function.Call(Hash.SET_MOBILE_PHONE_SCALE, _stockScale); } catch { }
                // Still up where flashhand left it (BigPhone switched off, first person, a menu, the up test missing a
                // frame): flashhand won't place it again until it's lowered, so its own up spot and angle go back too.
                // Not when flashhand has moved it (y changed): that's flashhand's.
                try
                {
                    var pos = new OutputArgument();
                    Function.Call(Hash.GET_MOBILE_PHONE_POSITION, pos);
                    Vector3 live = pos.GetResult<Vector3>();
                    if (_clean)
                    {
                        // still where this put it: back to GTA's own spot, whatever the screen has turned into since (a
                        // resolution changed with the phone up left it small and far off). Anywhere else, GTA has it.
                        if (Math.Abs(live.X - _set.X) <= 0.05f && Math.Abs(live.Z - _set.Z) <= 0.05f)
                        {
                            Function.Call(Hash.SET_MOBILE_PHONE_POSITION, _stock.X, live.Y, _stock.Z);
                            Function.Call(Hash.SET_MOBILE_PHONE_ROTATION, -90f, 0f, 0f, 0);
                        }
                    }
                    else
                    {
                    float sz = Function.Call<float>(Hash.GET_SAFE_ZONE_SIZE);
                    bool hidef = Function.Call<bool>(Hash.GET_IS_HIDEF);
                    float upY = sz * (hidef ? -53.3f : -35.3f);
                    if (Math.Abs(live.Y - upY) < 0.01f)
                    {
                        if (hidef) Function.Call(Hash.SET_MOBILE_PHONE_POSITION, sz * 117.2f, upY, -113f);
                        else Function.Call(Hash.SET_MOBILE_PHONE_POSITION, sz * 85.7f, upY, -91.5f);
                        Function.Call(Hash.SET_MOBILE_PHONE_ROTATION, -90f, 0f, 0f, 0);
                    }
                    }
                }
                catch { }
            }
            Up = false;
            _since = -1;
            if (_panelsHeld) { HudBridge.HoldGta6HudPanelsHidden(false); _panelsHeld = false; }
            if (_tcOurs)
            {
                _tcOurs = false;
                try { if (Function.Call<int>(Hash.GET_TIMECYCLE_MODIFIER_INDEX) == _tcIndex) Function.Call(Hash.CLEAR_TIMECYCLE_MODIFIER); } catch { }
            }
        }
    }
}
