// The radio wheel's HUD: vi_radio's html/ (index.html, style.css, app.js),
// drawn with the pictures tools/render/radio.py renders from that page; and,
// by default, GTA VI's own radio menu ([Radio] Gta6Look), measured off the
// user's recording of the game and drawn here (nothing of GTA VI's is copied).
// Credits and licence: see Radio.cs.
using System;
using System.Collections.Generic;
using System.Drawing;

namespace ViExtras
{

    internal sealed class RadioHud
    {
        internal enum View { Vehicle, Radio, OnDemand }

        internal sealed class Item
        {
            public string Name, Label, Genre;   // game name, Config.Stations label / genre
            public string Key, GenreKey;
            public bool Off;
            public string Custom;
            public bool Empty;                  // On Demand with no music yet: the tile says so, the Genre line how

            // The VEHICLE tab's tiles (VehicleControls): a line icon on the slate, tinted; the
            // state under the name; the verb on Cross's prompt; the list's on Square's.
            public string Icon;
            public Color IconColor = Color.White;
            public string StateWord, Verb, Verb2;
            public bool Disabled;               // can't be used from this seat: dimmed, prompt greyed
            public int Tag;

            internal Art.Entry Tile, NameArt, GenreArt;
            internal bool Resolved;
            internal Art.Entry IconArt;
            internal string IconKey;
        }

        /// <summary>A row of the list Square opens (every door, window or seat).</summary>
        internal sealed class Row
        {
            public string Label, State;
            public bool Disabled;
            public int Index;                   // the door, window or seat it is
        }

        /// <summary>An action prompt: its verb and the button, as a pad glyph token and a keyboard one.</summary>
        internal struct Prompt
        {
            public string Label, Pad, Key;
            public bool Disabled;

            public Prompt(string label, string pad, string key, bool disabled = false)
            {
                Label = label; Pad = pad; Key = key; Disabled = disabled;
            }
        }

        private sealed class TileAnim
        {
            public bool Active;
            public float FromScale, FromMix;
            public long Start = long.MinValue;
        }

        // style.css at Config.Hud's values, with the single-player look's sizes
        private const float Top = 32f, Icon = 103f, Spacing = 118f, CarouselW = Spacing * 5f, SideGap = 37f;
        private const float InfoTop = Top + Icon, InfoW = LineW * 3.4f;
        private const float LineY = 20f, LineW = 189f, LineH = 4.8f;
        private const float StationY = 34.7f, TitleY = 70.6f, ArtistY = 97.2f;
        private const float StationPx = 25.3f, TitlePx = 20.6f, ArtistPx = 20.6f;
        private const float LineHeight = 1.05f, LetterSpacing = 0.01f;
        private const float ActiveScale = 1.03f, OutlineW = 2.5f, SideOpacity = 0.9f;
        private const int FadeMs = 160, FlashMs = 1400, IndicatorMs = 140;
        private static readonly Color Ink = Color.FromArgb(255, 192, 194, 200);         // the reference's text, line and outline
        private static readonly Color MuteColor = Color.FromArgb(255, 255, 255, 255);   // muteColor 255,255,255
        private static readonly Color MutedColor = Color.FromArgb(255, 255, 59, 48);    // mutedColor 255,59,48
        private static readonly Color Dimmed = Color.FromArgb(255, 120, 120, 120);      // grayscale(1) brightness(.62) of Ink

        // GTA VI's look (see above)
        private const float ViMid = 88.4f, ViTile = 108f, ViPitch = 124f, ViClip = 306f;
        private const float ViFrame = 116f, ViFrameW = 3.5f, ViArrowX = 320f;
        private const float ViBarY = 179f, ViBarW = 202f, ViBarH = 6f, ViNubMin = 12f, ViBumperX = 134f, ViBumperH = 21.5f;
        private const float ViNameCap = 207.1f, ViLine2Cap = 244.5f, ViLine3Cap = 273.2f;
        private const float ViNamePx = 31.5f, ViLinePx = 25.3f, ViTextW = 617f;
        private const float ViColRight = 395f, ViColTrackX = 360f, ViColPitch = 41.8f, ViColTrackW = 3.5f;
        private const float ViCatOnPx = 24.5f, ViCatOffPx = 20.8f, ViSpacing = 0.09f;
        private const float ViDot = 14f, ViMarker = 28f, ViIcon = 64f;
        private const float ViPromptX = 340f, ViPromptGlyph = 28f, ViPromptGap = 13f, ViPromptPx = 25.3f, ViPromptPitch = 45f;
        private const float ViOffAlpha = 0.4f, ViDisabled = 0.45f, ViListDim = 0.3f;
        private const int ViOpenDelay = 170, ViFadeIn = 70, ViFadeOut = 60, ViCatGap = 100, ViCatFade = 300, ViDimMs = 150, ViPressMs = 90;
        // the list (GTA VI's track list): under the text, rows 480 x 64 in a 532 wide panel
        private const float SubTop = 292f, SubW = 532f, SubPadL = 20f, SubPadT = 16f, SubRowW = 480f, SubRowH = 64f, SubPx = 24f;
        private const int SubShown = 4;
        private static readonly Color ViWhite = Color.FromArgb(250, 250, 247);
        private static readonly Color ViGrey = Color.FromArgb(205, 205, 205);
        private static readonly Color ViFrameColor = Color.FromArgb(235, 235, 235);
        private static readonly Color ViSlate = Color.FromArgb(191, 28, 27, 36);       // (28,27,36) at 75 %
        private static readonly Color ViTrack = Color.FromArgb(51, 255, 255, 255);     // white at 20 %
        private static readonly Color ViNub = Color.FromArgb(237, 237, 237);
        private static readonly Color ViEdge = Color.FromArgb(90, 16, 16, 20);
        private static readonly Color ViColTrack = Color.FromArgb(140, 220, 220, 220); // light at 55 %
        private static readonly Color ViArrowColor = Color.FromArgb(225, 225, 225);
        private static readonly Color SubPanel = Color.FromArgb(215, 14, 14, 18);
        private static readonly Color SubFocus = Color.FromArgb(235, 235, 235, 235);
        private static readonly Color SubInk = Color.FromArgb(24, 24, 28);
        private static readonly string[] Cats3 = { "VEHICLE", "RADIO", "ON DEMAND" }, Cats2 = { "RADIO", "ON DEMAND" };
        private const string IconTxd = "vix_vehctl";

