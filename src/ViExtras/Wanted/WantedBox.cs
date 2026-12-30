using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using GTA;
using GTA.Native;

namespace ViExtras
{
    /// <summary>
    /// GTA VI's wanted notification, in place of GTA6Hud's "The cops are searching for you" box:
    /// "The cops are searching for you / and they have your description", its star, and under it
    /// the tells, what the police have on you (tools/render/wanted.py has the look, measured off a
    /// GTA VI frame). The star is the corner row's own, in the same state (WantedStars.CornerTexture),
    /// as vice_hud's box takes its corner stars' class.
    ///
    /// GTA VI shows it when the police have your description, so it shows only while you're wanted and
    /// at least one tell is lit. It comes up for about seven seconds when a tell lights that wasn't lit
    /// before, or your stars go up, and goes at once when the last tell goes out. While it's up its
    /// tells follow what the police have on you.
    ///
    /// The tells are what the police saw this pursuit (WantedMemory, vice_hud's ViceWantedMemory), in
    /// GTA VI's order (its HUD file's SP_CCTV_And_Heat): seen on camera, the pair (the face with another
    /// protagonist close by: GTA VI's partner), the outfit, the face, a weapon in hand, the plate. They're worked out here every 250 ms whether or not
    /// the box is on: the row under the stars (WantedTells) shows them too.
    ///
    /// GTA6Hud's own box (DrawPoliceSearchTip) is kept from drawing: it followed the game's
    /// hidden-evasion timer, which a close chase restarts every frame or two, and flickered.
    /// </summary>
    public sealed class WantedBox : Script
    {
        private const BindingFlags Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const int HoldMs = 6000 + 1200;   // vice_hud's hold (app.js WANTED_HOLD_MS, then HIDE_HOLD_MS)
        // Where the box sits (vice_hud's #wanted: left 1.5cqw, top 26.7cqh), and inside it, from its top
        // left corner: the star, and the first tell and the step between tells (wanted.py prints them).
        internal const float BaseTop = 26.7f * 10.8f;
        /// <summary>
        /// The box's top: 26.7 vh, or under GTA6Hud's help box while that is up and reaches lower (3.0: a long help text,
        /// or a translated one, ran into the box). GTA VI stacks them in the left column, the help on top; GTA's feed
        /// follows the box down (FeedBesideMap).
        /// </summary>
        internal static float Top
        {
            get
            {
                float help = HudBridge.HelpBottom;
                return help > 0f ? Math.Max(BaseTop, help + 12f) : BaseTop;
            }
        }
        private const float StarX = 377f, StarY = 12f;
        private const float CornerStar = 28f;   // GTA6Hud's corner stars (DrawKitStars) and GTA VI's box star alike
        private const float TellX = 20.0037f, TellY = 74f, TellStep = 34f;
        // GTA VI's order, left to right (top_right.md 3): CCTV, partner, outfit, appearance, weapon, vehicle
        private static readonly string[] TellNames = { "camera", "people", "hanger", "person", "weapon", "vehicle" };

        // HUD OPTIONS (HudMenu) changes this at once; read from ViExtras.ini at start
        internal static bool On;
        private readonly bool _indoorCameras, _cameraIdle;
        private bool _looked, _failed;
        private object _hud;
        private FieldInfo _tipActive, _tipTime;
        private long _lastShot = long.MinValue / 2;
        private const int WeaponMemoryMs = 12000;   // Config.WantedTells.weaponMemoryMs

        private const int TellsMs = 250;   // client.lua's main loop (Config.Tick), which works the tells out
        private long _nextTells;

        private int _lastStars, _lastTells;   // what the box last saw: stars, and the tells as bits of TellNames
        private long _hideAt = -1;

        /// <summary>On screen this frame (FeedBesideMap puts GTA's feed under it).</summary>
        internal static bool Up;

        /// <summary>Its bottom edge, on the canvas.</summary>
        internal static float Bottom => Top + (Art.Get("wanted_box")?.BoxH ?? 110f);

        public WantedBox()
        {
            Paths.Init(this);
            On = Config.Get("WantedBox", "Enabled", true);
            _indoorCameras = Config.Get("WantedBox", "IndoorCameras", true);
            _cameraIdle = Config.Get("WantedBox", "CameraIdle", true);
            Tick += OnTick;
        }

