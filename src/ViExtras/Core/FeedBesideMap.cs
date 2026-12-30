using System;
using System.IO;
using GTA;
using GTA.Math;
using GTA.Native;

namespace ViExtras
{

    public sealed class FeedBesideMap : Script
    {
        private const float ToMovie = 720f / Canvas.H;
        private const int SideSignal = 9500, BoundsSignal = 8999;   // 9500 + x / 2: x -1000 .. 998 (movie v6; 16:9 -230, 21:9 +113)
        internal const int PlainSignal = 7900, ViSignal = 7901;

        /// <summary>GTA V's own feed wanted ([Looks] Feed = GTA); HUD OPTIONS sets it live.</summary>
        internal static bool Plain;
        private static bool _stockMovie;
        private bool _beside, _wasPlain;
        private const int ResendMs = 500;
        private const float Gap = 12f;   // canvas px between our thing's top and the feed's bottom edge
        private const int BaseLift = 19;  // the movie's own bottom margin (29 px at 1080p)

        private const float ClearHeight = 3f;   // THEFEED_SET_SCRIPTED_MENU_HEIGHT: no inset, no lift (movie v7 ignores under 1)
        private int _sentAt, _clearedAt, _edge = -230, _loggedEdge = int.MinValue;
        private bool _followEdge, _bounds, _boundsTurn, _lifted, _besidePhone, _phoneLogged;
        private static bool _fitScreen = true;
        private static float _safe = 0.97f;

        public FeedBesideMap()
        {
            Paths.Init(this);
            Plain = Config.LookIsGta("Feed");
            _stockMovie = string.Equals(Config.FileValue(Path.Combine(Paths.Scripts, "ViPacks.ini"), "Packs", "FeedMovie"), "GTA", StringComparison.OrdinalIgnoreCase);
            _beside = Config.Get("Minimap", "FeedBesideMap", true);
            _followEdge = Config.Get("Minimap", "FeedFollowsEdge", true);
            _bounds = Config.Get("Minimap", "FeedBounds", false);
            _besidePhone = Config.Get("Minimap", "FeedBesidePhone", true);
            _fitScreen = Config.Get("Minimap", "FeedFitsScreen", true);
            if (_stockMovie) { Log.Write("Feed", "ViPacks.ini FeedMovie = GTA: GTA's own feed movie, no signals"); return; }
            Tick += OnTick;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!GameReady.Now) return;
            try
            {
                if (Plain || _wasPlain != Plain) { PlainTick(); return; }
                if (!_beside) return;
                _safe = Function.Call<float>(Hash.GET_SAFE_ZONE_SIZE);
                _edge = Edge();
                // left of the phone while it's held up (B12), else over the HUD's own bottom-right things, at once
                int inset = _besidePhone ? PhoneInset() : 0;
                float top = FeedRoom.Top;
                int lift = top < Canvas.H - 1f ? (int)Math.Round((Canvas.H - top + Gap) * ToMovie) : 0;
                int now = RealTime.Tick;
                if (inset > 0)
                {
                    Function.Call(Hash.THEFEED_SET_SCRIPTED_MENU_HEIGHT, 1f + Math.Min(inset, 999) / 1000f);
                    _lifted = true;
                    if (!_phoneLogged) { _phoneLogged = true; Log.Write("Feed", "phone up: the posts' right edge " + inset + " movie px in (feed movie v7)"); }
                }
                else if (lift > BaseLift)
                {
                    Function.Call(Hash.THEFEED_SET_SCRIPTED_MENU_HEIGHT, 2f + Math.Min(lift, 700) / 1000f);
                    _lifted = true;
                }
                else if (_lifted || now - _clearedAt > ResendMs)
                {
                    // N42: 3, not 0. Movie v7 leaves the inset and lift alone for anything under 1 (GTA's own help height),
                    // so the clear must be 1 or more; 3 and up is "none" to v6 too. Resent: a lost clear doesn't stick.
                    Function.Call(Hash.THEFEED_SET_SCRIPTED_MENU_HEIGHT, ClearHeight);
                    _lifted = false;
                    _clearedAt = now;
                }

                // every frame, so the next post always carries it (GTA only hands it over with a post, and the movie forgets
                // it now and then); FeedFitsScreen = False: every ResendMs, as before
                if ((!_fitScreen || _bounds) && now - _sentAt <= ResendMs) return;
                _sentAt = now;
                // one number a post: the outline (when asked for) and the edge take turns
                _boundsTurn = _bounds && !_boundsTurn;
                if (_boundsTurn)
                {
                    Function.Call(Hash.THEFEED_SET_BACKGROUND_COLOR_FOR_NEXT_POST, BoundsSignal);
                    return;
                }
                Function.Call(Hash.THEFEED_SET_BACKGROUND_COLOR_FOR_NEXT_POST, SideSignal + _edge / 2);
                if (_edge != _loggedEdge)
                {
                    _loggedEdge = _edge;
                    Log.Write("Feed", "GTA's feed bottom right: the right edge " + _edge + " movie px from the movie's 16:9 box's (aspect " + (Canvas.RealW / Canvas.H).ToString("0.000") + ", safe zone " + _safe.ToString("0.00") + (_followEdge ? ", screen edge" : ", 16:9 frame edge") + ")");
                }
            }
            catch (Exception ex)
            {
                Log.Write("Feed", "bottom right: " + ex.Message);
            }
        }