        private readonly int _slideMs;
        private readonly bool _muteDim, _sideIcons, _genreLine, _gta6;
        // [Radio] SteadyFastScroll: a step in the middle of a slide goes on from where that slide was heading
        public bool SteadyFastScroll = true;

        private List<Item> _list = new List<Item>();
        private readonly List<TileAnim> _tiles = new List<TileAnim>();
        private int _index;
        private bool _muted, _isOpen, _visible, _onDemand;
        private long _flashUntil = -1;
        private string _title, _artist;   // upper case, as #title / #artist set them

        private float _opFrom, _opTo;
        private long _opStart = long.MinValue;
        private int _opDelay;
        private float _dispFrom, _dispTo;
        private long _dispStart = long.MinValue;
        private bool _placed;
        private float _redFrom, _redTo;
        private long _redStart = long.MinValue;

        // GTA VI's look: the category, the strip's place (unwrapped), the off look, the prompts, the list
        private View _view = View.Radio;
        private bool _vehicleRow, _locked, _viewChanged, _pad;
        private long _viewAt = long.MinValue;
        private float _posFrom, _posTo, _nubFrom, _nubTo;
        private long _posStart = long.MinValue, _nubStart = long.MinValue;
        private bool _off;
        private float _dimFrom = 1f, _dimTo = 1f;
        private long _dimStart = long.MinValue;
        private readonly Prompt[] _prompts = new Prompt[2];
        private int _promptCount, _pressedRow;
        private long _pressedAt = long.MinValue;
        private bool _subOpen;
        private List<Row> _subRows = new List<Row>();
        private int _subIndex;
        // the VEHICLE tab's own pictures (vix_vehctl): drawn once the dictionary is in
        private bool _iconsOk, _iconsWarned, _drawWarned;
        private long _iconsAskedAt;

        public RadioHud(int slideMs, bool muteDim, bool sideIcons, bool genreLine, bool gta6)
        {
            _slideMs = Math.Max(1, slideMs);
            _muteDim = muteDim;
            _sideIcons = sideIcons;
            _genreLine = genreLine;
            _gta6 = gta6;
        }

        /// <summary>Whether anything is on screen (open, flashing or fading).</summary>
        public bool Showing => _visible || Opacity(RealTime.Ms) > 0.001f;

        /// <summary>Up for a flash (MuteKey), not with the wheel open.</summary>
        public bool Flashing => _flashUntil > 0 && !_isOpen;

        // ---- messages (app.js 'state' and 'flash') ------------------------------

        public void State(List<Item> list, int index, bool muted, bool open)
        {
            if (_gta6) { ViState(list, index, muted, open); return; }
            long now = RealTime.Ms;
            if (list != null)
            {
                // buildTrack: new tiles, so they start in their end state.
                _list = list;
                _tiles.Clear();
                for (int i = 0; i < list.Count; i++)
                {
                    bool active = i == index;
                    _tiles.Add(new TileAnim { Active = active, FromScale = ScaleOf(active), FromMix = active ? 1f : 0f });
                }
            }

            // render(): the track keeps its element, so its transform slides.
            if (!_placed)
            {
                _dispFrom = _dispTo = index;
                _placed = true;
            }
            else if (Math.Abs(_dispTo - index) > 0.0001f)
            {
                _dispFrom = Disp(now);
                _dispTo = index;
                _dispStart = now;
            }
            _index = index;

            for (int i = 0; i < _tiles.Count; i++)
            {
                bool active = i == index;
                TileAnim t = _tiles[i];
                if (t.Active == active) continue;
                Value(t, now, out float sc, out float mix);
                t.FromScale = sc; t.FromMix = mix;
                t.Active = active;
                t.Start = now;
            }

            SetMuted(muted, now);
            _isOpen = open;
            _flashUntil = -1;
            SetVisible(open, now);
        }

        /// <summary>#radio.od-on: the left icon's switch thrown to ON DEMAND.</summary>
        public void SetOnDemand(bool on) => _onDemand = on;

        /// <summary>action 'flash': the HUD up for 1400ms to show the mute state.</summary>
        public void Flash(bool muted)
        {
            long now = RealTime.Ms;
            SetMuted(muted, now);
            SetVisible(true, now);
            _flashUntil = now + FlashMs;
        }

        /// <summary>
        /// The song on the highlighted station (#title / #artist), or nulls when
        /// none is known: then the genre stands in on the artist line.
        /// </summary>
        public void NowPlaying(string title, string artist)
        {
            _title = string.IsNullOrEmpty(title) ? null : title.ToUpperInvariant();
            _artist = _title == null || string.IsNullOrEmpty(artist) ? null : artist.ToUpperInvariant();
        }

        private void SetMuted(bool muted, long now)
        {
            if (muted == _muted) return;
            _redFrom = Red(now);
            _redTo = muted ? 1f : 0f;
            _redStart = now;
            _muted = muted;
        }

