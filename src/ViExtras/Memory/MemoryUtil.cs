using System;
using System.Collections.Generic;
using System.Reflection;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace ViExtras.NpcMemory
{
    /// <summary>
    /// um_memory/client/util.lua: who a ped is, where, what you look like, sight,
    /// speech. Same natives as the Lua, through Function.Call, so they behave the
    /// same; single-player differences are marked.
    /// </summary>
    internal static class UM
    {
        public static readonly Random Rng = new Random();

        /// <summary>GetGameTimer(): stops while the game is paused, as the Lua timers did.</summary>
        public static int Now => _inTick ? _tickNow : Game.GameTime;

        public static Ped Player => _inTick ? _tickPlayer : Game.Player.Character;

        // Memory's tick asks for both hundreds of times (a ped at a time, in IsPerson),
        // and neither changes within it (nothing in it waits a frame): read once at its
        // start, and live again outside it (key presses, other scripts' calls).
        private static bool _inTick;
        private static int _tickNow;
        private static Ped _tickPlayer;

        internal static void BeginTick(Ped player)
        {
            _tickPlayer = player;
            _tickNow = Game.GameTime;
            _inTick = true;
        }

        internal static void EndTick()
        {
            _inTick = false;
            _tickPlayer = null;
        }

        public static void Debug(string text)
        {
            if (MemCfg.Debug) Log.Write("Memory", text);
        }

        public static T Pick<T>(T[] list) => list == null || list.Length == 0 ? default(T) : list[Rng.Next(list.Length)];

        /// <summary>math.random(100): 1..100.</summary>
        public static int Roll() => Rng.Next(1, 101);

        public static uint ModelOf(Ped ped) => (uint)ped.Model.Hash;

        // ---- who is this ped? ---------------------------------------------------------

        // Gang and criminal ped types, which honor (and so this) treats as fair game.
        private static readonly HashSet<int> GangPedTypes = new HashSet<int> { 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 22 };

        // GTA6Hud runs its shop and its store hold-up on these (GTA6Hud ClerkModels).
        private static readonly HashSet<int> ClerkModels = new HashSet<int>
        {
            Game.GenerateHash("mp_m_shopkeep_01"), Game.GenerateHash("s_m_y_ammucity_01"), Game.GenerateHash("s_m_m_ammucountry"),
        };

        public static int PedType(Ped ped) => Function.Call<int>(Hash.GET_PED_TYPE, ped);

        public static void Temperament(Ped ped, out Temper temper, out PedClass cls)
        {
            temper = Temper.Average;
            cls = PedClass.Common;
            if (MemoryData.Temperaments.TryGetValue(ModelOf(ped), out KeyValuePair<Temper, PedClass> t))
            {
                temper = t.Key;
                cls = t.Value;
            }
            if (GangPedTypes.Contains(PedType(ped))) cls = PedClass.Gang;
            if (IsCop(ped)) cls = PedClass.Law;
        }

        public static Temper TemperOf(Ped ped)
        {
            Temperament(ped, out Temper t, out _);
            return t;
        }

        public static bool IsCop(Ped ped)
        {
            int type = PedType(ped);
            if (type == 6 || type == 27) return true;
            return MemoryData.CopModels.Contains(ModelOf(ped));
        }

        public static bool IsGang(Ped ped)
        {
            Temperament(ped, out _, out PedClass cls);
            return cls == PedClass.Gang;
        }

        public static bool Alive(Ped ped) =>
            ped != null && ped.Exists() && !Function.Call<bool>(Hash.IS_PED_DEAD_OR_DYING, ped, true);

        /// <summary>
        /// A living, non-player human this may deal with. Single player also
        /// leaves out the other protagonists, GTA6Hud's shop clerks, and anyone
        /// a script owns (a mission entity: story and stranger characters,
        /// GTA6Hud's patrols and robbery crowds), so nothing here re-tasks them.
        /// </summary>
        public static bool IsPerson(Ped ped) => IsHuman(ped) && !Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, ped);

        /// <summary>IsPerson, but someone a script owns (beta 9's [Memory] TalkToScriptPeds can greet them, nothing more).</summary>
        public static bool IsScriptPerson(Ped ped) => IsHuman(ped) && Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, ped);

        /// <summary>IsPerson without the script-owned check.</summary>
        private static bool IsHuman(Ped ped)
        {
            if (!Alive(ped) || ped == Player || ped.IsPlayer) return false;
            if (!Function.Call<bool>(Hash.IS_PED_HUMAN, ped)) return false;
            int type = PedType(ped);
            if (type == 0 || type == 1 || type == 2 || type == 3) return false;
            if (ClerkModels.Contains(ped.Model.Hash)) return false;
            return true;
        }

        public static string WhyNotPerson(Ped ped)
        {
            if (!Alive(ped)) return "dead";
            if (ped == Player || ped.IsPlayer) return "the player";
            if (!Function.Call<bool>(Hash.IS_PED_HUMAN, ped)) return "not human";
            int type = PedType(ped);
            if (type == 0 || type == 1 || type == 2 || type == 3) return "a story character (ped type " + type + ")";
            if (ClerkModels.Contains(ped.Model.Hash)) return "a GTA6Hud shop clerk";
            if (Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, ped)) return "owned by a script (mission entity)";
            return null;
        }

        // ---- where, when, what you look like -----------------------------------------

        public static string ZoneCode(Vector3 c) => Function.Call<string>(Hash.GET_NAME_OF_ZONE, c.X, c.Y, c.Z) ?? "";

        /// <summary>The zone's code, display name and fenix-police region.</summary>
        public static string ZoneAt(Vector3 c, out string name, out string region)
        {
            string code = ZoneCode(c);
            if (MemoryData.Zones.TryGetValue(code, out KeyValuePair<string, string> z))
            {
                name = z.Key;
                region = z.Value;
            }
            else
            {
                name = code;
                region = "losSantos";
            }
            return code;
        }

        public static bool IsNight()
        {
            int h = Function.Call<int>(Hash.GET_CLOCK_HOURS);
            return h >= 22 || h < 5;
        }

        public static bool IsFemale(Ped ped) => !Function.Call<bool>(Hash.IS_PED_MALE, ped);

        /// <summary>
        /// A mask on: GTA6Hud's ViIsMasked (3.0, chain step 26), the one check its
        /// police, store clerks and MASKS tile use too. It counts the story masks in
        /// slot 9 in every colour, Michael's, Franklin's and Trevor's mask props
        /// (hockey, orc, pig, skull, ape, monkey, calavera), the online characters'
        /// slot 1, and GTA6Hud.ini [Masks] Extra. Without GTA6Hud (or an older one):
        /// the rule below. The story characters' slot 1 is the beard, never a mask.
        /// The player's masked state goes to ViExtras.log when it changes.
        /// </summary>
        public static bool IsMasked(Ped ped)
        {
            if (ped == null) return false;
            LookMask();
            bool masked;
            if (_hudMasked != null)
            {
                try { masked = _hudMasked(ped); }
                catch (Exception) { masked = OwnMask(ped); }
            }
            else masked = OwnMask(ped);
            if (ped.Handle == Game.Player.Character.Handle) LogMask(ped, masked);
            return masked;
        }

        private static bool OwnMask(Ped ped)
        {
            uint model = (uint)ped.Model.Hash;
            if (model == 0x705E61F2 || model == 0x9C9EFFD8)   // mp_m_freemode_01, mp_f_freemode_01
                return Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, ped, 1) > 0;
            return StoryMask(ped);
        }

        private static bool _maskLooked;
        private static Func<Ped, bool> _hudMasked;
        private static Func<Ped, string> _hudMaskWhy;
        private static int _maskLoggedModel;
        private static int _maskLogged = -1;   // -1 nothing logged yet, 0 no, 1 yes

        private static void LookMask()
        {
            if (_maskLooked) return;
            _maskLooked = true;
            const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    Type hud = asm.GetType("GTA6Hud.GTA6Hud", false);
                    if (hud == null) continue;
                    MethodInfo m = hud.GetMethod("ViIsMasked", Static, null, new[] { typeof(Ped) }, null);
                    MethodInfo w = hud.GetMethod("ViMaskWhy", Static, null, new[] { typeof(Ped) }, null);
                    if (m != null) _hudMasked = (Func<Ped, bool>)Delegate.CreateDelegate(typeof(Func<Ped, bool>), m);
                    if (w != null) _hudMaskWhy = (Func<Ped, string>)Delegate.CreateDelegate(typeof(Func<Ped, string>), w);
                    break;
                }
                catch (Exception) { }
            }
            Log.Write("Masks", _hudMasked != null ? "masked check: GTA6Hud's ViIsMasked" : "masked check: GTA6Hud's ViIsMasked not found, ViExtras' own (story masks in slot 9, online characters' slot 1)");
        }

        // One line when the player's masked state (or character) changes: the face slots, masked yes / no and why.
        private static void LogMask(Ped ped, bool masked)
        {
            int model = ped.Model.Hash;
            int now = masked ? 1 : 0;
            if (now == _maskLogged && model == _maskLoggedModel) return;
            _maskLogged = now;
            _maskLoggedModel = model;
            string why = null;
            if (_hudMaskWhy != null)
            {
                try { why = _hudMaskWhy(ped); }
                catch (Exception) { }
            }
            if (why == null)
            {
                int h = ped.Handle;
                why = "model 0x" + ((uint)model).ToString("X8")
                    + ", comp 1 " + Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, h, 1) + "." + Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, h, 1)
                    + ", comp 9 " + Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, h, 9) + "." + Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, h, 9)
                    + ", prop 0 " + Function.Call<int>(Hash.GET_PED_PROP_INDEX, h, 0) + "." + Function.Call<int>(Hash.GET_PED_PROP_TEXTURE_INDEX, h, 0)
                    + ", prop 1 " + Function.Call<int>(Hash.GET_PED_PROP_INDEX, h, 1) + "." + Function.Call<int>(Hash.GET_PED_PROP_TEXTURE_INDEX, h, 1)
                    + ": masked " + (masked ? "yes (ViExtras' own rule)" : "no (ViExtras' own rule)");
            }
            Log.Write("Masks", "player " + why);
        }

        /// <summary>One of Michael's, Franklin's or Trevor's masks in slot 9.</summary>
        public static bool StoryMask(Ped ped)
        {
            int d = Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, ped, 9);
            switch ((uint)ped.Model.Hash)
            {
                case 0x0D7114C9: return d == 8;              // Michael: the wrestler mask
                case 0x9B22DBAF: return d == 5;              // Franklin: the wrestler mask
                case 0x9B810FA2: return d >= 5 && d <= 7;    // Trevor: goggles and respirator, wrestler, monster
                default: return false;
            }
        }

        // GET_PED_HAIR_COLOR (0xE3DD5F2A84B42281), not named in SHVDN's list.
        private const Hash GetPedHairColor = (Hash)0xE3DD5F2A84B42281UL;

        /// <summary>
        /// GTA keeps no persistent NPCs, so a "person" is how they look plus
        /// where you met them: model, face, hair, top and legs (drawable and
        /// texture each), hair colour, zone.
        /// </summary>
        public static string Fingerprint(Ped ped, string zoneCode)
        {
            int D(int c) => Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, ped, c);
            int T(int c) => Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, ped, c);
            return ModelOf(ped).ToString("x") + ":" + D(0) + "." + T(0) + ":" + D(2) + "." + T(2) + ":" + D(3) + "." + T(3)
                + ":" + D(4) + "." + T(4) + ":" + Function.Call<int>(GetPedHairColor, ped) + "@" + zoneCode;
        }

        // ---- sight -----------------------------------------------------------------------

        /// <summary>Can `ped` see `target` from where it is facing? The expensive one.</summary>
        public static bool CanSee(Ped ped, Entity target) => Function.Call<bool>(Hash.HAS_ENTITY_CLEAR_LOS_TO_ENTITY_IN_FRONT, ped, target);

        public static bool HasLos(Entity a, Entity b) => Function.Call<bool>(Hash.HAS_ENTITY_CLEAR_LOS_TO_ENTITY, a, b, 17);

        /// <summary>Degrees between the camera's heading and the direction to `point`, on the ground.</summary>
        public static float AngleFromCamera(Vector3 origin, Vector3 point)
        {
            Vector3 rot = GameplayCamera.Rotation;
            double rx = rot.X * Math.PI / 180.0, rz = rot.Z * Math.PI / 180.0;
            double c = Math.Abs(Math.Cos(rx));
            double fx = -Math.Sin(rz) * c, fy = Math.Cos(rz) * c;
            double dx = point.X - origin.X, dy = point.Y - origin.Y;
            double len = Math.Sqrt(dx * dx + dy * dy), flen = Math.Sqrt(fx * fx + fy * fy);
            if (len < 0.001 || flen < 0.001) return 0f;
            double dot = (dx * fx + dy * fy) / (len * flen);
            return (float)(Math.Acos(Math.Max(-1.0, Math.Min(1.0, dot))) * 180.0 / Math.PI);
        }

        internal struct Near
        {
            public Ped Ped;
            public float Dist;
        }

        /// <summary>People within `radius` of `origin`, nearest first.</summary>
        public static List<Near> NearbyPeople(Vector3 origin, float radius, Func<Ped, float, bool> filter = null, bool scriptPeds = false)
        {
            var list = new List<Near>();
            foreach (Ped ped in World.GetNearbyPeds(origin, radius))
            {
                if (!(scriptPeds ? IsHuman(ped) : IsPerson(ped))) continue;
                float d = ped.Position.DistanceTo(origin);
                if (d <= radius && (filter == null || filter(ped, d))) list.Add(new Near { Ped = ped, Dist = d });
            }
            list.Sort((a, b) => a.Dist.CompareTo(b.Dist));
            return list;
        }

        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.X - b.X, dy = a.Y - b.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        // ---- speech and tasks ----------------------------------------------------------------

        /// <summary>NPC speech on top of their animation; silent unless NpcSpeech.</summary>
        public static void Say(Ped ped, string[] lines, string param = "SPEECH_PARAMS_FORCE")
        {
            if (!MemCfg.NpcSpeech || ped == null || !ped.Exists()) return;
            Function.Call(Hash.PLAY_PED_AMBIENT_SPEECH_NATIVE, ped, Pick(lines), param);
        }

        /// <summary>The player's own line, unless PlayerSpeech is off.</summary>
        public static void SayPlayer(string[] lines, string param = "SPEECH_PARAMS_FORCE")
        {
            Ped player = Player;
            if (!MemCfg.PlayerSpeech || player == null || !player.Exists()) return;
            _speechRequest++;
            string line = MemCfg.PlayerLinesVary ? NextLine(player, lines, null) : Pick(lines);
            if (line == null) return;
            if (!MemCfg.PlayerLinesTheyHave)
            {
                Function.Call(Hash.PLAY_PED_AMBIENT_SPEECH_NATIVE, player, line, param);
                return;
            }
            // the native takes four arguments (the last 0, as GTA6Hud passes it); with three the fourth was whatever
            // the previous native call left there
            Function.Call(Hash.PLAY_PED_AMBIENT_SPEECH_NATIVE, player, line, param, 0);
            if (WatchSpeech) CheckSpoke(player, line, 5, lines, param);
        }

        private static int _silentLogs, _speechRequest;
        private static bool WatchSpeech => _silentLogs < 8 || (MemCfg.KeepSpeechRetries && MemCfg.PlayerLinesVary);

        private static string _lastLine;
        private static readonly Dictionary<string, int> Misses = new Dictionary<string, int>();   // "model:line" -> times it didn't play

        private static bool Missing(Ped player, string line) =>
            Misses.TryGetValue(player.Model.Hash + ":" + line, out int n) && n >= 2;

        /// <summary>One of `lines` this voice has, not the one said last and not `not`; any of them when that leaves none.</summary>
        private static string NextLine(Ped player, string[] lines, string not)
        {
            if (lines == null || lines.Length == 0) return null;
            var pool = new List<string>(lines.Length);
            foreach (string l in lines)
                if (l != _lastLine && l != not && !Missing(player, l) && !pool.Contains(l)) pool.Add(l);
            if (pool.Count == 0)   // only the last one left: that again rather than nothing
                foreach (string l in lines)
                    if (l != not && !Missing(player, l) && !pool.Contains(l)) pool.Add(l);
            if (pool.Count == 0 && not != null) return null;   // nothing else to fall back on
            string line = pool.Count > 0 ? pool[Rng.Next(pool.Count)] : Pick(lines);
            _lastLine = line;
            return line;
        }

        private static void CheckSpoke(Ped player, string line, int looks, string[] lines, string param)
        {
            int request = _speechRequest;
            Later.Run(player, 200, () =>
            {
                if (!WatchSpeech || (MemCfg.KeepSpeechRetries && request != _speechRequest)) return;
                if (Function.Call<bool>(Hash.IS_ANY_SPEECH_PLAYING, player))
                {
                    if (MemCfg.KeepSpeechRetries) Misses.Remove(player.Model.Hash + ":" + line);
                    return;
                }
                if (looks > 1)
                {
                    CheckSpoke(player, line, looks - 1, lines, param);
                    return;
                }
                if (_silentLogs < 8)
                {
                    _silentLogs++;
                    Log.Write("Memory", "player line " + line + " didn't play (model 0x" + ((uint)player.Model.Hash).ToString("X8")
                    + "): no such line in this voice, or no voice");
                }
                if (!MemCfg.PlayerLinesVary) return;
                string key = player.Model.Hash + ":" + line;
                Misses[key] = (Misses.TryGetValue(key, out int n) ? n : 0) + 1;
                // said nothing: another line from the same list now, once (its own miss is counted, with no third try)
                string other = lines != null ? NextLine(player, lines, line) : null;
                // A short line missed by sampling must not permanently exhaust the fallback pool.
                if (other == null && lines != null && MemCfg.KeepSpeechRetries)
                    foreach (string candidate in lines)
                        if (!string.IsNullOrEmpty(candidate) && candidate != line) { other = candidate; break; }
                if (other == null || other == line) return;
                Function.Call(Hash.PLAY_PED_AMBIENT_SPEECH_NATIVE, player, other, param, 0);
                if (WatchSpeech) CheckSpoke(player, other, 5, null, param);
            });
        }

        public static bool Fleeing(Ped ped) => Function.Call<bool>(Hash.IS_PED_FLEEING, ped);
        public static bool InCombatWith(Ped ped, Ped target) => Function.Call<bool>(Hash.IS_PED_IN_COMBAT, ped, target);
        public static bool InScenario(Ped ped) => Function.Call<bool>(Hash.IS_PED_USING_ANY_SCENARIO, ped);
        public static bool InVehicle(Ped ped) => Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, ped, false);
        public static bool Armed(Ped ped, int flags) => Function.Call<bool>(Hash.IS_PED_ARMED, ped, flags);

        public static void TurnTo(Ped ped, Entity target, int ms) => Function.Call(Hash.TASK_TURN_PED_TO_FACE_ENTITY, ped, target, ms);
        public static void LookAt(Ped ped, Entity target, int ms) => Function.Call(Hash.TASK_LOOK_AT_ENTITY, ped, target, ms, 0, 2);
        public static void Flee(Ped ped, Ped from, float dist, int ms) => Function.Call(Hash.TASK_SMART_FLEE_PED, ped, from, dist, ms, false, false);
        public static void ClearTasks(Ped ped) => Function.Call(Hash.CLEAR_PED_TASKS, ped);
        public static void Combat(Ped ped, Ped target) => Function.Call(Hash.TASK_COMBAT_PED, ped, target, 0, 16);

        public static int Wanted => Game.Player.Wanted.WantedLevel;
    }

    /// <summary>SetTimeout / UM.later: run `fn` after `ms` only if `ped` still exists and is alive.</summary>
    internal static class Later
    {
        private sealed class Item
        {
            public int Due;
            public Ped Ped;
            public Action Fn;
        }

        private static readonly List<Item> Items = new List<Item>();

        public static void Run(Ped ped, int ms, Action fn) => Items.Add(new Item { Due = UM.Now + ms, Ped = ped, Fn = fn });

        public static void Tick()
        {
            if (Items.Count == 0) return;
            int now = UM.Now;
            var due = new List<Item>();
            for (int i = Items.Count - 1; i >= 0; i--)
            {
                if (now < Items[i].Due) continue;
                due.Add(Items[i]);
                Items.RemoveAt(i);
            }
            for (int i = due.Count - 1; i >= 0; i--)
            {
                Item it = due[i];
                if (!UM.Alive(it.Ped)) continue;
                try { it.Fn(); }
                catch (Exception ex) { Log.Write("Memory", "later: " + ex.Message); }
            }
        }

        public static void Clear() => Items.Clear();
    }

    /// <summary>
    /// Where um_memory spoke to the player: vice_hud's feed, qbx_core's notify.
    /// Neither exists here, so this is the Lua's own last resort
    /// (Integr.notify): the game's feed, with vice_hud's {braces} taken out.
    /// GTA6Hud posts its own notices to the same feed.
    /// </summary>
    internal static class MemoryUi
    {
        public static void Notify(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            ViExtras.Feed.Post(text.Replace("{", "").Replace("}", "").Replace("**", ""));
        }

        public static void Feed(string text) => Notify(text);
    }

    /// <summary>
    /// What this needs to know about the other scripts, read by reflection so the
    /// build needs none of them: GTA6Hud's [Interactions] NpcConversations, and
    /// whether the binoculars or the crash cam (this assembly) have the screen.
    /// </summary>
    internal static class OtherScripts
    {
        private static bool _looked;
        private static FieldInfo _npcConversations;
        private static PropertyInfo _binoculars, _crashCam;

        private static void Look()
        {
            if (_looked) return;
            _looked = true;
            const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    Type r = asm.GetType("GTA6Hud.Ref", false);
                    if (r != null) _npcConversations = r.GetField("NpcConversationsEnabled", Static);
                }
                catch { }
            }
            try
            {
                Assembly me = typeof(OtherScripts).Assembly;
                _binoculars = me.GetType("ViExtras.Binoculars", false)?.GetProperty("IsActive", Static);
                _crashCam = me.GetType("ViExtras.CrashCam", false)?.GetProperty("IsPlaying", Static);
            }
            catch { }
        }

        /// <summary>GTA6Hud.ini [Interactions] NpcConversations, as GTA6Hud read it.</summary>
        public static bool NpcConversations
        {
            get
            {
                Look();
                try { return _npcConversations != null && (bool)_npcConversations.GetValue(null); }
                catch { return false; }
            }
        }

        public static bool ScreenTaken
        {
            get
            {
                Look();
                try
                {
                    return (_binoculars != null && (bool)_binoculars.GetValue(null))
                        || (_crashCam != null && (bool)_crashCam.GetValue(null));
                }
                catch { return false; }
            }
        }
    }
}
