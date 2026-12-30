using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using GTA;
using GTA.Native;

namespace ViExtras
{

    public sealed class Switcher : Script
    {

        private const float Card = 90f, Gap = 0f, PairGap = 0f, FaceSize = 24f, HeartSize = 24f;
        private const float Border = 2f, GlyphH = 26f, GlyphGap = 39f;

        private const float Top = 1080f - 28f - Card, Right = 30f;
        private static readonly Color PickedBack = Color.FromArgb(235, 72, 72, 76), OtherBack = Color.FromArgb(235, 14, 14, 17);
        private static readonly Color SelectedBorder = Color.FromArgb(255, 240, 240, 240);
        private static readonly Color Edge = Color.FromArgb(255, 52, 56, 70);

        // the row, left to right, by ViSwitch's numbers: 0 Michael, 1 Franklin, 2 Trevor, 3 Lucia, 4 Jason
        private static readonly int[] Row = { 0, 1, 2, 4, 3 };
        private static readonly string[] Names = { "michael", "franklin", "trevor", "lucia", "jason" };
        private static readonly string[] HonorKeys = { "Michael", "Franklin", "Trevor", "Lucia", "Jason" };

        // The game's switch wheel portraits: allcharacters (512 x 256) in player_switch.ytd holds Franklin, Chop
        // (upside down), Michael and Trevor. A 140-pixel square of each round the head. Chop is an island of his own
        // (x 140-238, y 0-136, his legs reaching down to y 132 only from x 156 on); those pixels, 4 wider all round for
        // the texture filtering and DXT blocks, are never drawn, and the card's backdrop shows there instead. One
        // rectangle round all of him cut a notch out of Franklin's right shoulder (x 136-156 below y 128, the 2.8.2
        // screenshots), so he's two: his body, and his legs' corner.
        private const string WheelTxd = "player_switch", WheelTex = "allcharacters";
        private const float SheetW = 512f, SheetH = 256f;
        private static readonly RectangleF[] Crops =
        {
            new RectangleF(210f, 34f, 140f, 140f),   // Michael
            new RectangleF(30f, 26f, 140f, 140f),    // Franklin
            new RectangleF(357f, 29f, 140f, 140f),   // Trevor
        };
        private static readonly RectangleF[] Chop =
        {
            RectangleF.FromLTRB(136f, 0f, 243f, 128f),
            RectangleF.FromLTRB(152f, 128f, 243f, 141f),
        };

        /// <summary>True while this draws the wheel ([Switcher] Enabled): ViSwitch reads it to leave GTA6Hud's wheel shut.</summary>
        public static bool Drawing;

        private readonly bool _enabled, _honorOn, _hideFeed;
        // 3.0.5: [Switcher] Layout = Row (the default): every character the wheel can switch to, side by side in the row's
        // order (Michael, Franklin, Trevor, then Jason and Lucia when they're in the game), the picked one framed.
        // Pair = 3.0.3's two cards (who you play and who's picked). [Switcher] Align = Right (the default again since
        // beta 6, Gecko 12-05: "where it perfectly was in 2.8.2"): the bottom right corner; Centre = centred across the bottom.
        private readonly bool _rowLayout, _alignCentre;
        // Centred, the cards sit where GTA's subtitles do: while a subtitle shows (subtitles on in GTA's settings and a
        // message up), the row eases up SubtitleLift px, above the subtitle lines, and back down when it's gone.
        // [Switcher] SubtitleLift (0 = never lift).
        private readonly float _subtitleLift;
        private float _lift;
        private readonly int _honorDefault, _angelAt, _devilAt;
        private readonly int _rankProfessional, _rankAggressive, _rankPsycho;
        private FieldInfo _blend, _selected, _available, _currentF;
        private int _lookAt;
        // the honor faces, read as the wheel opens
        private readonly string[] _faces = new string[5];
        private bool _wasOpen;

        private const float TemperSize = 26f;          // the face fills 92 % of its picture: about 24 px, as GTA VI's (switch_4x.png)
        private const float ChangeCanvas = 144f / 128f;

        private const int ChangeDelayMs = 1000, OpenDelayMs = 300, FlashInMs = 500, FlashOutMs = 1000;
        private const int AnimFrame = 64, AnimCell = 68, AnimPerRow = 10;
        private readonly string _faceAnim;
        private readonly bool _profileFaces;