        private void SetVisible(bool visible, long now)
        {
            if (visible == _visible) return;
            _opFrom = Opacity(now);
            _opTo = visible ? 1f : 0f;
            _opStart = now;
            // GTA VI: the blur first, the menu 170 ms after it (a flash comes up at once)
            _opDelay = _gta6 && visible && _isOpen ? ViOpenDelay : 0;
            _visible = visible;
        }

        // ---- GTA VI's look: what the wheel tells it ------------------------------------

        /// <summary>The category in use; whether the VEHICLE row is there; locked: a passenger, VEHICLE only.</summary>
        public void SetView(View view, bool vehicleRow, bool locked)
        {
            if (view != _view)
            {
                _view = view;
                _viewChanged = true;
                // the strip clears and fades back in; not when the menu is only coming up
                _viewAt = _visible ? RealTime.Ms : long.MinValue;
                _dimStart = long.MinValue;
                _dimFrom = _dimTo = _off ? ViOffAlpha : 1f;
            }
            _vehicleRow = vehicleRow;
            _locked = locked;
        }

        /// <summary>The list's power is off (radio off or muted, nothing of yours playing): tiles at 40 %, OFF under the name.</summary>
        public void SetOff(bool off)
        {
            if (off == _off) return;
            long now = RealTime.Ms;
            _dimFrom = _viewChanged || !_visible ? (off ? ViOffAlpha : 1f) : Dim(now);
            _dimTo = off ? ViOffAlpha : 1f;
            _dimStart = _viewChanged || !_visible ? long.MinValue : now;
            _off = off;
        }

        public void SetPad(bool pad) => _pad = pad;

        public void SetPrompts(int count, Prompt a, Prompt b)
        {
            _promptCount = Math.Max(0, Math.Min(2, count));
            _prompts[0] = a;
            _prompts[1] = b;
        }

        /// <summary>A prompt's button greys for a moment when used, as GTA VI's Cross does.</summary>
        public void Pressed(int row)
        {
            _pressedRow = row;
            _pressedAt = RealTime.Ms;
        }

        public void SetList(bool open, List<Row> rows, int index)
        {
            _subOpen = open && rows != null && rows.Count > 0;
            if (rows != null) _subRows = rows;
            _subIndex = index;
        }

        private void ViState(List<Item> list, int index, bool muted, bool open)
        {
            long now = RealTime.Ms;
            bool place = !_placed;
            if (list != null)
            {
                if (_viewChanged || list.Count != _list.Count) place = true;
                _list = list;
                _viewChanged = false;
            }
            int n = _list.Count;
            if (place || n == 0)
            {
                _posFrom = _posTo = _nubFrom = _nubTo = index;
                _posStart = _nubStart = long.MinValue;
                _placed = true;
            }
            else if (index != _index)
            {
                // the shorter way round: the strip wraps
                int d = index - _index;
                if (n > 1)
                {
                    if (d > n / 2) d -= n;
                    else if (d < -(n / 2)) d += n;
                }
                bool sliding = _posStart != long.MinValue && now - _posStart < _slideMs;
                float from = sliding ? Pos(now) : _index;
                _posFrom = from;
                // fast steps: one station on from the slide's own end, so the strip settles centred on the station
                // (from the half-way spot it stopped off centre and snapped on the next step)
                _posTo = (sliding && SteadyFastScroll ? _posTo : from) + d;
                _posStart = now;
                _nubFrom = Nub(now);
                _nubTo = index;
                _nubStart = now;
            }
            _index = index;
            SetMuted(muted, now);
            _isOpen = open;
            _flashUntil = -1;
            SetVisible(open, now);
        }

        // ---- the transitions -------------------------------------------------------

        private static float ScaleOf(bool active) => active ? ActiveScale : 1f;

        private static float Progress(long now, long start, int ms) =>
            start == long.MinValue ? 1f : Num.Clamp01((now - start) / (float)ms);

        private static float Slide(float p) => Num.Bezier(0.22f, 0.61f, 0.36f, 1f, p);

        private float Disp(long now) => Num.Lerp(_dispFrom, _dispTo, Slide(Progress(now, _dispStart, _slideMs)));

        private float Opacity(long now)
        {
            if (!_gta6) return Num.Lerp(_opFrom, _opTo, Num.Ease(Progress(now, _opStart, FadeMs)));
            if (_opStart == long.MinValue) return _opTo;
            long start = _opStart + _opDelay;
            if (now < start) return _opFrom;
            return Num.Lerp(_opFrom, _opTo, Num.EaseOut(Progress(now, start, _opTo > _opFrom ? ViFadeIn : ViFadeOut)));
        }

        private float Red(long now) => Num.Lerp(_redFrom, _redTo, Num.Ease(Progress(now, _redStart, IndicatorMs)));

        private void Value(TileAnim t, long now, out float scale, out float mix)
        {
            float p = Progress(now, t.Start, _slideMs);
            mix = Num.Lerp(t.FromMix, t.Active ? 1f : 0f, Num.Ease(p));
            scale = Num.Lerp(t.FromScale, ScaleOf(t.Active), Slide(p));
        }

        private float Pos(long now) => Num.Lerp(_posFrom, _posTo, Num.EaseInOut(Progress(now, _posStart, _slideMs)));

        private float Nub(long now) => Num.Lerp(_nubFrom, _nubTo, Num.EaseInOut(Progress(now, _nubStart, _slideMs)));

        private float Dim(long now) => Num.Lerp(_dimFrom, _dimTo, Num.EaseOut(Progress(now, _dimStart, ViDimMs)));