        private static readonly float[] MapA = { 1.3333f, 1.6f, 1.7778f, 2.0741f, 2.3889f, 2.6667f, 3.2f, 3.5556f };
        private static readonly float[] MapL = { 233.5f, 339.4f, 410.0f, 372.3f, 313.25f, 245.7f, 87.4f, -38.0f };

        // Beta 14: GTA keeps the feed's frame inside its safe zone (Settings > Display > Safezone Size), so a smaller safe
        // zone pushes the cards right, off the screen. MapA / MapL didn't know: they're one PC's, at 0.97, and the 16:10
        // number came from a player at 0.90. All of it measured in game on 2026-12-27 (the window resized live, the game's
        // own GET_ACTUAL_SCREEN_RESOLUTION checked at each size, the frame's outline drawn by FeedBounds):
        // FitL: the movie x at the screen's left edge at 0.97; FitS: how much less it is at 0.90.
        private static readonly float[] FitA = { 1.25f, 1.3333f, 1.5f, 1.6f, 1.6667f, 1.7778f, 1.8963f, 2.0741f, 2.3704f, 2.3889f, 2.6667f, 3.0f, 3.1852f, 3.5537f };
        private static readonly float[] FitL = { 291.2f, 310.0f, 347.3f, 369.7f, 384.1f, 409.6f, 397.0f, 372.0f, 316.7f, 312.9f, 245.7f, 151.0f, 91.8f, -37.6f };
        private static readonly float[] FitSA = { 1.25f, 1.3333f, 1.6f, 1.7778f, 2.0741f, 2.3704f, 2.6667f, 3.1852f, 3.5537f };
        private static readonly float[] FitS = { 18.6f, 22.0f, 30.5f, 38.0f, 46.0f, 54.5f, 62.0f, 75.0f, 89.3f };

        /// <summary>The feed movie's x at the screen's left edge, for a screen of this aspect (width / height).</summary>
        internal static float MovieLeft(float a)
        {
            return _fitScreen ? FitLeft(a, _safe) : OnTable(MapA, MapL, a);
        }

        /// <summary>The same with GTA's safe zone (GET_SAFE_ZONE_SIZE, 0.9 .. 1) taken in.</summary>
        internal static float FitLeft(float a, float safe)
        {
            if (!(safe >= 0.8f && safe <= 1f)) safe = 0.9f;   // unreadable: the smallest one GTA has, the cards furthest in
            return OnTable(FitA, FitL, a) - OnTable(FitSA, FitS, a) * (0.97f - safe) / 0.07f;
        }

        private static float OnTable(float[] at, float[] left, float a)
        {
            int n = at.Length, i = 1;
            while (i < n - 1 && a > at[i]) i++;
            return left[i - 1] + (a - at[i - 1]) * (left[i] - left[i - 1]) / (at[i] - at[i - 1]);
        }