        private readonly bool _gtaViFaces;
        private readonly int _angelFaceAt;
        private readonly string[] _clip = new string[5];   // the clip card c plays: its kind, or "change_" + kind
        // The profile faces' dictionary is in memory (asked for from the start, so it's there before the cards open).
        // Until it is, and for good when it never comes, the cards show the honor faces: a manifest without its
        // dictionary drew no face at all (the 3.0 beta over a game that had the faces installed locally: the beta's
        // vihudfonts pack had no vix_temperament, the old Art\manifest_temperament.txt stayed, and every card's face
        // was blank).
        private const string TemperTxd = "vix_temperament";
        private bool _temperReady, _temperWarned;
        private int _temperAskAt, _temperAskedSince;
        private readonly string[] _kinds = new string[5];
        private readonly string[] _shown = new string[5];
        private readonly int[] _animAt = new int[5];
        private readonly bool[] _flash = new bool[5];
        private readonly int[] _flashAt = new int[5];      // when card c's flash starts (its change clip's start)
        private Dictionary<string, int[]> _anims;
        // 3.0.3, the criminal profile row on the pause menu's JASON & LUCIA page (GTA6Hud chain step 19): the player's
        // tier and face, set about once a second in GTA6Hud's ViProfileTier / ViProfileFace. [Switcher] ProfileRow.
        private readonly bool _profileRow;
        private FieldInfo _profTier, _profFace;
        private bool _profLooked;
        private int _profAt;

        public Switcher()
        {
            Paths.Init(this);
            _enabled = Config.Get("Switcher", "Enabled", true);
            _honorOn = Config.Get("Honor", "Enabled", true);
            _honorDefault = Config.Get("Honor", "DefaultHonor", 0);
            _angelAt = Config.Get("Honor", "AngelThreshold", 400);
            _devilAt = Config.Get("Honor", "DevilThreshold", -400);
            // Honor's own ranks (Honor.RankOf), GTA VI's profile tiers
            _rankProfessional = Config.Get("Honor", "RankProfessional", _angelAt);
            _rankAggressive = Config.Get("Honor", "RankAggressive", 0);
            _rankPsycho = Config.Get("Honor", "RankPsycho", _devilAt);
            _faceAnim = Config.Get("Switcher", "FaceAnimation", "Change").Trim().ToLowerInvariant();
            string faces = Config.Get("Switcher", "ProfileFaces", "Animated").Trim().ToLowerInvariant();
            _profileFaces = faces != "off" && faces != "false";
            _gtaViFaces = faces == "gtavi";
            // the angel: at or above this much honor (above MaxHonor's 1000: never)
            _angelFaceAt = Config.Get("Switcher", "AngelFaceAt", 800);
            _hideFeed = Config.Get("Switcher", "HideFeed", true);
            _rowLayout = !string.Equals((Config.Get("Switcher", "Layout", "Row") ?? "Row").Trim(), "Pair", StringComparison.OrdinalIgnoreCase);
            _alignCentre = string.Equals((Config.Get("Switcher", "Align", "Right") ?? "Right").Trim(), "Centre", StringComparison.OrdinalIgnoreCase)
                || string.Equals((Config.Get("Switcher", "Align", "Right") ?? "Right").Trim(), "Center", StringComparison.OrdinalIgnoreCase);
            _subtitleLift = Num.Clamp(Config.Get("Switcher", "SubtitleLift", 120f), 0f, 400f);
            _profileRow = Config.Get("Switcher", "ProfileRow", true);
            PlayerProfileFace = CurrentFaceArt;
            if (!_enabled) return;
            Drawing = true;
            Tick += OnTick;
        }