        // A change of category: the strip gone for 100 ms, then 300 ms back in (ease out).
        private float StripAlpha(long now)
        {
            if (_viewAt == long.MinValue) return 1f;
            long t = now - _viewAt;
            if (t < ViCatGap) return 0f;
            if (t >= ViCatGap + ViCatFade) { _viewAt = long.MinValue; return 1f; }
            return Num.EaseOut((t - ViCatGap) / (float)ViCatFade);
        }

        // ---- drawing -----------------------------------------------------------------

        public void Draw()
        {
            long now = RealTime.Ms;
            if (_flashUntil > 0 && now >= _flashUntil)
            {
                _flashUntil = -1;
                if (!_isOpen) SetVisible(false, now);
            }
            float alpha = Opacity(now);
            if (alpha <= 0.001f) return;
            if (!_gta6) { DrawClassic(now, alpha); return; }
            try { DrawVi(now, alpha); }
            catch (Exception ex)
            {
                // logged once: the wheel's keys and slow motion carry on without it
                if (!_drawWarned) { _drawWarned = true; Log.Write("Radio", "drawing GTA VI's radio menu: " + ex); }
            }
        }

        private void DrawClassic(long now, float alpha)
        {
            bool dim = _muted && _muteDim;
            Color ink = dim ? Dimmed : Ink;
            float cx = Canvas.W * 0.5f;
            float left = cx - CarouselW * 0.5f, right = cx + CarouselW * 0.5f;
            float mid = Top + Icon * 0.5f;

            // #icon-left: the radio / On Demand switch, knob where it is thrown.
            if (_sideIcons)
            {
                Art.Entry icon = Art.Get("radio_icon_left" + (_onDemand ? "_od" : "") + (dim ? "_muted" : ""));
                if (icon != null) Art.Draw(icon, left - SideGap - icon.BoxW, mid - icon.BoxH * 0.5f, Canvas.Alpha(Color.White, SideOpacity * alpha));
            }

            // the carousel
            float disp = Disp(now);
            for (int i = 0; i < _list.Count && i < _tiles.Count; i++)
            {
                float rel = i - disp;
                float far = Math.Abs(rel);
                if (far >= 3f) continue;
                float a = (far <= 2f ? 1f : 3f - far) * alpha;
                Item item = Resolve(_list[i]);
                float center = cx + rel * Spacing;
                Value(_tiles[i], now, out float scale, out float mix);
                Art.Entry tile = Pic(item.Tile, dim);
                if (tile != null) DrawScaled(tile, center, mid, scale, a);
                else TextTile(item.Label, center, mid, Icon * scale, a, dim);
                if (mix > 0.001f) Outline(center, mid, Icon * scale, Canvas.Alpha(ink, a * mix));
            }

            // #icon-right: the mute indicator, a white glyph used as a mask and filled.
            if (_sideIcons)
            {
                Art.Entry glyph = Art.Get(_muted ? "radio_icon_unmute" : "radio_icon_mute");
                if (glyph != null)
                {
                    float red = Red(now);
                    Color c = Color.FromArgb(255,
                        (int)Math.Round(Num.Lerp(MuteColor.R, MutedColor.R, red)),
                        (int)Math.Round(Num.Lerp(MuteColor.G, MutedColor.G, red)),
                        (int)Math.Round(Num.Lerp(MuteColor.B, MutedColor.B, red)));
                    Art.Draw(glyph, right + SideGap, mid - glyph.BoxH * 0.5f, Canvas.Alpha(c, (_muted ? 1f : SideOpacity) * alpha));
                }
            }

            // #info: the line, then the station, the song and the artist. The
            // pictures are white; drawn in the ink colour they come out grey.
            Color text = Canvas.Alpha(ink, alpha);
            Canvas.Rect(cx - LineW * 0.5f, InfoTop + LineY, LineW, LineH, text);
            Item station = _index >= 0 && _index < _list.Count ? Resolve(_list[_index]) : null;
            if (station == null) return;
            if (station.NameArt != null) Centred(station.NameArt, cx, InfoTop + StationY, text);
            else Line(station.Label, StationPx, cx, InfoTop + StationY, text);
            if (station.Off) return;   // a highlighted RADIO OFF tile blanks the rest
            if (station.Empty) { Line(station.Genre, ArtistPx, cx, InfoTop + TitleY, text); return; }
            if (_title != null)
            {
                Line(_title, TitlePx, cx, InfoTop + TitleY, text);
                Line(_artist, ArtistPx, cx, InfoTop + ArtistY, text);
            }
            else if (_genreLine)
            {
                if (station.GenreArt != null) Centred(station.GenreArt, cx, InfoTop + ArtistY, text);
                else Line(station.Genre, ArtistPx, cx, InfoTop + ArtistY, text);
            }
        }

        // One #station / #title / #artist line in TextKit's Anton (drawn from a
        // texture dictionary, so on Enhanced too), centred, cut with an ellipsis at
        // #info's width. top is the CSS line box's (line-height 1.05); TextKit
        // takes the top of a line-height 1 box, centred in it.
        private static void Line(string s, float px, float cx, float top, Color color)
        {
            if (string.IsNullOrEmpty(s)) return;
            TextKit.Draw(s.ToUpperInvariant(), TextFace.Radio, px, cx, top + (LineHeight - 1f) * px * 0.5f, color,
                TextAlign.Center, false, LetterSpacing, InfoW);
        }

        private static Art.Entry Pic(Art.Entry e, bool dim) => dim ? RadioImages.Muted(e) : e;

        private static void Centred(Art.Entry e, float cx, float top, Color color)
        {
            if (e != null) Art.Draw(e, cx - e.BoxW * 0.5f, top, color);
        }

