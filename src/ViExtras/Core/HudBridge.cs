using System;
using System.Collections.Generic;
using System.Reflection;
using GTA;
using GTA.Native;

namespace ViExtras
{
    /// <summary>
    /// What the extras can see of GTA6Hud and minimap, read the same way
    /// GTA6Hud itself talks to ViMinimap: public statics, found by reflection,
    /// so nothing here needs either DLL to build or to be installed.
    /// </summary>
    internal static class HudBridge
    {
        private static bool _looked;
        private static long _retryLook;
        private static FieldInfo _menuOpen;      // ViMinimapBridge.HudMenuOpen
        private static FieldInfo _viPauseOpen;   // GTA6Hud.GTA6Hud.ViPauseOpen
        private static FieldInfo _viPromptFrame; // GTA6Hud.GTA6Hud.ViPromptFrame (N55): GET_FRAME_COUNT while a world / hold prompt is drawn
        private static FieldInfo _wheelControl;  // GTA6Hud.Ref.WheelVehicleOpenControl ([Wheel] VehicleOpenControl)
        private static int _wheelHolds;
        private static int _wheelControlWas;
        private static int _minimapHolds;
        private static bool _minimapWasOpen;

        private static void Look()
        {
            if (_looked && (_wheelControl != null || RealTime.Ms < _retryLook)) return;
            _retryLook = RealTime.Ms + 5000;
            _looked = true;
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    Type bridge = asm.GetType("ViMinimapBridge", false);
                    if (bridge != null) _menuOpen = bridge.GetField("HudMenuOpen", BindingFlags.Public | BindingFlags.Static);
                    Type hud = asm.GetType("GTA6Hud.GTA6Hud", false);
                    if (hud != null) _viPauseOpen = hud.GetField("ViPauseOpen", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
                    if (hud != null) _viPromptFrame = hud.GetField("ViPromptFrame", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
                    Type refs = asm.GetType("GTA6Hud.Ref", false);
                    if (refs != null) _wheelControl = refs.GetField("WheelVehicleOpenControl", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
                }
                catch { }
            }
        }

        private static int _topRightHolds;
        private static readonly (string type, string field, bool hidden)[] TopRight =
            { ("GTA6Hud.GTA6Hud", "_viStarsOff", true), ("GTA6Hud.GTA6Hud", "_viWeaponOff", true), ("GTA6Hud.Ref", "PoliceIconsEnabled", false) };
        private static FieldInfo[] _topRightFields;
        private static bool[] _topRightWas;

        public static void HoldTopRightHidden(bool hold)
        {
            try
            {
                if (_topRightFields == null)
                {
                    _topRightFields = new FieldInfo[TopRight.Length];
                    _topRightWas = new bool[TopRight.Length];
                    foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                        for (int i = 0; i < TopRight.Length; i++)
                        {
                            if (_topRightFields[i] != null) continue;
                            Type t = null;
                            try { t = asm.GetType(TopRight[i].type, false); } catch { }
                            _topRightFields[i] = t?.GetField(TopRight[i].field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
                        }
                }
                if (hold) { if (_topRightHolds++ != 0) return; }
                else if (_topRightHolds == 0 || --_topRightHolds != 0) return;
                for (int i = 0; i < TopRight.Length; i++)
                {
                    FieldInfo f = _topRightFields[i];
                    if (f == null || f.FieldType != typeof(bool)) continue;
                    if (hold) { _topRightWas[i] = (bool)f.GetValue(null); f.SetValue(null, TopRight[i].hidden); }
                    else if ((bool)f.GetValue(null) == TopRight[i].hidden) f.SetValue(null, _topRightWas[i]);
                }
            }
            catch { }
        }

        /// <summary>Something here holds the minimap hidden (radio wheel, weapon wheel, binoculars, crash camera, skills).</summary>
        public static bool MinimapHeldHidden => _minimapHolds > 0;

        public static void HoldMinimapHidden(bool hold)
        {
            Look();
            if (_menuOpen == null) return;
            try
            {
                if (hold)
                {
                    if (_minimapHolds++ == 0)
                    {
                        _minimapWasOpen = (bool)_menuOpen.GetValue(null);
                        _menuOpen.SetValue(null, true);
                    }
                }
                else if (_minimapHolds > 0 && --_minimapHolds == 0 && !_minimapWasOpen)
                {
                    _menuOpen.SetValue(null, false);
                }
            }
            catch { }
            _menuKnown = false;   // HudMenuOpen reads the holds: asked afresh, even within the frame
        }

        public static int VehicleWheelButtonHeldFrom => _wheelHolds > 0 ? _wheelControlWas : -1;

        public static void HoldVehicleWheelButton(bool hold)
        {
            Look();
            if (_wheelControl == null) return;
            try
            {
                if (hold)
                {
                    if (_wheelHolds++ == 0)
                    {
                        _wheelControlWas = (int)_wheelControl.GetValue(null);
                        _wheelControl.SetValue(null, 288);
                    }
                }
                else if (_wheelHolds > 0 && --_wheelHolds == 0)
                {
                    _wheelControl.SetValue(null, _wheelControlWas);
                }
            }
            catch { }
        }

        // GTA6Hud's own switches (Ref, read every frame) for the panels that stay up
        // during a cutaway: the vehicle card with its engine / fuel / waypoint
        // gauges, the area name plate, and the arrows to nearby police.
        private static readonly string[] PanelSwitches = { "VehicleCardEnabled", "LocationEnabled", "PoliceArrowEnabled" };
        private static FieldInfo[] _panelFields;
        private static bool[] _panelWas;
        private static int[] _switchHolds;
        private static int _panelHolds;

        private static void LookPanels()
        {
            if (_panelFields != null) return;
            Type refs = null;
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                if ((refs = asm.GetType("GTA6Hud.Ref", false)) != null) break;
            _panelFields = new FieldInfo[PanelSwitches.Length];
            _panelWas = new bool[PanelSwitches.Length];
            _switchHolds = new int[PanelSwitches.Length];
            for (int i = 0; i < PanelSwitches.Length; i++)
                _panelFields[i] = refs?.GetField(PanelSwitches[i], BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
        }

        // One switch off while held, put back to what it was after the last hold.
        private static void HoldSwitchOff(int i, bool hold)
        {
            FieldInfo f = _panelFields[i];
            if (f == null) return;
            if (hold)
            {
                if (_switchHolds[i]++ == 0)
                {
                    _panelWas[i] = (bool)f.GetValue(null);
                    f.SetValue(null, false);
                }
            }
            else if (_switchHolds[i] > 0 && --_switchHolds[i] == 0)
            {
                // Only if it still reads the false written here: each DLL has its own copy of
                // this bridge, and another one's release (or GTA6Hud's options) may have set it
                // since. Writing back the value seen at the start would switch it off for good.
                if (!(bool)f.GetValue(null)) f.SetValue(null, _panelWas[i]);
            }
        }

        /// <summary>
        /// Takes GTA6Hud's vehicle card (engine, fuel and waypoint gauges), area
        /// plate and police arrows off the screen while held, the way vice_hud's
        /// SetHudVisible(false) clears its HUD for the crash cam and binoculars.
        /// It switches GTA6Hud's own settings off for that long and puts back what
        /// they were; GTA6Hud only sets them at load and from its options menu.
        /// Reference-counted.
        /// </summary>
        public static void HoldGta6HudPanelsHidden(bool hold)
        {
            try
            {
                LookPanels();
                if (hold) { if (_panelHolds++ != 0) return; }
                else if (_panelHolds == 0 || --_panelHolds != 0) return;
                for (int i = 0; i < PanelSwitches.Length; i++) HoldSwitchOff(i, hold);
            }
            catch { }
        }

        // GTA6Hud's character swap wheel opens on Left Alt / d-pad down
        // (INPUT_CHARACTER_WHEEL) wherever you are, read even while the control is
        // disabled: the key the FiveM nitrous holds for a boost, and the binoculars'
        // zoom out.
        private static FieldInfo _swapField;
        private static bool _swapLooked, _swapWas, _swapHeld;
        private static readonly HashSet<string> _swapHolders = new HashSet<string>();

        /// <summary>
        /// Keeps GTA6Hud's character swap wheel shut while anyone holds it: its
        /// Ref.SwapEnabled off, set again every frame (its settings reload turns it
        /// back on), and put back to what it was when the last holder lets go.
        /// </summary>
        public static void HoldSwapWheelOff(string who, bool hold)
        {
            try
            {
                if (!_swapLooked)
                {
                    _swapLooked = true;
                    Type refs = null;
                    foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                        if ((refs = asm.GetType("GTA6Hud.Ref", false)) != null) break;
                    _swapField = refs?.GetField("SwapEnabled", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
                }
                if (_swapField == null) return;
                if (hold) _swapHolders.Add(who);
                else _swapHolders.Remove(who);
                if (_swapHolders.Count > 0)
                {
                    if (!_swapHeld) { _swapWas = (bool)_swapField.GetValue(null); _swapHeld = true; }
                    if ((bool)_swapField.GetValue(null)) _swapField.SetValue(null, false);
                }
                else if (_swapHeld)
                {
                    _swapField.SetValue(null, _swapWas);
                    _swapHeld = false;
                }
            }
            catch { }
        }

        /// <summary>A cutaway (crash cam, binoculars) has GTA6Hud's panels hidden.</summary>
        public static bool Gta6HudPanelsHeld => _panelHolds > 0;

        /// <summary>
        /// Switches GTA6Hud's own vehicle card off while held, for a script that
        /// draws the card itself (Gta6HudCard). Reference-counted with the above.
        /// </summary>
        public static void HoldVehicleCardOff(bool hold)
        {
            try { LookPanels(); HoldSwitchOff(0, hold); }
            catch { }
        }

        /// <summary>
        /// GTA6Hud switches its card back on itself when it (re)loads its assets
        /// or settings (EnsureAssets, Ref.Load). While held off, put it back off:
        /// that load is its setting being on. True if it had to.
        /// </summary>
        public static bool ReassertVehicleCardOff()
        {
            try
            {
                LookPanels();
                FieldInfo f = _panelFields[0];
                if (f == null || _switchHolds[0] == 0 || !(bool)f.GetValue(null)) return false;
                _panelWas[0] = true;
                f.SetValue(null, false);
                return true;
            }
            catch { return false; }
        }

        /// <summary>Whether the player has GTA6Hud's vehicle card switched on, under any hold.</summary>
        public static bool VehicleCardWanted
        {
            get
            {
                try
                {
                    LookPanels();
                    if (_switchHolds[0] > 0) return _panelWas[0];
                    return _panelFields[0] == null || (bool)_panelFields[0].GetValue(null);
                }
                catch { return true; }
            }
        }

        // GTA6Hud itself, for where it lays out its vehicle card. SHVDN keeps
        // every running script in SHVDN.ScriptDomain.CurrentDomain.RunningScripts.
        private static object _hud;
        private static long _hudLookAt;
        private static MethodInfo _stackLeft, _stackWidth, _cardBottom;
        private static FieldInfo _cardTop;
        private static bool _hudLogged;

        private static MethodInfo _openTab;
        private static bool _openTabLooked;
        private static object _hudScript;

        /// <summary>
        /// Opens GTA6Hud's pause menu on one of its tabs (0: the character tab with the skills, 1: map, 2: brief,
        /// 3: progress), through the static GTA6Hud.ViOpenPauseTab its 3.0 patch adds. False when this GTA6Hud has
        /// no such tab or it could not open.
        /// </summary>
        public static bool OpenPauseTab(int tab)
        {
            try
            {
                if (!_openTabLooked)
                {
                    _openTabLooked = true;
                    foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        Type t = asm.GetType("GTA6Hud.GTA6Hud", false);
                        if (t == null) continue;
                        _openTab = t.GetMethod("ViOpenPauseTab", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        if (_openTab != null) break;
                    }
                    if (_openTab == null) Log.Write("HudBridge", "GTA6Hud has no pause menu character tab; K opens the skills panel");
                }
                if (_openTab == null) return false;
                object hud = Gta6HudScript();
                if (hud == null) return false;
                return (bool)_openTab.Invoke(null, new object[] { hud, tab });
            }
            catch (Exception ex)
            {
                Log.Write("HudBridge", "pause menu tab: " + (ex.InnerException ?? ex).Message);
                return false;
            }
        }

        private static object Gta6HudScript()
        {
            if (_hudScript != null) return _hudScript;
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type domain = asm.GetType("SHVDN.ScriptDomain", false);
                if (domain == null) continue;
                object current = domain.GetProperty("CurrentDomain", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                if (!(domain.GetProperty("RunningScripts")?.GetValue(current) is System.Collections.IEnumerable scripts)) continue;
                foreach (object s in scripts)
                {
                    object inst = s?.GetType().GetProperty("ScriptInstance")?.GetValue(s);
                    if (inst != null && inst.GetType().FullName == "GTA6Hud.GTA6Hud") return _hudScript = inst;
                }
            }
            return null;
        }

        private static FieldInfo _cardRight, _pauseHold;
        private static bool _cardRightLooked, _pauseHoldLooked;

        public static void HoldPause(int ms)
        {
            object hud = Gta6HudScript();
            if (hud == null) return;
            if (!_pauseHoldLooked)
            {
                _pauseHoldLooked = true;
                _pauseHold = hud.GetType().GetField("ViPauseHoldUntil", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            }
            try { _pauseHold?.SetValue(null, Game.GameTime + ms); } catch { _pauseHold = null; }
        }

        /// <summary>
        /// GTA6Hud's vehicle card bottom-right for the next ms (GTA6Hud 3.0 alpha 2, ViHud30.ViCardRightUntil): GTA VI
        /// shows the card there while its radio and vehicle menu is open. Nothing with an older GTA6Hud.
        /// </summary>
        public static void CardRightFor(int ms)
        {
            object hud = Gta6HudScript();
            if (hud == null) return;
            if (!_cardRightLooked)
            {
                _cardRightLooked = true;
                _cardRight = hud.GetType().GetField("ViCardRightUntil", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            }
            try { _cardRight?.SetValue(null, Game.GameTime + ms); } catch { _cardRight = null; }
        }

        private static FieldInfo _helpBottom, _helpAt;
        private static bool _helpLooked;

        /// <summary>
        /// The bottom of GTA6Hud's help box (canvas px, frame coordinates) while it's on screen, or 0 (GTA6Hud 3.0 chain
        /// step 28, ViHudFrame._viHelpBottom / _viHelpAt: the box grows down a line at a time, and a long one, or a
        /// translated one, reached the wanted box). Nothing with an older GTA6Hud.
        /// </summary>
        public static float HelpBottom
        {
            get
            {
                object hud = Gta6HudScript();
                if (hud == null) return 0f;
                if (!_helpLooked)
                {
                    _helpLooked = true;
                    const BindingFlags Stat = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
                    _helpBottom = hud.GetType().GetField("_viHelpBottom", Stat);
                    _helpAt = hud.GetType().GetField("_viHelpAt", Stat);
                }
                if (_helpBottom == null || _helpAt == null) return 0f;
                try
                {
                    int at = (int)_helpAt.GetValue(null);
                    int age = Game.GameTime - at;
                    return age >= 0 && age < 150 ? (float)_helpBottom.GetValue(null) : 0f;
                }
                catch { _helpBottom = null; return 0f; }
            }
        }

        public static object Gta6Hud()
        {
            if (_hud != null || RealTime.Ms < _hudLookAt) return _hud;
            _hudLookAt = RealTime.Ms + 5000;
            try
            {
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type domain = asm.GetType("SHVDN.ScriptDomain", false);
                    if (domain == null) continue;
                    object current = domain.GetProperty("CurrentDomain", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                    if (!(domain.GetProperty("RunningScripts")?.GetValue(current) is System.Collections.IEnumerable scripts)) continue;
                    foreach (object s in scripts)
                    {
                        object inst = s?.GetType().GetProperty("ScriptInstance")?.GetValue(s);
                        if (inst == null || inst.GetType().FullName != "GTA6Hud.GTA6Hud") continue;
                        const BindingFlags Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                        Type t = inst.GetType();
                        _stackLeft = t.GetMethod("KitStackLeft", Own, null, Type.EmptyTypes, null);
                        _stackWidth = t.GetMethod("KitStackWidth", Own, null, Type.EmptyTypes, null);
                        _cardBottom = t.GetMethod("KitCardBottom", Own, null, Type.EmptyTypes, null);
                        _cardTop = t.GetField("_vehCardTop", Own);
                        if (_stackLeft != null && _stackWidth != null && _cardBottom != null && _cardTop != null) _hud = inst;
                    }
                }
            }
            catch (Exception ex) { if (!_hudLogged) { _hudLogged = true; Log.Write("HudBridge", "GTA6Hud's card: " + ex.Message); } }
            if (_hud == null && !_hudLogged) { _hudLogged = true; Log.Write("HudBridge", "GTA6Hud’s vehicle card layout was not found; the nitrous pip stays off"); }
            return _hud;
        }

        /// <summary>
        /// Where GTA6Hud put its vehicle card's gauge row (DrawVehicleCard /
        /// DrawVehicleGauges): the row's centre across, its gauges' centre line,
        /// and the left edge of its map and card column. False while the card is
        /// not on screen; `left` is still filled in when GTA6Hud was found.
        /// </summary>
        public static bool VehicleGaugeRow(out float centreX, out float centreY, out float left)
        {
            centreX = centreY = left = 0f;
            object hud = Gta6Hud();
            if (hud == null) return false;
            try
            {
                left = (float)_stackLeft.Invoke(hud, null);
                centreX = left + (float)_stackWidth.Invoke(hud, null) * 0.5f;
                centreY = (float)_cardBottom.Invoke(hud, null) - 18.35f;
                // 0 while the card is off: DrawVehicleCard clears it first thing.
                return (float)_cardTop.GetValue(hud) > 0f;
            }
            catch { return false; }
        }

        // GTA6Hud's own menus that take the keys while they are up: its weapon /
        // item wheel, settings menu (held camera button), trunk and shop, and the
        // character wheel (_swapOpen, which ViSwitch keeps set while it runs the
        // wheel), whose Q / LB and E / RB are the radio's keys in a vehicle.
        private static readonly string[] UiFlags = { "_wheelOpen", "_settingsOpen", "_trunkOpen", "_shopOpen", "_swapOpen" };
        private static FieldInfo[] _uiFields;

        // What has the keys, read once a frame, the way GameReady.Now is: every
        // script asks, most of them several times a frame, and none of it changes
        // within one. The 2.5 panels (skills, the honor layout editor) are asked
        // each time: scripts here open and close them mid-frame.
        private static int _frame = -1;
        private static bool _pausedKnown, _paused, _busyKnown, _busy, _menuKnown, _menu, _uiKnown, _ui, _phoneKnown, _phone;

        private static void Fresh()
        {
            int frame = Game.FrameCount;
            if (frame == _frame) return;
            _frame = frame;
            _pausedKnown = _busyKnown = _menuKnown = _uiKnown = _phoneKnown = false;
        }

        /// <summary>One of GTA6Hud's wheel, settings, trunk or shop menus is open.</summary>
        public static bool Gta6HudUiOpen
        {
            get
            {
                Fresh();
                return UiNow();
            }
        }

        private static bool UiNow()
        {
            if (_uiKnown) return _ui;
            _uiKnown = true;
            _ui = false;
            object hud = Gta6Hud();
            if (hud == null) return false;
            try
            {
                if (_uiFields == null)
                {
                    _uiFields = new FieldInfo[UiFlags.Length];
                    for (int i = 0; i < UiFlags.Length; i++)
                        _uiFields[i] = hud.GetType().GetField(UiFlags[i], BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                }
                foreach (FieldInfo f in _uiFields)
                    if (f != null && (bool)f.GetValue(hud)) return _ui = true;
            }
            catch { }
            return false;
        }

        /// <summary>
        /// Something else has the keys: a pause menu, a cutscene / switch / black
        /// screen, a GTA6Hud shop, camera or menu, the phone, or one of the 2.5
        /// panels (skills, the honor layout editor). A key of ours pressed now
        /// belongs to that, not to us.
        /// </summary>
        public static bool UiInTheWay => InTheWay() != null;

        public static string InTheWay()
        {
            Fresh();
            if (PausedNow()) return "a pause menu";
            if (BusyNow()) return "a cutscene, character switch or black screen";
            if (MenuNow()) return "a GTA6Hud shop or camera";
            if (UiNow()) return "a GTA6Hud wheel or menu";
#if !VICUSTOMS && !VICROUCH
            if (SkillsApi.PanelOpen) return "the skills panel";
            if (Honor.LayoutEditorOpen) return "the honor layout editor";
#endif
            // The phone in the player's hand. (CAN_PHONE_BE_SEEN_ON_SCREEN reads true
            // with it put away, so it is not asked.)
            if (!_phoneKnown)
            {
                _phoneKnown = true;
                _phone = Function.Call<bool>(Hash.IS_PED_RUNNING_MOBILE_PHONE_TASK, Game.Player.Character);
            }
            if (_phone) return "the phone";
            return null;
        }

        /// <summary>True while the VI pause menu, or a GTA6Hud shop or camera, is up.</summary>
        public static bool HudMenuOpen
        {
            get
            {
                Fresh();
                return MenuNow();
            }
        }

        private static bool MenuNow()
        {
            if (_menuKnown) return _menu;
            _menuKnown = true;
            if (ViPauseOpen) return _menu = true;
            try { return _menu = _menuOpen != null && _minimapHolds == 0 && (bool)_menuOpen.GetValue(null); }
            catch { return _menu = false; }
        }

        /// <summary>The VI pause menu is open (or has handed off to one of the game's screens).</summary>
        public static bool ViPauseOpen
        {
            get
            {
                Look();
                try { return _viPauseOpen != null && (bool)_viPauseOpen.GetValue(null); }
                catch { return false; }
            }
        }

        /// <summary>
        /// GTA6Hud drew one of its E / Square world or hold prompts this frame or the last (N55). False with a GTA6Hud
        /// that doesn't have ViPromptFrame.
        /// </summary>
        public static bool Gta6HudPromptUp
        {
            get
            {
                Look();
                if (_viPromptFrame == null) return false;
                try { return (int)_viPromptFrame.GetValue(null) >= Game.FrameCount - 1; }
                catch { return false; }
            }
        }

#if !VICUSTOMS && !VICROUCH
        private static int _keyAtPrompt = -1;

        /// <summary>
        /// The interact key for a prompt of ours. GTA6Hud's ContextDown takes E (and Enter; Cross / A on a pad) from the
        /// game for the frame it's asked in, so it's only asked while our prompt is on screen (ours); otherwise the same
        /// keys are only looked at, so the press edge stays right and the game's own prompts (shops, wardrobes, beds,
        /// golf, the TV) keep their key. ViExtras.ini [Prompts] KeyOnlyAtPrompt = False: as before (asked either way).
        /// </summary>
        public static bool InteractDown(Func<bool> contextDown, bool ours)
        {
            if (contextDown == null) return false;
            if (_keyAtPrompt < 0) _keyAtPrompt = Config.Get("Prompts", "KeyOnlyAtPrompt", true) ? 1 : 0;
            if (ours || _keyAtPrompt == 0) return contextDown();
            if (KeyBinds.Down("Interact")) return true;
            return Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, Glyphs.UsingPad ? 201 : 51);
        }
#endif

        /// <summary>ViPromptFrame as it is now (int.MinValue without it), to put back after a draw of our own.</summary>
        public static int Gta6HudPromptFrame
        {
            get
            {
                Look();
                if (_viPromptFrame == null) return int.MinValue;
                try { return (int)_viPromptFrame.GetValue(null); }
                catch { return int.MinValue; }
            }
        }

        /// <summary>Puts ViPromptFrame back to what Gta6HudPromptFrame read (our own prompt's stamp taken back).</summary>
        public static void Gta6HudPromptFrameBack(int value)
        {
            if (_viPromptFrame == null || value == int.MinValue) return;
            try { _viPromptFrame.SetValue(null, value); }
            catch { }
        }

        /// <summary>The game's pause menu, or the VI one, is open.</summary>
        public static bool Paused
        {
            get
            {
                Fresh();
                return PausedNow();
            }
        }

        private static bool PausedNow()
        {
            if (!_pausedKnown)
            {
                _pausedKnown = true;
                _paused = Game.IsPaused || Function.Call<bool>(Hash.IS_PAUSE_MENU_ACTIVE) || ViPauseOpen;
            }
            return _paused;
        }

        /// <summary>A cutscene, a character switch or a black screen: nothing of ours should show.</summary>
        public static bool Busy
        {
            get
            {
                Fresh();
                return BusyNow();
            }
        }

        private static bool BusyNow()
        {
            if (!_busyKnown)
            {
                _busyKnown = true;
                _busy = Function.Call<bool>(Hash.IS_CUTSCENE_PLAYING) ||
                        Function.Call<bool>(Hash.IS_PLAYER_SWITCH_IN_PROGRESS) ||
                        Function.Call<bool>(Hash.IS_SCREEN_FADED_OUT);
            }
            return _busy;
        }

        // GTA6Hud's money row for a store it doesn't know of (Leonida Customs). In GTA VI the money shows the whole
        // time you're in a store and goes grey while the item you're looking at costs more than you have: kept up this
        // frame, as GTA6Hud keeps it for the game's own shops (its _cashVisibleFor), and greyed as for a store's BUY
        // out of reach (ViPromptSeen, which the HUD's patch adds to GTA6Hud).
        private static FieldInfo _cashFor;
        private static Action<string, bool> _promptSeen;
        private static bool _moneyLooked;

        private static object MoneyHud()
        {
            object hud = Gta6Hud();
            if (hud == null || _moneyLooked) return hud;
            _moneyLooked = true;
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            _cashFor = hud.GetType().GetField("_cashVisibleFor", Any);
            _promptSeen = Bind<Action<string, bool>>(null, hud.GetType().GetMethod("ViPromptSeen", Any, null, new[] { typeof(string), typeof(bool) }, null));
            if (_cashFor == null || _promptSeen == null) Log.Write("HudBridge", "GTA6Hud's money row hooks: " + (_cashFor != null) + ", " + (_promptSeen != null));
            return hud;
        }

        /// <summary>GTA6Hud's money row stays up this frame.</summary>
        public static void ShowMoney()
        {
            try
            {
                object hud = MoneyHud();
                if (hud != null && _cashFor != null && (float)_cashFor.GetValue(hud) < 0.25f) _cashFor.SetValue(hud, 0.25f);
            }
            catch { }
        }

        /// <summary>GTA6Hud's money row greys: what's selected costs more than the player has.</summary>
        public static void MoneyShort()
        {
            try { if (MoneyHud() != null) _promptSeen?.Invoke("BUY", false); }
            catch { }
        }

        internal static T Bind<T>(object target, MethodInfo m) where T : class
        {
            if (m == null) return null;
            try { return (T)(object)(m.IsStatic ? Delegate.CreateDelegate(typeof(T), m) : Delegate.CreateDelegate(typeof(T), target, m)); }
            catch { return null; }
        }
    }
}