        private bool Find()
        {
            if (_blend != null) return true;
            int now = RealTime.Tick;
            if (now - _lookAt < 2000 && _lookAt != 0) return false;
            _lookAt = now;
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType("ViSwitch.SwitchState", false);
                if (t == null) continue;
                const BindingFlags S = BindingFlags.Static | BindingFlags.Public;
                _selected = t.GetField("Selected", S);
                _available = t.GetField("Available", S);
                _currentF = t.GetField("Current", S);
                _blend = _selected != null && _available != null ? t.GetField("Blend", S) : null;
                if (_blend != null) Log.Write("Switcher", "found ViSwitch: GTA VI's row of character cards");
                return _blend != null;
            }
            return false;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!GameReady.Now) return;
            try
            {
                AskTemper();
                PushProfile();
                if (!Find()) return;
                float blend = (float)_blend.GetValue(null);
                if (blend <= 0.003f) { _wasOpen = false; return; }
                if (!_wasOpen) { _wasOpen = true; ReadFaces(); }
                int sel = (int)_selected.GetValue(null);
                bool[] avail = (bool[])_available.GetValue(null);
                Function.Call(Hash.SET_SCRIPT_GFX_DRAW_ORDER, 5);

                if (_hideFeed)
                {
                    Function.Call(Hash.THEFEED_HIDE_THIS_FRAME);
                    Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 288, true);
                    Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 289, true);   // INPUT_REPLAY_START_STOP_RECORDING_SECONDARY (F2)
                    if (!Function.Call<bool>((Hash)0x1897CA71995A90B4UL))
                        Function.Call((Hash)0xEB2D525B57F42B40UL);                  // REPLAY_PREVENT_RECORDING_THIS_FRAME
                }
                int cur = _currentF != null ? (int)_currentF.GetValue(null) : -1;
                try { Draw(Num.Ease(blend), sel, cur, avail); }
                finally { Function.Call(Hash.SET_SCRIPT_GFX_DRAW_ORDER, 4); }
            }
            catch (Exception ex) { Log.Write("Switcher", ex.Message); }
        }

        // Asks for the profile faces' dictionary about once a second until it's loaded; says once in ViExtras.log
        // when it still isn't there after 30 s (an older vihudfonts pack: the honor faces are shown instead).
        private void AskTemper()
        {
            if (_temperReady || !_profileFaces || Art.Get("temper_professional") == null) return;
            int now = RealTime.Tick;
            if (_temperAskAt != 0 && now - _temperAskAt < 1000) return;
            _temperAskAt = now;
            if (_temperAskedSince == 0) _temperAskedSince = now;
            _temperReady = Canvas.DictReady(TemperTxd);
            if (!_temperReady && !_temperWarned && now - _temperAskedSince > 30000)
            {
                _temperWarned = true;
                Log.Write("Switcher", TemperTxd + " isn't in the game (the vihudfonts pack is older than the faces): the cards show the honor faces");
            }
        }

        private void ReadFaces()
        {
            if (_anims == null) _anims = ReadAnims();
            int now = RealTime.Tick;
            for (int c = 0; c < 5; c++)
            {
                _animAt[c] = 0;
                _flash[c] = false;
                if (!_honorOn) { _faces[c] = null; _kinds[c] = null; continue; }
                HonorStore.Load(HonorKeys[c], _honorDefault, out int value, out bool broken);
                _faces[c] = broken ? "broken" : value >= _angelAt ? "good" : value <= _devilAt ? "bad" : "neutral";
                string kind = TierFace(value, broken);
                _kinds[c] = _profileFaces && _temperReady && Art.Get("temper_" + kind) != null ? kind : null;
                if (_kinds[c] == null) continue;
                bool changed = _shown[c] != null && _shown[c] != kind;
                if (_gtaViFaces)
                {
                    // GTA VI's icons are stills: a change only flashes the border, a second after the cards open
                    if (changed && _faceAnim != "off")
                    {
                        _flash[c] = true;
                        _flashAt[c] = now + ChangeDelayMs;
                    }
                    _shown[c] = kind;
                    continue;
                }
                bool play = _faceAnim == "open" || (_faceAnim != "off" && (_shown[c] == null || changed));
                // a change plays the new face's change clip (any FaceAnimation but Off); otherwise its own clip
                string clip = changed ? "change_" + kind : kind;
                string sheet = changed ? "temper_change_" + kind : "temper_anim_" + kind;
                if (play && _anims.ContainsKey(clip) && Art.Get(sheet) != null)
                {
                    _clip[c] = clip;
                    _animAt[c] = now + (changed ? ChangeDelayMs : OpenDelayMs);
                    if (_animAt[c] == 0) _animAt[c] = 1;
                    _flash[c] = changed;
                    _flashAt[c] = _animAt[c];
                }
                _shown[c] = kind;
            }
        }

        private void PushProfile()
        {
            int now = RealTime.Tick;
            if (now - _profAt < 1000 && _profAt != 0) return;
            _profAt = now;
            if (!_profLooked)
            {
                _profLooked = true;
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type t = asm.GetType("GTA6Hud.GTA6Hud", false);
                    if (t == null) continue;
                    _profTier = t.GetField("ViProfileTier", BindingFlags.Static | BindingFlags.Public);
                    _profFace = t.GetField("ViProfileFace", BindingFlags.Static | BindingFlags.Public);
                    break;
                }
            }
            if (_profTier == null) return;
            string tier = "", face = "";
            if (_profileRow && _honorOn)
            {
                Ped p = Game.Player.Character;
                if (p != null && p.Exists())
                {
                    HonorStore.Load(HonorStore.KeyFor(p.Model.Hash), _honorDefault, out int value, out bool broken);
                    string kind = TierFace(value, broken);
                    // GTA VI's five tiers; the angel is a face above Professional, not a tier of its own
                    tier = (kind == "angel" ? "professional" : kind).ToUpperInvariant();
                    if (_profileFaces && _temperReady && Art.Get("temper_" + kind) != null) face = "temper_" + kind;
                }
            }
            _profTier.SetValue(null, tier);
            _profFace?.SetValue(null, face);
        }

        public static Func<string> PlayerProfileFace;

        private string CurrentFaceArt()
        {
            if (!_profileFaces || !_honorOn) return null;
            AskTemper();
            if (!_temperReady) return null;
            Ped p = Game.Player.Character;
            if (p == null || !p.Exists()) return null;
            HonorStore.Load(HonorStore.KeyFor(p.Model.Hash), _honorDefault, out int value, out bool broken);
            string art = (_gtaViFaces ? "temper_vi_" : "temper_") + TierFace(value, broken);
            return Art.Get(art) != null ? art : null;
        }

        private string TierFace(int value, bool broken)
        {
            if (broken) return "irredeemable";
            if (value >= _angelFaceAt) return "angel";
            if (value >= _rankProfessional) return "professional";
            if (value >= _rankAggressive) return "hardened";
            if (value > _rankPsycho) return "violent";
            return "psycho";
        }

        // Art\anim_temperament.txt: "<clip> <frames> <ms of each frame>..." (a face's own clip, and change_<face>)
        private static Dictionary<string, int[]> ReadAnims()
        {
            var d = new Dictionary<string, int[]>(StringComparer.Ordinal);
            try
            {
                string path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Paths.Art("x")), "anim_temperament.txt");
                if (!System.IO.File.Exists(path)) return d;
                foreach (string line in System.IO.File.ReadAllLines(path))
                {
                    if (line.StartsWith("#") || line.Trim().Length == 0) continue;
                    string[] p = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length < 3 || !int.TryParse(p[1], out int n) || n <= 0 || p.Length < 2 + n) continue;
                    var ms = new int[n];
                    for (int i = 0; i < n; i++) ms[i] = Math.Max(1, int.Parse(p[2 + i]));
                    d[p[0]] = ms;
                }
            }
            catch (Exception ex) { Log.Write("Switcher", "anim_temperament.txt: " + ex.Message); }
            return d;
        }

        // A clip's frame at `ms` into it, or -1 once it's over.
        private int FrameAt(string clip, int ms)
        {
            if (clip == null || !_anims.TryGetValue(clip, out int[] times)) return -1;
            for (int i = 0; i < times.Length; i++)
            {
                if (ms < times[i]) return i;
                ms -= times[i];
            }
            return -1;
        }

        private static Color FaceColour(string kind)
        {
            switch (kind)
            {
                case "angel": return Color.FromArgb(255, 255, 249, 203);
                case "professional": return Color.FromArgb(255, 254, 222, 152);
                case "hardened": return Color.FromArgb(255, 255, 194, 137);
                case "violent": return Color.FromArgb(255, 170, 93, 212);
                case "psycho": return Color.FromArgb(255, 142, 143, 188);
                default: return Color.FromArgb(255, 107, 128, 148);
            }
        }

        // GTA VI's profile face for card c, centred on the card's bottom edge: its clip while that plays, else the still.
        private void DrawTemper(int c, float cx, float cy, Color white)
        {
            string kind = _kinds[c];
            int now = RealTime.Tick;
            if (_animAt[c] != 0 && now - _animAt[c] >= 0)
            {
                string clip = _clip[c];
                int f = FrameAt(clip, now - _animAt[c]);
                if (f < 0) _animAt[c] = 0;
                else
                {
                    bool change = clip.StartsWith("change_", StringComparison.Ordinal);
                    Art.Entry sheet = Art.Get((change ? "temper_change_" : "temper_anim_") + kind);
                    if (sheet != null)
                    {
                        float pad = (AnimCell - AnimFrame) * 0.5f + 0.5f;
                        float x0 = (f % AnimPerRow) * AnimCell + pad, y0 = (f / AnimPerRow) * AnimCell + pad;
                        float span = AnimFrame - 1f;
                        float size = change ? TemperSize * ChangeCanvas : TemperSize;
                        Canvas.ImagePart(sheet.Path, cx - size * 0.5f, cy - size * 0.5f, size, size,
                            x0 / sheet.W, y0 / sheet.H, (x0 + span) / sheet.W, (y0 + span) / sheet.H, white);
                        return;
                    }
                }
            }
            Image((_gtaViFaces ? "temper_vi_" : "temper_") + kind, cx, cy, TemperSize, TemperSize, white);
        }

        // The card's border lit in the new face's colour as the change plays: up over FlashInMs, down over FlashOutMs.
        private void DrawFlash(int c, float x, float y, float a)
        {
            if (!_flash[c]) return;
            int t = RealTime.Tick - _flashAt[c];
            if (t < 0) return;
            float k = t < FlashInMs ? Num.Bezier(0.28f, 0f, 0f, 1f, t / (float)FlashInMs)
                : 1f - Num.Bezier(0.40f, 0f, 0.59f, 1f, Math.Min(1f, (t - FlashInMs) / (float)FlashOutMs));
            if (k <= 0.01f) { if (t > FlashInMs) _flash[c] = false; return; }
            Color col = Canvas.Alpha(FaceColour(_kinds[c]), a * k);
            float b = Border;
            Canvas.Rect(x - b, y - b, Card + 2f * b, b, col);
            Canvas.Rect(x - b, y + Card, Card + 2f * b, b, col);
            Canvas.Rect(x - b, y, b, Card, col);
            Canvas.Rect(x + Card, y, b, Card, col);
        }

        private void Draw(float a, int sel, int cur, bool[] avail)
        {
            var row = new List<int>();
            foreach (int c in Row) if (c < avail.Length && avail[c]) row.Add(c);
            if (row.Count == 0) return;
            // the pair: who you play and who's picked; while the pick is you, the next one along the row
            if (cur < 0 || !row.Contains(cur)) cur = row.Contains(sel) ? sel : row[0];
            int other = sel;
            if (other == cur || !row.Contains(other)) other = row.Count > 1 ? row[(row.IndexOf(cur) + 1) % row.Count] : -1;
            var cards = new List<int>();
            // Row: everyone the wheel can switch to; Pair: who you play and who's picked
            foreach (int c in row) if (_rowLayout || c == cur || c == other) cards.Add(c);
            if (!row.Contains(sel)) sel = cur;
            float width = 0f;
            for (int i = 0; i < cards.Count; i++) width += Card + (i + 1 < cards.Count ? Spacing(cards[i], cards[i + 1]) : 0f);
            float left = _alignCentre ? (Canvas.W - width) * 0.5f : Canvas.W - Right - width;
            // above the subtitle line while one shows (centred only: in the corner they don't meet)
            bool subtitle = _alignCentre && _subtitleLift > 0f
                && Function.Call<bool>(Hash.IS_SUBTITLE_PREFERENCE_SWITCHED_ON)
                && Function.Call<bool>(Hash.IS_MESSAGE_BEING_DISPLAYED);
            float want = subtitle ? _subtitleLift : 0f;
            _lift += (want - _lift) * Math.Min(1f, Game.LastFrameTime * 10f);
            if (Math.Abs(want - _lift) < 0.5f) _lift = want;
            float x = left, y = Top - _lift;
            Color white = Canvas.Alpha(Color.White, a);
            float heartX = -1f;
            for (int i = 0; i < cards.Count; i++)
            {
                int c = cards[i];
                DrawCard(c, x, y, white, a, c == sel);
                if (i + 1 < cards.Count && c == 4 && cards[i + 1] == 3) heartX = x + Card + PairGap * 0.5f;
                x += Card + (i + 1 < cards.Count ? Spacing(c, cards[i + 1]) : 0f);
            }

            if (heartX >= 0f) Image("switch_heart", heartX, y + Card * 0.48f, HeartSize, HeartSize, white);
            // R1 on the left (GTA VI's switch button; RB on an Xbox pad, E on a keyboard, which step the pick here)
            Art.Entry glyph = Glyphs.ForToken(Glyphs.UsingPad ? "RB" : "E", Glyphs.UsingPad ? "pad" : "kbm");
            if (glyph != null)
            {
                float k = GlyphH / glyph.BoxH;
                float gx = left - GlyphGap, gy = y + Card * 0.5f;
                // the picture's box is its button; centre that on gx, gy
                float bx = glyph.BoxX + glyph.BoxW * 0.5f - glyph.W * 0.5f, by = glyph.BoxY + glyph.BoxH * 0.5f - glyph.H * 0.5f;
                Canvas.Image(glyph.Path, gx - bx * k, gy - by * k, glyph.W * k, glyph.H * k, white, true);
            }
        }

        private static float Spacing(int left, int right) => left == 4 && right == 3 ? PairGap : Gap;

        // The crop, all but Chop: cut into columns at his rectangles' edges, each column drawn above, between and
        // below the parts of him in it.
        private static void PortraitAround(RectangleF r, float x, float y, Color white)
        {
            var xs = new List<float> { r.Left, r.Right };
            foreach (RectangleF c in Chop)
            {
                if (c.Left > r.Left && c.Left < r.Right) xs.Add(c.Left);
                if (c.Right > r.Left && c.Right < r.Right) xs.Add(c.Right);
            }
            xs.Sort();
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                float x0 = xs[i], x1 = xs[i + 1];
                if (x1 - x0 <= 0f) continue;
                var cuts = new List<RectangleF>();
                foreach (RectangleF c in Chop)
                    if (c.Left <= x0 && c.Right >= x1 && c.Bottom > r.Top && c.Top < r.Bottom) cuts.Add(c);
                cuts.Sort((p, q) => p.Top.CompareTo(q.Top));
                float top = r.Top;
                foreach (RectangleF c in cuts)
                {
                    if (c.Top > top) Portrait(r, RectangleF.FromLTRB(x0, top, x1, Math.Min(c.Top, r.Bottom)), x, y, white);
                    top = Math.Max(top, c.Bottom);
                }
                if (top < r.Bottom) Portrait(r, RectangleF.FromLTRB(x0, top, x1, r.Bottom), x, y, white);
            }
        }

        // `part` of the sheet (inside the card's crop `crop`), where it falls on the card at x, y.
        private static void Portrait(RectangleF crop, RectangleF part, float x, float y, Color white)
        {
            if (part.Width <= 0f || part.Height <= 0f) return;
            float k = Card / crop.Width;
            Canvas.GamePart(WheelTxd, WheelTex, x + (part.Left - crop.Left) * k, y + (part.Top - crop.Top) * k, part.Width * k, part.Height * k,
                part.Left / SheetW, part.Top / SheetH, part.Right / SheetW, part.Bottom / SheetH, white);
        }

        private void DrawCard(int c, float x, float y, Color white, float a, bool selected)
        {
            Canvas.Rect(x, y, Card, Card, Canvas.Alpha(selected ? PickedBack : OtherBack, a));
            if (c < 3)
            {
                PortraitAround(Crops[c], x, y, white);
            }
            else Image(c == 3 ? "switch_lucia" : "switch_jason", x + Card * 0.5f, y + Card * 0.5f, Card, Card, white);

            // the frame: 2 px white on the card picked, inside its edge (GTA VI frames it within the card); none on the other
            if (selected)
            {
                float t = Border;
                Color bc = Canvas.Alpha(SelectedBorder, a);
                Canvas.Rect(x, y, Card, t, bc);
                Canvas.Rect(x, y + Card - t, Card, t, bc);
                Canvas.Rect(x, y + t, t, Card - 2f * t, bc);
                Canvas.Rect(x + Card - t, y + t, t, Card - 2f * t, bc);
            }
            if (_kinds[c] != null) DrawFlash(c, x, y, a);

            // the face, centred on the card's bottom edge (GTA VI's profile face, or the honor face with
            // ProfileFaces off or the pack missing); no name (GTA VI has none)
            if (_kinds[c] != null) DrawTemper(c, x + Card * 0.5f, y + Card, white);
            else if (_faces[c] != null) Image("switch_face_" + _faces[c], x + Card * 0.5f, y + Card, FaceSize, FaceSize, white);
        }

        private static void Image(string art, float cx, float cy, float w, float h, Color c)
        {
            Art.Entry e = Art.Get(art);
            if (e != null) Canvas.Image(e.Path, cx, cy, w, h, c, true);
        }
    }
}