        // Scaled about the tile's centre, as transform: scale() does.
        private static void DrawScaled(Art.Entry e, float centerX, float centerY, float scale, float alpha)
        {
            if (alpha <= 0.001f) return;
            Art.Draw(e, centerX - e.BoxW * scale * 0.5f, centerY - e.BoxH * scale * 0.5f, Canvas.Alpha(Color.White, alpha), scale);
        }

        // A tile with the station's name on it, for one with no logo (your own
        // music's, or one vi_radio's table lacks), as app.js's fallbackNode sets
        // it: the box colour, Anton 15px upper case, line-height 1.1,
        // letter-spacing .02em, centred, 8% padding either side, words wrapped.
        // Drawn live (TextKit's Anton), so on Enhanced too.
        private static void TextTile(string label, float cx, float cy, float size, float alpha, bool dim)
        {
            if (alpha <= 0.001f) return;
            Canvas.Rect(cx - size * 0.5f, cy - size * 0.5f, size, size, Color.FromArgb((int)(170f * alpha), 0, 0, 0));
            if (string.IsNullOrEmpty(label)) return;
            float k = size / Icon, px = 15f * k, width = size * 0.84f, lh = px * 1.1f;
            var lines = new List<string>();
            string line = "";
            foreach (string word in label.ToUpperInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string attempt = line.Length == 0 ? word : line + " " + word;
                if (line.Length == 0 || TextKit.Measure(attempt, TextFace.Radio, px, 0.02f) <= width) line = attempt;
                else { lines.Add(line); line = word; }
            }
            if (line.Length > 0) lines.Add(line);
            if (lines.Count > 4) lines.RemoveRange(4, lines.Count - 4);
            Color c = Color.FromArgb((int)(255f * alpha), dim ? Color.FromArgb(158, 158, 158) : Color.White);
            float top = cy - lines.Count * lh * 0.5f;
            for (int i = 0; i < lines.Count; i++)
                TextKit.Draw(lines[i], TextFace.Radio, px, cx, top + i * lh + (lh - px) * 0.5f, c, TextAlign.Center, false, 0.02f, width);
        }

        // The highlighted tile's outline, just outside it.
        private static void Outline(float centerX, float centerY, float size, Color color)
        {
            float x = centerX - size * 0.5f, y = centerY - size * 0.5f, t = OutlineW;
            Canvas.Rect(x - t, y - t, size + t * 2f, t, color);
            Canvas.Rect(x - t, y + size, size + t * 2f, t, color);
            Canvas.Rect(x - t, y, t, size, color);
            Canvas.Rect(x + size, y, t, size, color);
        }

        // The pictures for an entry: the rendered ones, or made here for a
        // station vi_radio has no art for.
        private static Item Resolve(Item it)
        {
            if (it.Resolved) return it;
            it.Resolved = true;
            if (it.Key != null)
            {
                it.Tile = Art.Get("radio_tile_" + it.Key);
                it.NameArt = Art.Get("radio_name_" + it.Key);
            }
            // no logo: Draw sets the label on a tile (TextTile), as app.js's fallbackNode
            // no rendered name or genre: Draw sets the label in TextKit's Anton
            if (!string.IsNullOrEmpty(it.Genre) && it.GenreKey != null) it.GenreArt = Art.Get("radio_genre_" + it.GenreKey);
            return it;
        }

        // ---- GTA VI's look ----------------------------------------------------------------

        private void DrawVi(long now, float alpha)
        {
            float cx = Canvas.W * 0.5f;
            bool pieces = IconsReady(now);
            if (_sideIcons) DrawColumn(cx, alpha, pieces);
            float strip = StripAlpha(now) * alpha * (_subOpen ? ViListDim : 1f);
            if (strip > 0.001f) DrawStrip(now, cx, strip, pieces);
            DrawScrollRow(now, cx, alpha * (_subOpen ? ViListDim : 1f));
            if (_sideIcons) DrawPrompts(now, cx, alpha);
            DrawLines(cx, alpha);
            if (_subOpen) DrawList(cx, alpha);
        }

        // vix_vehctl (the VEHICLE icons, the dots, the arrows): listed and loaded. Until then
        // (or for good, with the dictionary not packed yet) text and plain shapes stand in.
        private bool IconsReady(long now)
        {
            if (_iconsOk) return true;
            if (Art.Get("vehctl_headlights_auto") == null)
            {
                if (!_iconsWarned)
                {
                    _iconsWarned = true;
                    Log.Write("Radio", "no vehctl_ pictures in Art\\manifest_vehctl.txt: the VEHICLE tiles show their names");
                }
                return false;
            }
            if (Canvas.GameDictReady(IconTxd)) return _iconsOk = true;
            if (_iconsAskedAt == 0) _iconsAskedAt = now;
            else if (!_iconsWarned && now - _iconsAskedAt > 3000)
            {
                _iconsWarned = true;
                Log.Write("Radio", IconTxd + " has not loaded (not in the vihudfonts pack yet?): the VEHICLE tiles show their names until it does");
            }
            return false;
        }

        // y for TextKit to put the display face's capitals' tops at capTop.
        private static float CapY(float capTop, float px) =>
            capTop - (TextKit.Baseline(TextFace.Display, px) - TextKit.CapHeight(TextFace.Display, px));

        private static float Cap(float px) => TextKit.CapHeight(TextFace.Display, px);

        // One line in the display face, upper case, with its dark edge.
        private static void ViText(string s, float px, float x, float capTop, Color c, TextAlign align,
            float spacing = 0f, float maxW = 0f, bool edge = true)
        {
            if (string.IsNullOrEmpty(s) || c.A == 0) return;
            TextKit.Draw(s.ToUpperInvariant(), TextFace.Display, px, x, CapY(capTop, px), c, align, edge, spacing, maxW);
        }