        /// <summary>The feed movie's x at this screen x (canvas px, 0 .. RealW).</summary>
        internal static float MovieX(float screenX)
        {
            return MovieLeft(Canvas.RealW / Canvas.H) + screenX * ToMovie;
        }

        // The posts' right edge, from the movie's 16:9 box's (1920), in even movie px (the movie gets it as 9500 + x / 2):
        // the screen's right edge, or ([Minimap] FeedFollowsEdge = False) the centred 16:9 frame's on a wider screen.
        private int Edge()
        {
            float w = Canvas.RealW, right = MovieX(w);
            if (!_followEdge) right = Math.Min(right, MovieX((w + 1920f) * 0.5f));
            int half = (int)Math.Round((right - 1920f) * 0.5f, MidpointRounding.AwayFromZero);
            return 2 * Math.Max(-500, Math.Min(499, half));
        }

        private const float WidthPerHeight = 0.56f, PhoneGap = 16f, PhoneXDiv = 1.238f;

        private int PhoneInset()
        {
            Ped me = Game.Player.Character;
            if (me == null || !me.Exists() || !Function.Call<bool>(Hash.IS_PED_RUNNING_MOBILE_PHONE_TASK, me.Handle)) return 0;
            if (Function.Call<int>(Hash.GET_FOLLOW_PED_CAM_VIEW_MODE) == 4) return 0;   // first person: in the hand, not up
            var pos = new OutputArgument();
            Function.Call(Hash.GET_MOBILE_PHONE_POSITION, pos);
            Vector3 p = pos.GetResult<Vector3>();
            float depth = -p.Z;
            if (depth < 1f) return 0;
            bool hidef = Function.Call<bool>(Hash.GET_IS_HIDEF);
            float stockDepth = PhoneStage.StockDepth(hidef);
            float scale = PhoneStage.Up ? PhoneStage.Scale : PhoneStage.StockScaleOf;
            float aspect = Canvas.RealW / Canvas.H;
            float tan = PhoneStage.TanHalfFovOf > 0f ? PhoneStage.TanHalfFovOf : 1f;
            float height = PhoneStage.StockHeightOf * (scale / PhoneStage.StockScaleOf) * (stockDepth / depth);   // of the screen's height
            float centre = 0.5f + 0.5f * p.X / (depth * tan * PhoneXDiv);                                         // of its width
            float middle = 0.5f - 0.5f * p.Y / (depth * tan);                                                      // of its height
            float wide = height * WidthPerHeight / aspect;
            float left = centre - wide * 0.5f;
            if (height <= 0f || left >= 1f || middle - height * 0.5f > 0.97f) return 0;
            // from the posts' right edge (the movie's: its 16:9 box's edge, plus the edge sent, less its own margin, 25) to the
            // phone's left, less a gap, all in movie px
            float postsRight = Math.Min(1920f + _edge, 2560f) - 25f;
            float phoneLeft = MovieX(Canvas.RealW * Math.Max(0f, left)) - PhoneGap * ToMovie;
            return Math.Max(0, Math.Min(999, (int)Math.Round(postsRight - phoneLeft)));
        }

        // GTA V's feed: the plain number, again every ResendMs (GTA hands it over with the next post only); once back to
        // VI, ViSignal is sent for a few seconds so the next post carries it, then the usual numbers take over.
        private int _viUntil;

        private void PlainTick()
        {
            int now = RealTime.Tick;
            if (Plain && _lifted) { Function.Call(Hash.THEFEED_SET_SCRIPTED_MENU_HEIGHT, ClearHeight); _lifted = false; }
            if (!Plain && _wasPlain && _viUntil == 0) _viUntil = now + 5000;
            if (!Plain && now - _viUntil > 0) { _wasPlain = false; _viUntil = 0; _sentAt = 0; return; }
            if (Plain && !_wasPlain) { _wasPlain = true; _viUntil = 0; _sentAt = 0; Log.Write("Feed", "GTA V's own feed asked for (" + PlainSignal + ")"); }
            if (now - _sentAt <= ResendMs) return;
            _sentAt = now;
            Function.Call(Hash.THEFEED_SET_BACKGROUND_COLOR_FOR_NEXT_POST, Plain ? PlainSignal : ViSignal);
        }
    }
}