        private bool Look()
        {
            if (_hud != null) return true;
            object hud = HudBridge.Gta6Hud();
            if (hud == null || _looked) return false;
            _looked = true;
            Type t = hud.GetType();
            _tipActive = t.GetField("_searchTipActive", Own);
            _tipTime = t.GetField("_searchTipTime", Own);
            if (_tipActive == null || _tipTime == null) Log.Write("WantedBox", "GTA6Hud's search box could not be kept shut");
            _hud = hud;
            return true;
        }

        private void OnTick(object sender, EventArgs e)
        {
            Up = false;
            if (!GameReady.Now) return;
            try
            {
                long now = RealTime.Ms;
                Ped me = Game.Player.Character;
                // a shot leaves the barrel for one frame, so this one is every frame (client_awareness.lua)
                if (Function.Call<bool>(Hash.IS_PED_SHOOTING, me)) _lastShot = now;
                int stars = Game.Player.WantedLevel;
                string state = WantedStars.State;
                // GTA VI keeps the recognition icons through the heat after a pursuit (WantedStars.Heat): what they
                // saw holds until the heat is gone, and the icons still go out as you change clothes or mask up
                bool heat = stars <= 0 && state == "heat";
                if ((stars <= 0 && !heat) || state == null)
                {
                    // the police have lost you: every sighting is spent, and the row under the stars goes at once
                    if (stars <= 0) WantedMemory.Clear();
                    WantedTells.Set(null);
                    _nextTells = 0;
                    // GTA VI's CCTV disc, inactive: indoors, with a weapon out, before anything is caught
                    WantedTells.CameraIdle = stars <= 0 && _indoorCameras && _cameraIdle
                        && me.Weapons.Current.Hash != WeaponHash.Unarmed
                        && Function.Call<int>(Hash.GET_INTERIOR_FROM_ENTITY, me) != 0;
                }
                else if (now >= _nextTells)
                {
                    WantedTells.CameraIdle = false;
                    _nextTells = now + TellsMs;
                    // What they see while they can see you (wantedState's contact branch)
                    if (state == "contact") WantedMemory.Note(me);
                    // Wanted inside a building: its cameras have you (GTA6Hud's CCTV rule), until the stars go
                    if (!heat && _indoorCameras && Function.Call<int>(Hash.GET_INTERIOR_FROM_ENTITY, me) != 0) WantedMemory.SeenOnCamera();
                    WantedTells.Set(Tells(state, now, _lastShot));
                }

                if (!On || !Look()) return;
                // GTA6Hud's own box stays shut: never a rising edge, never time left
                _tipActive?.SetValue(_hud, true);
                _tipTime?.SetValue(_hud, 0f);
                string[] tells = WantedTells.Now;
                int lit = Bits(tells);
                if (stars <= 0 || lit == 0)
                {
                    _lastStars = Math.Max(stars, 0);
                    _lastTells = 0;
                    _hideAt = -1;
                    return;
                }
                // up again for a tell that wasn't lit, or more stars
                if ((lit & ~_lastTells) != 0 || stars > _lastStars) _hideAt = now + HoldMs;
                _lastTells = lit;
                _lastStars = stars;
                if (now >= _hideAt) return;
                if (HudBridge.Paused || ScreenCover.Covered || HudBridge.Busy || HudBridge.HudMenuOpen || CrashCam.IsPlaying || Binoculars.IsActive) return;
                Draw(tells);
                Up = true;
            }
            catch (Exception ex)
            {
                if (!_failed) Log.Write("WantedBox", ex.Message);
                _failed = true;
            }
        }

        private static int Bits(string[] tells)
        {
            int bits = 0;
            foreach (string t in tells)
            {
                int i = Array.IndexOf(TellNames, t);
                if (i >= 0) bits |= 1 << i;
            }
            return bits;
        }

        /// <summary>getWantedTells (client.lua), from what the police saw this pursuit (WantedMemory).</summary>
        private static List<string> Tells(string state, long now, long lastShot)
        {
            var tells = new List<string>();
            Ped me = Game.Player.Character;
            bool face = WantedMemory.Face(me), pair = face && WantedMemory.SuspectNearby(me);
            if (WantedMemory.Camera) tells.Add("camera");
            // The face they saw, still uncovered, with another protagonist close by: the pair (GTA VI's partner)
            if (pair) tells.Add("people");
            if (WantedMemory.Outfit(me)) tells.Add("hanger");
            if (face && !pair) tells.Add("person");
            // A gun in hand while they can see you, or one fired in the last 12 s
            if (me.Weapons.Current.Hash != WeaponHash.Unarmed && (state == "contact" || now - lastShot < WeaponMemoryMs))
                tells.Add("weapon");
            if (WantedMemory.Vehicle(me)) tells.Add("vehicle");
            return tells;
        }