        // A button (Glyphs) h tall, its left edge at x, centred on cy; its width, 0 when it has none.
        private float Button(Prompt p, float x, float cy, float h, Color c)
        {
            Art.Entry g = _pad && p.Pad != null ? Glyphs.ForToken(p.Pad, "pad") : p.Key != null ? Glyphs.ForToken(p.Key, "kbm") : null;
            if (g == null || g.BoxH <= 0f) return 0f;
            float k = h / g.BoxH;
            Art.Draw(g, x, cy - h * 0.5f, c, k);
            return g.BoxW * k;
        }

        private static void Centre(Art.Entry e, float cx, float cy, float w, float h, Color c) =>
            Canvas.Image(e.Path, cx - w * 0.5f, cy - h * 0.5f, w, h, c);

        // A round dot from rects, where the dot picture isn't there.
        private static void Disc(float cx, float cy, float d, Color c)
        {
            Canvas.Rect(cx - d * 0.5f, cy - d * 0.3f, d, d * 0.6f, c);
            Canvas.Rect(cx - d * 0.3f, cy - d * 0.5f, d * 0.6f, d * 0.2f, c);
            Canvas.Rect(cx - d * 0.3f, cy + d * 0.3f, d * 0.6f, d * 0.2f, c);
        }

        // VEHICLE / RADIO / ON DEMAND, the track, the dots and the stick on the row in use.
        private void DrawColumn(float cx, float alpha, bool pieces)
        {
            string[] names = _vehicleRow ? Cats3 : Cats2;
            int n = names.Length;
            int active = _vehicleRow ? (int)_view : (int)_view - 1;
            float right = cx - ViColRight, tx = cx - ViColTrackX;
            float y0 = ViMid - (n - 1) * 0.5f * ViColPitch;
            Canvas.Rect(tx - ViColTrackW * 0.5f, y0, ViColTrackW, (n - 1) * ViColPitch, Canvas.Alpha(ViColTrack, alpha));
            for (int i = 0; i < n; i++)
            {
                float y = y0 + i * ViColPitch;
                bool on = i == active;
                float a = alpha * (_locked && !on ? ViDisabled : 1f);
                if (on)
                {
                    // the right stick (up / down) on a pad; up / down on a keyboard
                    Art.Entry g = _pad ? Glyphs.ForToken("RS_Y", "pad") : pieces ? Art.Get("vehctl_catkey") : null;
                    if (g != null && g.BoxH > 0f)
                    {
                        float k = ViMarker / g.BoxH;
                        Art.Draw(g, tx - g.BoxW * k * 0.5f, y - ViMarker * 0.5f, Canvas.Alpha(Color.White, a), k);
                    }
                    else Disc(tx, y, ViMarker * 0.85f, Canvas.Alpha(Color.White, a));
                }
                else
                {
                    Art.Entry dot = pieces ? Art.Get("vehctl_dot") : null;
                    if (dot != null) Centre(dot, tx, y, dot.W, dot.H, Canvas.Alpha(Color.White, a));
                    else Disc(tx, y, ViDot * 0.8f, Canvas.Alpha(ViFrameColor, a));
                }
                float px = on ? ViCatOnPx : ViCatOffPx;
                // letter-spacing follows the last letter too: set it in by one so the ink ends at the edge
                ViText(names[i], px, right + ViSpacing * px, y - Cap(px) * 0.5f, Canvas.Alpha(ViWhite, a), TextAlign.Right, ViSpacing);
            }
        }

        // The tiles on their slate, clipped to five slots, the frame on the middle one, and the arrows.
        private void DrawStrip(long now, float cx, float alpha, bool pieces)
        {
            int n = _list.Count;
            float left = cx - ViClip, right = cx + ViClip, top = ViMid - ViTile * 0.5f;
            if (n > 0)
            {
                float pos = Pos(now);
                float dim = _view == View.Vehicle ? 1f : Dim(now);
                float half = n * 0.5f;
                for (int k = 0; k < n; k++)
                {
                    // each tile once, at its shorter way round from the frame
                    float rel = k - pos;
                    rel -= n * (float)Math.Floor((rel + half) / n);
                    float x0 = cx + rel * ViPitch - ViTile * 0.5f;
                    float c0 = Math.Max(x0, left), c1 = Math.Min(x0 + ViTile, right);
                    if (c1 - c0 < 0.5f) continue;
                    Item item = _list[k];
                    Canvas.Rect(c0, top, c1 - c0, ViTile, Canvas.Alpha(ViSlate, alpha));
                    if (_view == View.Vehicle) VehicleTile(item, x0, top, c0, c1, alpha, pieces);
                    else StationTile(Resolve(item), x0, top, c0, c1, alpha * dim);
                }
                // the frame, fixed on the middle slot
                float f = ViFrame, t = ViFrameW, fx = cx - f * 0.5f, fy = ViMid - f * 0.5f;
                Color fc = Canvas.Alpha(ViFrameColor, alpha);
                Canvas.Rect(fx, fy, f, t, fc);
                Canvas.Rect(fx, fy + f - t, f, t, fc);
                Canvas.Rect(fx, fy + t, t, f - t * 2f, fc);
                Canvas.Rect(fx + f - t, fy + t, t, f - t * 2f, fc);
            }
            Arrow(cx - ViArrowX, false, alpha, pieces);
            Arrow(cx + ViArrowX, true, alpha, pieces);
        }

        private static void Arrow(float x, bool next, float alpha, bool pieces)
        {
            Color c = Canvas.Alpha(ViArrowColor, alpha);
            Art.Entry e = pieces ? Art.Get(next ? "vehctl_arrow_r" : "vehctl_arrow_l") : null;
            if (e != null) Centre(e, x, ViMid, e.W, e.H, c);
            else ViText(next ? ">" : "<", 22f, x, ViMid - Cap(22f) * 0.5f, c, TextAlign.Center, 0f, 0f, false);
        }

        // A station's logo filling the tile (the 103 box of its 112 picture, at 108), cut at the strip's edges.
        private static void StationTile(Item item, float x0, float top, float c0, float c1, float alpha)
        {
            if (alpha <= 0.001f) return;
            if (item.Tile != null) ClipPicture(item.Tile, x0, top, ViTile, c0, c1, Canvas.Alpha(Color.White, alpha));
            else ViTextTile(item.Label, x0, top, c0, c1, Canvas.Alpha(Color.White, alpha));
        }

        // A VEHICLE tile: its line icon in the middle, tinted for its state, 40 % when it can't be used.
        private void VehicleTile(Item item, float x0, float top, float c0, float c1, float alpha, bool pieces)
        {
            float a = alpha * (item.Disabled ? ViOffAlpha : 1f);
            if (item.IconKey != item.Icon)
            {
                item.IconKey = item.Icon;
                item.IconArt = Art.Get(item.Icon);
            }
            Color c = Canvas.Alpha(item.IconColor, a);
            if (pieces && item.IconArt != null)
            {
                float s = ViIcon, ix = x0 + (ViTile - s) * 0.5f;
                float i0 = Math.Max(c0, ix), i1 = Math.Min(c1, ix + s);
                if (i1 - i0 > 0.5f) ClipPicture(item.IconArt, ix, top + (ViTile - s) * 0.5f, s, i0, i1, c);
            }
            else ViTextTile(item.Label, x0, top, c0, c1, c);
        }

        // A picture's layout box drawn size x size at (x0, y0), only between c0 and c1. A packed picture is cut
        // with its UVs; one only on disk can't be, so it is left out until it is whole.
        private static void ClipPicture(Art.Entry e, float x0, float y0, float size, float c0, float c1, Color color)
        {
            if (e.BoxW <= 0f || e.BoxH <= 0f || e.W <= 0f || e.H <= 0f) return;
            if (Art.Native(e.Path, out _, out _))
            {
                float f0 = (c0 - x0) / size, f1 = (c1 - x0) / size;
                Canvas.ImagePart(e.Path, c0, y0, c1 - c0, size,
                    (e.BoxX + f0 * e.BoxW) / e.W, e.BoxY / e.H, (e.BoxX + f1 * e.BoxW) / e.W, (e.BoxY + e.BoxH) / e.H, color);
                return;
            }
            if (c0 > x0 + 0.5f || c1 < x0 + size - 0.5f) return;
            Art.Draw(e, x0, y0, color, size / e.BoxW);
        }

        // A tile's name on it, for a station with no logo, your own music, or a VEHICLE tile
        // without its icon: the display face, words wrapped, only once the tile is whole.
        private static void ViTextTile(string label, float x0, float top, float c0, float c1, Color color)
        {
            if (string.IsNullOrEmpty(label) || color.A == 0 || c0 > x0 + 1f || c1 < x0 + ViTile - 1f) return;
            const float px = 19f;
            float width = ViTile * 0.84f, lh = px * 1.05f;
            var lines = new List<string>();
            string line = "";
            foreach (string word in label.ToUpperInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string attempt = line.Length == 0 ? word : line + " " + word;
                if (line.Length == 0 || TextKit.Measure(attempt, TextFace.Display, px, 0.02f) <= width) line = attempt;
                else { lines.Add(line); line = word; }
            }
            if (line.Length > 0) lines.Add(line);
            if (lines.Count > 4) lines.RemoveRange(4, lines.Count - 4);
            float cx = x0 + ViTile * 0.5f, cap = Cap(px);
            float first = top + ViTile * 0.5f - ((lines.Count - 1) * lh + cap) * 0.5f;
            for (int i = 0; i < lines.Count; i++)
                ViText(lines[i], px, cx, first + i * lh, color, TextAlign.Center, 0.02f, width, false);
        }

        // L1, the scrollbar (a nub as wide as the track over the count), R1.
        private void DrawScrollRow(long now, float cx, float alpha)
        {
            int n = _list.Count;
            if (n == 0) return;
            Color white = Canvas.Alpha(Color.White, alpha);
            var lb = new Prompt(null, "LB", "LEFT");
            var rb = new Prompt(null, "RB", "RIGHT");
            float wl = ButtonWidth(lb, ViBumperH), wr = ButtonWidth(rb, ViBumperH);
            Button(lb, cx - ViBumperX - wl * 0.5f, ViBarY, ViBumperH, white);
            Button(rb, cx + ViBumperX - wr * 0.5f, ViBarY, ViBumperH, white);
            float x = cx - ViBarW * 0.5f, y = ViBarY - ViBarH * 0.5f;
            Color edge = Canvas.Alpha(ViEdge, alpha);
            Canvas.Rect(x - 1.5f, y - 1.5f, ViBarW + 3f, 1.5f, edge);
            Canvas.Rect(x - 1.5f, y + ViBarH, ViBarW + 3f, 1.5f, edge);
            Canvas.Rect(x - 1.5f, y, 1.5f, ViBarH, edge);
            Canvas.Rect(x + ViBarW, y, 1.5f, ViBarH, edge);
            Canvas.Rect(x, y, ViBarW, ViBarH, Canvas.Alpha(ViTrack, alpha));
            float w = Math.Min(ViBarW, Math.Max(ViNubMin, ViBarW / n));
            float p = n > 1 ? Num.Clamp01(Nub(now) / (n - 1)) : 0f;
            Canvas.Rect(x + p * (ViBarW - w), y, w, ViBarH, Canvas.Alpha(ViNub, alpha));
        }