        // The two lines as the art has them (wanted.py's #copy). In another language (scripts\Hud\Lang)
        // the box is drawn without them and the lines go over it in GTA's own text, which has every
        // language the game has: Chalet London, capitals 16 px with their tops 17.5 px into the box,
        // 31 px apart, 16.5 px in, rgb(215, 205, 210) as wanted.py sets them; the first line stops
        // short of the star.
        private const string Line1 = "The cops are searching for you", Line2 = "and they have your description";
        private const float CopyX = 16.5f, CopyCapTop = 17.5f, CopyCap = 16f, CopyLine = 31f;
        private static readonly Color CopyColour = Color.FromArgb(215, 205, 210);

        /// <summary>The box's left edge on the canvas.</summary>
        public const float Left = 32f;

        private static void Draw(string[] tells)
        {
            Art.Entry box = Art.Get("wanted_box");
            if (box == null) return;
            // 32 px in, as GTA VI's HUD sits on every side and as the status bars above it do: a share of the
            // screen's width drifted away from them on a wider screen (21:9: 52 px; 4:3: 22 px).
            float x = Left;
            string line1 = Tr.T(Line1), line2 = Tr.T(Line2);
            if (line1 == Line1 && line2 == Line2) Art.Draw(box, x, Top, Color.White);
            else
            {
                BlankBox(box, x, Top);
                TextKit.GameLine(line1, 0, CopyCap, x + CopyX, Top + CopyCapTop, CopyColour, StarX - CopyX - 8f);
                TextKit.GameLine(line2, 0, CopyCap, x + CopyX, Top + CopyCapTop + CopyLine, CopyColour, box.BoxW - 2f * CopyX);
            }
            // The star is the corner row's, in its state now (contact, searching, hollow or red), from
            // the same texture at the same 28 px, centred where the box's own picture of it was; that
            // picture only if the corner row's can't be read.
            Art.Entry star = Art.Get("wanted_star");
            string corner = WantedStars.CornerTexture();
            if (corner != null && star != null)
            {
                float cx = x + StarX + star.BoxW * 0.5f, cy = Top + StarY + star.BoxH * 0.5f;
                Canvas.GamePart("vipause", corner, cx - CornerStar * 0.5f, cy - CornerStar * 0.5f, CornerStar, CornerStar, 0f, 0f, 1f, 1f, Color.White);
            }
            else if (star != null) Art.Draw(star, x + StarX, Top + StarY, Color.White);
            for (int i = 0; i < tells.Length; i++)
            {
                Art.Entry tell = Art.Get("wanted_tell_" + tells[i]);
                if (tell != null) Art.Draw(tell, x + TellX + i * TellStep, Top + TellY, Color.White);
            }
        }

        // The box with no words, from its own picture: the top rows (corners, the light line) and the
        // bottom rows as they are, and between them a band from below the words stretched (wanted.py's
        // tint runs left to right only). Rows of the 2x picture, 228 tall: the words are 38-144, and the
        // cuts sit on DXT5's 4-row blocks at full and half size, so no letter bleeds in.
        private static void BlankBox(Art.Entry box, float x, float y)
        {
            const float Rows = 228f, TopEnd = 28f, BandFrom = 160f, BandTo = 200f, BottomFrom = 152f;
            float left = x - box.BoxX, top = y - box.BoxY;
            float topH = box.H * TopEnd / Rows, bottomAt = box.H * BottomFrom / Rows;
            Canvas.ImagePart(box.Path, left, top, box.W, topH, 0f, 0f, 1f, TopEnd / Rows, Color.White);
            Canvas.ImagePart(box.Path, left, top + topH, box.W, bottomAt - topH, 0f, BandFrom / Rows, 1f, BandTo / Rows, Color.White);
            Canvas.ImagePart(box.Path, left, top + bottomAt, box.W, box.H - bottomAt, 0f, BottomFrom / Rows, 1f, 1f, Color.White);
        }
    }
}