        private float ButtonWidth(Prompt p, float h)
        {
            Art.Entry g = _pad && p.Pad != null ? Glyphs.ForToken(p.Pad, "pad") : p.Key != null ? Glyphs.ForToken(p.Key, "kbm") : null;
            return g == null || g.BoxH <= 0f ? 0f : g.BoxW * h / g.BoxH;
        }

        // Cross and its verb, and a second row (Square) when there is one, centred on the tiles' line.
        private void DrawPrompts(long now, float cx, float alpha)
        {
            int count = _promptCount;
            if (count == 0) return;
            float y0 = count == 1 ? ViMid : ViMid - ViPromptPitch * 0.5f;
            float cap = Cap(ViPromptPx);
            for (int i = 0; i < count; i++)
            {
                Prompt p = _prompts[i];
                if (string.IsNullOrEmpty(p.Label)) continue;
                float cy = y0 + i * ViPromptPitch;
                float a = alpha * (p.Disabled ? ViDisabled : 1f);
                bool pressed = i == _pressedRow && _pressedAt != long.MinValue && now - _pressedAt < ViPressMs;
                Color gc = pressed ? Color.FromArgb(150, 150, 150) : Color.White;
                float w = Button(p, cx + ViPromptX, cy, ViPromptGlyph, Canvas.Alpha(gc, a));
                float lx = cx + ViPromptX + (w > 0f ? w + ViPromptGap : 0f);
                ViText(p.Label, ViPromptPx, lx, cy - cap * 0.5f, Canvas.Alpha(ViWhite, a), TextAlign.Left, ViSpacing);
            }
        }

        // The name, then the song (or the state) and the artist: one copy of each, nothing else.
        private void DrawLines(float cx, float alpha)
        {
            Item it = _index >= 0 && _index < _list.Count ? _list[_index] : null;
            if (it == null) return;
            string l2 = null, l3 = null;
            bool grey = true;
            if (_view == View.Vehicle) l2 = it.StateWord;
            else if (it.Empty) l2 = it.Genre;
            else if (_off) l2 = "OFF";
            else if (_title != null) { l2 = _title; l3 = _artist; grey = false; }
            else if (_view == View.Radio && _genreLine) l2 = it.Genre;
            Color white = Canvas.Alpha(ViWhite, alpha);
            ViText(it.Label, ViNamePx, cx, ViNameCap, white, TextAlign.Center, 0f, ViTextW);
            ViText(l2, ViLinePx, cx, ViLine2Cap, grey ? Canvas.Alpha(ViGrey, alpha) : white, TextAlign.Center, 0f, ViTextW);
            ViText(l3, ViLinePx, cx, ViLine3Cap, white, TextAlign.Center, 0f, ViTextW);
        }

        // Square's list: GTA VI's track list under the text, the row in focus light with dark text.
        private void DrawList(float cx, float alpha)
        {
            int n = _subRows.Count;
            if (n == 0) return;
            int shown = Math.Min(n, SubShown);
            int focus = Math.Max(0, Math.Min(_subIndex, n - 1));
            int first = Math.Max(0, Math.Min(focus - shown + 2, n - shown));
            if (focus < first) first = focus;
            float x = cx - SubW * 0.5f, h = SubPadT * 2f + shown * SubRowH;
            Canvas.Rect(x, SubTop, SubW, h, Canvas.Alpha(SubPanel, alpha));
            float rx = x + SubPadL, cap = Cap(SubPx);
            for (int i = 0; i < shown; i++)
            {
                int r = first + i;
                Row row = _subRows[r];
                float ry = SubTop + SubPadT + i * SubRowH;
                bool on = r == focus;
                float a = alpha * (row.Disabled ? ViDisabled : 1f);
                if (on) Canvas.Rect(rx, ry, SubRowW, SubRowH, Canvas.Alpha(SubFocus, alpha));
                else if (i < shown - 1)
                {
                    // the divider, fading out to the right
                    for (int s = 0; s < 4; s++)
                        Canvas.Rect(rx + s * SubRowW / 4f, ry + SubRowH - 1.5f, SubRowW / 4f, 1.5f, Canvas.Alpha(Color.White, alpha * (0.3f - s * 0.07f)));
                }
                Color ink = on ? Canvas.Alpha(SubInk, a) : Canvas.Alpha(ViWhite, a);
                Color state = on ? Canvas.Alpha(Color.FromArgb(90, 90, 96), a) : Canvas.Alpha(ViGrey, a);
                float ty = ry + SubRowH * 0.5f - cap * 0.5f;
                ViText(row.Label, SubPx, rx + 16f, ty, ink, TextAlign.Left, 0.04f, 300f, !on);
                ViText(row.State, SubPx, rx + SubRowW - 16f + 0.04f * SubPx, ty, state, TextAlign.Right, 0.04f, 0f, !on);
            }
            if (n > shown)
            {
                // more rows than fit: a scrollbar down the right
                float bx = rx + SubRowW + 8f, by = SubTop + SubPadT, bh = shown * SubRowH;
                Canvas.Rect(bx, by, 4f, bh, Canvas.Alpha(ViTrack, alpha));
                float nh = Math.Max(16f, bh * shown / n);
                Canvas.Rect(bx, by + (bh - nh) * first / (n - shown), 4f, nh, Canvas.Alpha(ViNub, alpha));
            }
        }
    }
}
