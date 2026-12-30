using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;

namespace ViExtras.NpcMemory
{
    /// <summary>
    /// um_memory/client/interact.lua: RDR2's Greet / Antagonize, walk-up style.
    /// Get close to someone and look at them and the prompt comes up on them.
    ///
    ///   Greet       a wave, salute, thumbs-up or peace sign; close up to someone
    ///               who likes you, a handshake, fist bump or high five, and a hug
    ///               for a real friend. They answer by mood. Hidden for someone
    ///               you've just antagonized.
    ///   Antagonize  escalates on the same person: bump, feint, shadow-box. Brave
    ///               people and gangs square up and swing; timid ones run. Cops
    ///               warn you twice, then it's obstruction.
    ///   Defuse      replaces Greet while they're squaring up. Always works before
    ///               blows land; mid-fight it's a chance.
    ///   Intimidate  on the witness running to report you.
    ///
    /// On FiveM these were osm-target options on vice_hud's world prompt; with no
    /// target system um_memory fell back to its own prompt and keys, and that
    /// fallback is what this is: the nearest person inside the range and the
    /// camera cone, in line of sight, drawn on vice_hud's world prompt at their
    /// head. Honor is paid the RDR2 way (HonorApi.Report) and priced by Honor.
    /// </summary>
    internal static class Interact
    {
        private const int HeadBone = 31086;
        private static readonly Vector3 HeadOffset = new Vector3(0f, 0f, 0.35f);

        // vice_hud style.css #world-actions, --wa-scale 0.7, in canvas px (1cqh = 10.8):
        private const float WaScale = 0.7f;
        private const float ButtonToWord = 0.8f * 10.8f * WaScale;   // .wa-row gap 0.8cqh
        private const float RowGap = 0.9f * 10.8f * WaScale;         // #world-actions gap 0.9cqh
        private const float CompactDistance = 1.5003f;                  // client_overlays.lua WA_COMPACT_DISTANCE

        private static int _nextPlayerAct;
        private static int _nextScan;
        private static Ped _target;
        private static bool _aimWas;
        private static int _focusLogs;   // the first few focus presses of a session are logged, no more
        private static int _nextLook;
        private static readonly List<Option> _options = new List<Option>();
        private static bool _greetPressed, _antagonizePressed;

        private enum Verb { Greet, Defuse, Antagonize, Intimidate }

        private struct Option
        {
            public Verb Verb;
            public string Label;
            public bool First;   // on the first key (Greet's), or the second (Antagonize's)
        }

        /// <summary>The prompt is up on someone (other ports can stand their own greet down).</summary>
        public static bool PromptUp => _target != null;

        // Windows repeats KeyDown while a key is held: one press is one action, as on FiveM's key
        // mapping (holding U used to escalate Antagonize to a fight in seconds).
        private static readonly HashSet<Keys> Held = new HashSet<Keys>();

        public static void OnKeyDown(Keys key)
        {
            if (!Held.Add(key)) return;
            if (!MemCfg.Interact) return;
            if (MemCfg.GreetKey != Keys.None && key == MemCfg.GreetKey) _greetPressed = true;
            if (MemCfg.AntagonizeKey != Keys.None && key == MemCfg.AntagonizeKey) _antagonizePressed = true;
        }

        public static void OnKeyUp(Keys key) => Held.Remove(key);

        // ---- who can be talked to ------------------------------------------------------

        private static bool AimHeld()
        {
            // TalkFromVehicle: in a vehicle LT is the brake, so the focus is the vehicle's own aim (the driver's RMB / LB,
            // a passenger's RMB / LT)
            if (MemCfg.TalkFromVehicle && UM.InVehicle(UM.Player))
            {
                int c = Driving(UM.Player) ? 68 : 91;
                return Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, c) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, c)
                    || (!Glyphs.UsingPad && Game.IsKeyPressed(Keys.RButton));
            }
            return Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, 25) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 25)
                || (!Glyphs.UsingPad && Game.IsKeyPressed(Keys.RButton));
        }

        // ---- TalkFromVehicle (beta 9, Chill; off unless set) -----------------------------------------------
        // From a car or bike at walking pace or stopped, holding the vehicle's aim: no gestures, shoves or handshakes from
        // a seat, only words. Never in boats, aircraft or trains.
        private const float VehicleReach = 1.5f;   // the car's half width on top of Range

        private static bool Driving(Ped player)
        {
            Vehicle v = player.CurrentVehicle;
            return v != null && v.Exists() && Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, v, -1, false) == player.Handle;
        }

        private static bool VehicleTalkOk(Ped player)
        {
            if (!MemCfg.TalkFromVehicle || !MemCfg.HoldAim) return false;
            Vehicle v = player.CurrentVehicle;
            if (v == null || !v.Exists()) return false;
            int cls = Function.Call<int>(Hash.GET_VEHICLE_CLASS, v);
            if (cls == 14 || cls == 15 || cls == 16 || cls == 21) return false;   // boats, helicopters, planes, trains
            return Function.Call<float>(Hash.GET_ENTITY_SPEED, v) <= MemCfg.VehicleTalkSpeed;
        }

        private static float RangeFor(Ped player) => MemCfg.Range + (MemCfg.TalkFromVehicle && UM.InVehicle(player) ? VehicleReach : 0f);

        /// <summary>
        /// GTA6Hud's own stranger talk (hold aim on someone, then GREET / TAUNT)
        /// has the person while aim is held: this prompt stands aside.
        /// With HoldAim (RDR2's focus) the aim button is this prompt's own and GTA6Hud's talk can't start (its aim is held
        /// off while focusing), so it never stands aside then: else with NpcConversations on no prompt would ever show.
        /// </summary>
        private static bool YieldToGta6Hud() => !MemCfg.HoldAim && MemCfg.YieldToConversations && OtherScripts.NpcConversations && AimHeld();

        public static bool PlayerCanInteract(Ped player) => WhyPlayerCant(player) == null;

        private static string WhyPlayerCant(Ped player)
        {
            if (UM.InVehicle(player) && !VehicleTalkOk(player)) return "in a vehicle";
            if (Function.Call<bool>(Hash.IS_PED_DEAD_OR_DYING, player, true)) return "dead";
            if (Function.Call<bool>(Hash.IS_PED_RAGDOLL, player) || Function.Call<bool>(Hash.IS_PED_SWIMMING, player)) return "ragdoll or swimming";
            if (Function.Call<bool>(Hash.IS_PED_CLIMBING, player) || Function.Call<bool>(Hash.IS_PED_CUFFED, player)) return "climbing or cuffed";
            // with HoldAim the prompt rides on aim held empty-handed; a gun out and aimed is a threat, not a hello
            if (Function.Call<bool>(Hash.IS_PLAYER_FREE_AIMING, Game.Player)
                && !(MemCfg.HoldAim && !Function.Call<bool>(Hash.IS_PED_ARMED, player, 4))) return "aiming a gun";
            if (Function.Call<bool>(Hash.IS_PED_RUNNING_MOBILE_PHONE_TASK, player)) return "on the phone";
            // walk-up (not HoldAim): a gun in hand waits for a holster, unless ShowWithGunOut
            if (!MemCfg.HoldAim && !MemCfg.ShowWithGunOut && Function.Call<bool>(Hash.IS_PED_ARMED, player, 4)) return "a gun in hand";
            if (HudBridge.Paused || ScreenCover.Covered || HudBridge.Busy || HudBridge.HudMenuOpen || OtherScripts.ScreenTaken) return "the screen is taken (menu, pause, binoculars...)";
            return null;
        }

        /// <summary>
        /// Cops can be greeted and antagonized (MemCfg.Cops), except while you're
        /// wanted: then GTA6Hud's police have them, and its SURRENDER is on them.
        /// </summary>
        private static bool Eligible(Ped ped)
        {
            if (UM.InVehicle(ped)) return false;
            if (UM.IsCop(ped)) return MemCfg.Cops && UM.Wanted == 0;
            return true;
        }

        /// <summary>TalkToScriptPeds: someone a script owns (the dog walkers, other mods' people) gets Greet only, answered with a look and a word.</summary>
        private static bool ScriptPed(Ped ped) => MemCfg.TalkToScriptPeds && UM.IsScriptPerson(ped);

        private static bool CanTalk(Ped ped) =>
            (UM.IsPerson(ped) || ScriptPed(ped)) && Eligible(ped) && !Witness.IsWitness(ped) && PlayerCanInteract(UM.Player);

        private static bool CanIntimidate(Ped ped) =>
            MemCfg.IntimidatePrompt && Witness.IsWitness(ped) && UM.IsPerson(ped) && PlayerCanInteract(UM.Player);

        private static bool AntagonizedRecently(Ped ped)
        {
            Person r = Mem.Peek(ped);
            return r != null && r.Antagonized && UM.Now - r.AntagonizedAt < MemCfg.HideGreetAfterAntagonizeMs;
        }

        private static bool CanGreet(Ped ped) => CanTalk(ped) && !Attitude.IsHostile(ped) && !AntagonizedRecently(ped);

        private static bool CanDefuse(Ped ped) =>
            CanTalk(ped) && !ScriptPed(ped)
            && (Attitude.IsHostile(ped) || (MemCfg.DefuseWhenAngry && AntagonizedRecently(ped) && !UM.IsCop(ped)));   // a cop's warnings still lead to obstruction

        /// <summary>Actually trading blows with you (not just squaring up).</summary>
        private static bool Fighting(Ped ped) => ped != null && ped.Exists() && UM.InCombatWith(ped, UM.Player);

        /// <summary>
        /// TalkWhileWanted = False (beta 11): with stars up there's no Greet or Antagonize for anyone. What's left is
        /// Defuse on someone squaring up to or fighting you (never a cop: Eligible) and Intimidate on the witness.
        /// </summary>
        private static bool WantedSilence() => !MemCfg.TalkWhileWanted && UM.Wanted > 0
            && !(MemCfg.TalkDuringSearch && Function.Call<bool>(Hash.ARE_PLAYER_STARS_GREYED_OUT, Game.Player));

        // ---- shared bits ---------------------------------------------------------------------

        /// <summary>Player and per-person cooldowns; the person's record when allowed.</summary>
        private static Person Ready(Ped ped)
        {
            int now = UM.Now;
            if (now < _nextPlayerAct) return null;
            Person r = Mem.Of(ped);
            if (now < r.NextAct) return null;
            _nextPlayerAct = now + MemCfg.PlayerCooldownMs;
            r.NextAct = now + MemCfg.PedCooldownMs;
            return r;
        }

        /// <summary>RDR2 only plays your gesture unarmed, at walking pace, roughly facing them.</summary>
        private static bool CanGesture(Ped player, Ped ped)
        {
            if (UM.InVehicle(player)) return false;   // TalkFromVehicle: words only from a seat
            if (UM.Armed(player, 7) || Function.Call<float>(Hash.GET_ENTITY_SPEED, player) > 2.5f) return false;
            Vector3 fwd = Function.Call<Vector3>(Hash.GET_ENTITY_FORWARD_VECTOR, player);
            Vector3 to = ped.Position - player.Position;
            float len = (float)Math.Sqrt(to.X * to.X + to.Y * to.Y);
            if (len < 0.01f) return true;
            return (fwd.X * to.X + fwd.Y * to.Y) / len >= 0f; // within 90 degrees
        }

        private static int Gesture(Ped player, Ped ped, string[] names) => CanGesture(player, ped) ? Anims.Play(player, names) : 0;

        // PlayerLinesTheyHave: lines all three voices have, male or female by who you speak to
        private static string[] GreetLines(Ped ped) =>
            !MemCfg.PlayerLinesTheyHave ? MemCfg.PlayerLinesGreet
            : UM.IsFemale(ped) ? MemCfg.PlayerLinesGreetFemale : MemCfg.PlayerLinesGreetMale;

        private static string[] AntagonizeLines(Ped ped, int stage) =>
            !MemCfg.PlayerLinesTheyHave ? MemCfg.PlayerLinesAntagonize[stage]
            : (UM.IsFemale(ped) ? MemCfg.PlayerLinesAntagonizeFemale : MemCfg.PlayerLinesAntagonizeMale)[stage];

        // RDR2's honor rule (short_update func_753/754): each person counts once;
        // 3 different people within the window pays one tick; greeting and
        // antagonizing reset each other's streak; cops, gangs and criminals never count.
        private static string _streakKind;
        private static readonly List<int> _streakTimes = new List<int>();

        private static void HonorStreak(string kind, Ped ped, Person r)
        {
            if (UM.IsCop(ped) || UM.IsGang(ped)) return;
            if (!r.HonorCounted.Add(kind)) return;

            if (_streakKind != kind)
            {
                _streakKind = kind;
                _streakTimes.Clear();
            }
            int now = UM.Now;
            _streakTimes.RemoveAll(t => now - t > MemCfg.HonorStreakWindowMs);
            _streakTimes.Add(now);

            if (_streakTimes.Count >= MemCfg.HonorStreakCount)
            {
                _streakTimes.Clear();
                if (MemCfg.ReportHonor)
                {
                    bool applied = HonorApi.Report(kind == "greet" ? "greet_npc" : "antagonize_npc");
                    UM.Debug("honor " + kind + " streak reported, applied=" + applied);
                }
            }
        }

        /// <summary>Back to whatever an ambient ped does, unless they've since decided to run or fight.</summary>
        public static void Release(Ped ped, int ms)
        {
            Later.Run(ped, ms, () =>
            {
                if (UM.Fleeing(ped) || UM.InCombatWith(ped, UM.Player) || UM.InScenario(ped)) return;
                Function.Call(Hash.TASK_WANDER_STANDARD, ped, 10f, 10);
            });
        }

        public static void TurnTo(Ped ped, int ms)
        {
            if (UM.InScenario(ped)) UM.LookAt(ped, UM.Player, ms);
            else UM.TurnTo(ped, UM.Player, ms);
        }

        private static void StartFight(Ped ped, PedClass cls)
        {
            Person r = Mem.Of(ped);
            r.HostileUntil = UM.Now + 60000;
            UM.ClearTasks(ped);
            Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 5, true);   // fight armed peds even when unarmed
            Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 46, true);  // always fight, never flee
            Function.Call(Hash.SET_PED_FLEE_ATTRIBUTES, ped, 0, false);
            if (cls == PedClass.Gang && UM.Roll() <= MemCfg.GangWeaponChance)
                Function.Call(Hash.GIVE_WEAPON_TO_PED, ped, Game.GenerateHash(UM.Pick(MemCfg.GangWeapons)), 24, false, true);
            UM.Say(ped, MemCfg.LinesChallenge, "SPEECH_PARAMS_FORCE_SHOUTED");
            UM.Combat(ped, UM.Player);
            Function.Call(Hash.SET_PED_KEEP_TASK, ped, true);
            // DefuseInFights: the wait left by the Antagonize that started this (PedCooldownMs) swallowed Defuse for the
            // fight's first seconds, with nothing to show for the press
            if (MemCfg.DefuseInFights && r.NextAct > UM.Now) r.NextAct = UM.Now;
        }

        private static void SquareUp(Ped ped)
        {
            Person r = Mem.Of(ped);
            r.HostileUntil = UM.Now + 45000;
            TurnTo(ped, 2500);
            Later.Run(ped, 400, () => Anims.React(ped, "squareUp"));
        }

        private static void StandDown(Ped ped)
        {
            Person r = Mem.Of(ped);
            r.HostileUntil = 0;
            r.Stage = 0;
            Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 46, false);
            Function.Call(Hash.SET_PED_KEEP_TASK, ped, false);
            UM.ClearTasks(ped);
        }

        private static void Flee(Ped ped, float dist, int ms = -1)
        {
            UM.ClearTasks(ped);
            UM.Flee(ped, UM.Player, dist, ms);
        }

        // ---- cops ------------------------------------------------------------------------------
        // The Lua's "The officer knows exactly who you are" and the recognition
        // bump came from um_memory's police notoriety, which GTA6Hud's police
        // memory replaces here; the rest is as it was.

        private static void CopGreet(Ped ped, string band)
        {
            TurnTo(ped, 1500);
            if (band == Attitude.Warm || band == Attitude.Polite)
            {
                Anims.React(ped, "greetPolite");
                UM.Say(ped, MemCfg.LinesPolite);
            }
            else
            {
                Anims.React(ped, "greetCold");
                UM.Say(ped, MemCfg.LinesCold);
            }
            Release(ped, 2500);
        }

        private static void CopAntagonized(Ped ped, int stage)
        {
            Person r = Mem.Of(ped);
            TurnTo(ped, 2000);

            if (stage == 1)
            {
                Anims.React(ped, "copWarn");
                UM.Say(ped, MemCfg.LinesCopWarn);
            }
            else if (stage == 2)
            {
                Anims.React(ped, "copWarn");
                UM.Say(ped, MemCfg.LinesInsult);
                MemoryUi.Notify("Push it any further and you're going in.");
            }
            else
            {
                r.Stage = 0;
                Anims.React(ped, "copKnowsYou");
                UM.Say(ped, MemCfg.LinesCopSpot, "SPEECH_PARAMS_FORCE_SHOUTED");
                Law.RaiseWanted(MemCfg.CopObstructionStars);
                return;
            }
            Release(ped, 3000);
        }

        // ---- greet ------------------------------------------------------------------------------

        private static void Greet(Ped ped)
        {
            if (!CanGreet(ped) || WantedSilence()) return;
            Person r = Ready(ped);
            if (r == null) return;

            Ped player = UM.Player;
            Attitude.Of(ped, out string band, out Temper temper, out PedClass cls);
            bool remembered = r.Remembered;
            float priorOpinion = r.Opinion;
            int flags = r.Flags;
            HonorStreak("greet", ped, r);
            UM.SayPlayer(GreetLines(ped));
            bool script = ScriptPed(ped);

            // Someone who likes you, close up and not busy, takes your hand.
            int paired = 0;
            if (!script && band == Attitude.Warm && cls != PedClass.Law && !UM.InScenario(ped) && CanGesture(player, ped))
                paired = Anims.Paired(player, ped, UM.Pick(r.Opinion >= 60f ? MemCfg.PlayerGreetFriend : MemCfg.PlayerGreetPaired));

            if (paired > 0)
            {
                if (remembered && priorOpinion >= 20f) MemoryUi.Notify("They remember you. Good to see you again.");
                Release(ped, paired + 300);
            }
            else
            {
                Gesture(player, ped, MemCfg.PlayerGreet);
                Later.Run(ped, MemCfg.ReactDelayMs, () =>
                {
                    if (script)
                    {
                        // someone a script runs: a look and a word, nothing that takes them off what they're doing
                        UM.LookAt(ped, UM.Player, 2000);
                        UM.Say(ped, band == Attitude.Warm ? MemCfg.LinesWarm : band == Attitude.Polite ? MemCfg.LinesPolite
                            : band == Attitude.Cold ? MemCfg.LinesCold : MemCfg.LinesInsult);
                        return;
                    }
                    if (cls == PedClass.Law)
                    {
                        CopGreet(ped, band);
                        return;
                    }

                    if (band == Attitude.Warm)
                    {
                        TurnTo(ped, 1500);
                        Anims.React(ped, remembered && priorOpinion >= 25f ? "greetFriend" : "greetWarm");
                        UM.Say(ped, MemCfg.LinesWarm);
                        if (remembered && priorOpinion >= 20f) MemoryUi.Notify("They remember you. Good to see you again.");
                        Release(ped, 2800);
                    }
                    else if (band == Attitude.Polite)
                    {
                        TurnTo(ped, 1000);
                        Anims.React(ped, "greetPolite");
                        UM.Say(ped, MemCfg.LinesPolite);
                        Release(ped, 2000);
                    }
                    else if (band == Attitude.Cold)
                    {
                        UM.LookAt(ped, UM.Player, 1500);
                        Anims.React(ped, "greetCold");
                        UM.Say(ped, MemCfg.LinesCold);
                    }
                    else if (temper == Temper.Timid)
                    {
                        Anims.Play(ped, "startle");
                        UM.Say(ped, MemCfg.LinesScared);
                        Later.Run(ped, 1200, () => Flee(ped, 25f, 6000));
                    }
                    else
                    {
                        TurnTo(ped, 1200);
                        Anims.React(ped, "greetHostile");
                        UM.Say(ped, MemCfg.LinesInsult);
                        Release(ped, 3000);
                    }

                    if (band == Attitude.Hostile && remembered && (flags & MemCfg.AllCrimeFlags) != 0)
                        MemoryUi.Notify("They remember what you did.");
                });
            }

            float delta = MemCfg.OpinionGreet;
            if (band == Attitude.Hostile) delta = (float)Math.Floor(delta / 2f);
            Mem.Touch(ped, delta);
            Mem.AddZoneVia(ped, "greet");
        }

        // ---- antagonize: bump, feint, shadow-box ----------------------------------------------

        private static void Bumped(Ped ped, Temper temper, PedClass cls)
        {
            Ped player = UM.Player;
            Anims.Shoved(ped, player);
            Later.Run(ped, 1200, () =>
            {
                if (temper == Temper.Timid)
                {
                    Anims.React(ped, "shovedTimid");
                    UM.Say(ped, MemCfg.LinesScared);
                    Later.Run(ped, 1300, () => Flee(ped, 15f, 4000));
                }
                else if (temper == Temper.Brave || cls == PedClass.Gang)
                {
                    TurnTo(ped, 1200);
                    // Some shove you straight back.
                    if (UM.Roll() <= 40 && ped.Position.DistanceTo(player.Position) <= 1.6f)
                    {
                        Anims.Play(ped, "shove");
                        Later.Run(player, 350, () => Anims.Shoved(player, ped));
                    }
                    else
                    {
                        Anims.React(ped, "shovedBrave");
                    }
                    UM.Say(ped, MemCfg.LinesInsult);
                    Release(ped, 3000);
                }
                else
                {
                    TurnTo(ped, 1200);
                    Anims.React(ped, "shovedAverage");
                    UM.Say(ped, MemCfg.LinesInsult);
                    Release(ped, 2500);
                }
            });
        }

        private static void Feinted(Ped ped, Temper temper, float score, PedClass cls, int stage)
        {
            if (temper == Temper.Timid)
            {
                Anims.React(ped, "feintTimid");
                UM.Say(ped, MemCfg.LinesScared, "SPEECH_PARAMS_FORCE_SHOUTED");
                Later.Run(ped, 1500, () => Flee(ped, 80f));
            }
            // AntagonizeEndsInFight (beta 11): the second push makes an ordinary person square up too; before, only the
            // brave, gangs and people who already disliked you did, and the rest flinched and walked off
            else if (temper == Temper.Brave || cls == PedClass.Gang || score < -20f || (MemCfg.AntagonizeEndsInFight && stage >= 2))
            {
                Anims.React(ped, "feintBrave");
                UM.Say(ped, MemCfg.LinesChallenge, "SPEECH_PARAMS_FORCE_SHOUTED");
                SquareUp(ped);
            }
            else
            {
                Anims.React(ped, "feintAverage");
                UM.Say(ped, MemCfg.LinesScared);
                Later.Run(ped, 1500, () =>
                {
                    Anims.React(ped, "shovedAverage");
                    Release(ped, 2000);
                });
            }
        }

        private static void ShadowBoxed(Ped ped, Temper temper, float score, PedClass cls)
        {
            // AntagonizeEndsInFight (beta 11): the third push is a fight with anyone who isn't timid; before, an ordinary
            // person only fought if they already disliked you (score under -20) and ran otherwise
            bool fights = temper == Temper.Brave || cls == PedClass.Gang
                || (temper == Temper.Average && (score < -20f || MemCfg.AntagonizeEndsInFight));
            if (fights)
            {
                Anims.React(ped, "squareUp");
                Later.Run(ped, 900, () => StartFight(ped, cls));
            }
            else if (temper == Temper.Timid)
            {
                UM.ClearTasks(ped);
                Function.Call(Hash.TASK_COWER, ped, 4000);
                UM.Say(ped, MemCfg.LinesScared, "SPEECH_PARAMS_FORCE_SHOUTED");
                Later.Run(ped, 4200, () => Flee(ped, 120f));
            }
            else
            {
                Anims.Play(ped, "startle");
                Later.Run(ped, 1300, () => Function.Call(Hash.TASK_REACT_AND_FLEE_PED, ped, UM.Player));
            }
        }

        private static void Antagonize(Ped ped)
        {
            if (!CanTalk(ped) || ScriptPed(ped) || WantedSilence()) return;
            Person r = Ready(ped);
            if (r == null) return;

            Ped player = UM.Player;
            int now = UM.Now;
            if (now - r.StageAt > MemCfg.StageResetMs) r.Stage = 0;
            r.Stage = Math.Min(r.Stage + 1, 3);
            r.StageAt = now;
            r.Antagonized = true;
            r.AntagonizedAt = now;
            int stage = r.Stage;
            float score = Attitude.Of(ped, out _, out Temper temper, out PedClass cls);

            // Stage 1 is a shoulder bump, which needs them within arm's reach;
            // from further off it's a taunt instead.
            // (never from a vehicle seat: TalkFromVehicle)
            bool close = !UM.InVehicle(player) && player.Position.DistanceTo(ped.Position) <= 1.6f;
            if (stage == 1 && close && CanGesture(player, ped)) Anims.Play(player, MemCfg.PlayerAntagonize[1]);
            else Gesture(player, ped, MemCfg.PlayerAntagonize[stage == 1 ? 2 : stage]);

            HonorStreak("antagonize", ped, r);
            UM.SayPlayer(AntagonizeLines(ped, stage), stage == 3 ? "SPEECH_PARAMS_FORCE_SHOUTED" : "SPEECH_PARAMS_FORCE");
            Mem.Touch(ped, MemCfg.OpinionAntagonize);
            Mem.AddZoneVia(ped, "antagonize");
            Ambient.WatchLeave(ped);

            Later.Run(ped, stage == 1 && close ? 350 : MemCfg.ReactDelayMs, () =>
            {
                if (cls == PedClass.Law)
                {
                    CopAntagonized(ped, stage);
                    return;
                }
                if (stage == 1)
                {
                    if (close) Bumped(ped, temper, cls);
                    else Feinted(ped, temper, score, cls, stage);
                }
                else if (stage == 2)
                {
                    Feinted(ped, temper, score, cls, stage);
                    Ambient.Bystander(ped, stage);
                }
                else
                {
                    ShadowBoxed(ped, temper, score, cls);
                    Ambient.Bystander(ped, stage);
                }
            });
        }

        // ---- intimidate (the witness) -------------------------------------------------------

        private static void Intimidate(Ped ped)
        {
            if (!CanIntimidate(ped)) return;
            Anims.Play(UM.Player, MemCfg.PlayerIntimidate);
            Later.Run(ped, 500, () => Witness.Intimidate(ped));
        }

        // ---- defuse --------------------------------------------------------------------------------

        private static void Defuse(Ped ped)
        {
            if (!CanDefuse(ped) || (WantedSilence() && !Attitude.IsHostile(ped))) return;
            Person r = Ready(ped);
            if (r == null) return;

            Ped player = UM.Player;
            Attitude.Of(ped, out _, out Temper temper, out PedClass cls);
            bool fighting = UM.InCombatWith(ped, player);
            Gesture(player, ped, fighting ? MemCfg.PlayerDefuseFighting : MemCfg.PlayerDefuse);

            bool success = true;
            if (fighting)
            {
                float chance = MemCfg.DefuseInFightChance + Attitude.Honor * 0.3f + r.Opinion * 0.2f;
                if (temper == Temper.Brave) chance -= 10f;
                else if (temper == Temper.Timid) chance += 15f;
                if (cls == PedClass.Gang) chance -= 10f;
                chance = Num.Clamp(chance, 5f, 95f);
                success = UM.Roll() <= chance;
                UM.Debug("defuse mid-fight chance " + (int)chance + "% -> " + (success ? "success" : "fail"));
            }

            Later.Run(ped, MemCfg.ReactDelayMs, () =>
            {
                if (success)
                {
                    if (MemCfg.DefuseWhenAngry)
                    {
                        // calmed down: Greet is back, and no last word as you walk off
                        r.Antagonized = false;
                        r.AntagonizedAt = 0;
                        Ambient.ForgetLeave(ped);
                    }
                    StandDown(ped);
                    Anims.React(ped, "defuseAccept");
                    UM.Say(ped, MemCfg.LinesBackDown);
                    Release(ped, 2200);
                    Mem.Touch(ped, MemCfg.OpinionDefuse);
                    Mem.AddZoneVia(ped, "defuse");
                    MemoryUi.Notify("They back down.");
                }
                else
                {
                    Anims.React(ped, "defuseRefuse");
                    UM.Say(ped, MemCfg.LinesRefuse, "SPEECH_PARAMS_FORCE_SHOUTED");
                    MemoryUi.Notify("They aren't having it.");
                }
            });
        }

        // ============================================================================
        // The prompt: um_memory's own (findTarget / showOwn), on vice_hud's world prompt
        // ============================================================================

        /// <summary>
        /// The nearest person inside the range and the camera cone, in line of
        /// sight. The witness counts from further off (the osm option's own reach,
        /// MemCfg.IntimidatePromptRange), since Intimidate is offered on them.
        /// </summary>
        private static readonly List<KeyValuePair<float, Ped>> _ranked = new List<KeyValuePair<float, Ped>>();
        private const float FightReach = 1.5f, FightCone = 1.75f;   // DefuseInFights: as StillFocused's

        private static Ped FindTarget(Ped player)
        {
            Vector3 origin = player.Position;
            bool inCar = UM.InVehicle(player);
            float near = RangeFor(player);
            float witnessReach = MemCfg.IntimidatePrompt ? Math.Max(near, MemCfg.IntimidatePromptRange) : near;
            // DefuseInFights (beta 11): someone trading blows with you circles and steps back, so they were often past
            // Range or off the middle of the screen and no Defuse came up. They're found out to FightReach times Range
            // and FightCone times Cone (what keeps a focus once it's made, StillFocused), whichever way you face, and
            // they come before anyone else in front of you.
            float fightReach = MemCfg.DefuseInFights && !inCar ? near * FightReach : near;
            float reach = Math.Max(witnessReach, fightReach);
            Ped best = null;
            float bestScore = float.MaxValue;
            _ranked.Clear();
            foreach (UM.Near e in UM.NearbyPeople(origin, reach, (p, d) => Eligible(p), MemCfg.TalkToScriptPeds))
            {
                bool fighter = fightReach > near && Fighting(e.Ped);
                float range = Witness.IsWitness(e.Ped) ? witnessReach : fighter ? fightReach : near;
                if (e.Dist > range) continue;
                float cone = fighter ? MemCfg.Cone * FightCone : MemCfg.Cone;
                float angle = UM.AngleFromCamera(origin, e.Ped.Position);
                if (angle > cone) continue;
                // from a seat the car faces the road, not them: the camera alone picks
                if (!fighter && !inCar && MemCfg.FacingCone > 0f && FacingAngle(player, e.Ped.Position) > MemCfg.FacingCone) continue;
                float score = angle / cone + e.Dist / range - (fighter ? 10f : 0f);
                if (MemCfg.FocusPastProps) _ranked.Add(new KeyValuePair<float, Ped>(score, e.Ped));
                else if (score < bestScore)
                {
                    best = e.Ped;
                    bestScore = score;
                }
            }
            if (!MemCfg.FocusPastProps)
            {
                if (best != null && !UM.HasLos(player, best)) return null;
                return best;
            }
            // FocusPastProps: the best one with something in the way no longer hides the next one in line
            _ranked.Sort((a, b) => a.Key.CompareTo(b.Key));
            for (int i = 0; i < _ranked.Count && i < 4; i++)
                if (Sees(player, _ranked[i].Value)) return _ranked[i].Value;
            return null;
        }

        /// <summary>
        /// Line of sight past props (FocusPastProps): GTA's usual check (map and objects) or, failing that, the map alone,
        /// so a table, bench, counter or bin between you no longer hides someone; walls still do.
        /// </summary>
        private static bool Sees(Ped player, Ped ped) =>
            UM.HasLos(player, ped) || Function.Call<bool>(Hash.HAS_ENTITY_CLEAR_LOS_TO_ENTITY, player, ped, 1);

        private static bool _whyLogged, _wantedWhyLogged;
        private static int _whyLogs;

        /// <summary>Aim is held and nobody was picked: if somebody is roughly in front, say why they weren't.</summary>
        private static void WhyNobody(Ped player)
        {
            if (_whyLogged || _whyLogs >= 25) return;
            Vector3 o = player.Position;
            float range = RangeFor(player);
            Ped near = null;
            float nd = float.MaxValue;
            foreach (Ped p in World.GetNearbyPeds(o, range + 1.5f))
            {
                if (p == null || !p.Exists() || p.IsPlayer || p.IsDead || !Function.Call<bool>(Hash.IS_PED_HUMAN, p)) continue;
                if (UM.AngleFromCamera(o, p.Position) > MemCfg.Cone * 1.5f) continue;
                float d = p.Position.DistanceTo(o);
                if (d < nd)
                {
                    nd = d;
                    near = p;
                }
            }
            if (near == null) return;   // nobody in front: nothing to explain
            _whyLogged = true;
            _whyLogs++;

            string why = WhyPlayerCant(player);
            if (why != null) why = "you can't talk now: " + why;
            else
            {
                why = UM.WhyNotPerson(near);
                if (why != null && why.StartsWith("owned") && MemCfg.TalkToScriptPeds) why = null;
                if (why != null && why.StartsWith("owned")) why += " (TalkToScriptPeds = False)";
            }
            if (why == null)
            {
                float angle = UM.AngleFromCamera(o, near.Position);
                if (UM.InVehicle(near)) why = "in a vehicle";
                else if (UM.IsCop(near) && !MemCfg.Cops) why = "a cop (Cops = False)";
                else if (UM.IsCop(near) && UM.Wanted > 0) why = "a cop while you're wanted (GTA6Hud's police have them)";
                else if (Witness.IsWitness(near) && !MemCfg.IntimidatePrompt) why = "the witness (IntimidatePrompt = False)";
                else if (nd > range) why = "too far (" + nd.ToString("0.0") + " m, Range " + range.ToString("0.0") + ")";
                else if (angle > MemCfg.Cone) why = "off the middle of the screen (" + (int)angle + " deg, Cone " + (int)MemCfg.Cone + ")";
                else if (!UM.InVehicle(player) && MemCfg.FacingCone > 0f && FacingAngle(player, near.Position) > MemCfg.FacingCone)
                    why = "you're not facing them (" + (int)FacingAngle(player, near.Position) + " deg, FacingCone " + (int)MemCfg.FacingCone + ")";
                else if (!UM.HasLos(player, near) && !(MemCfg.FocusPastProps && Sees(player, near)))
                    why = Function.Call<bool>(Hash.HAS_ENTITY_CLEAR_LOS_TO_ENTITY, player, near, 1)
                        ? "a prop in the way (FocusPastProps = False)"
                        : "a wall in the way";
                else if (CanTalk(near) && WantedSilence())
                {
                    _wantedWhyLogged = true;   // said once a session: every chase would use the lines up
                    why = "you're wanted (TalkWhileWanted = False: only Defuse on someone coming at you)";
                }
                else if (CanTalk(near)) why = "nothing on offer for them right now (Greet hidden, no Defuse or Antagonize)";
                else why = "no reason found";
            }
            Log.Write("Memory", "focus: nobody picked; nearest in front " + nd.ToString("0.0") + " m (model 0x"
                + ((uint)near.Model.Hash).ToString("X8") + ", ped type " + UM.PedType(near) + "): " + why);
        }

        /// <summary>Degrees between the way the player faces and the direction to `point`, on the ground.</summary>
        private static float FacingAngle(Ped player, Vector3 point)
        {
            Vector3 f = player.ForwardVector;
            Vector3 o = player.Position;
            double dx = point.X - o.X, dy = point.Y - o.Y;
            double len = Math.Sqrt(dx * dx + dy * dy), flen = Math.Sqrt(f.X * f.X + f.Y * f.Y);
            if (len < 0.001 || flen < 0.001) return 0f;
            double dot = (dx * f.X + dy * f.Y) / (len * flen);
            return (float)(Math.Acos(Math.Max(-1.0, Math.Min(1.0, dot))) * 180.0 / Math.PI);
        }

        private static void BuildOptions(Ped ped)
        {
            _options.Clear();
            if (CanIntimidate(ped))
            {
                _options.Add(new Option { Verb = Verb.Intimidate, Label = "intimidate", First = true });
                return;
            }
            // Mid-fight only Defuse is on offer (DefuseWhenAngry: someone trading blows with you; SteadyFocusAim: a hold
            // you've thrown a punch in), so B / Circle stays a punch rather than another Antagonize.
            bool fightOnly = (MemCfg.DefuseWhenAngry && Fighting(ped)) || (MemCfg.HoldAim && MemCfg.SteadyFocusAim && _hold == HoldKind.Fight);
            // TalkWhileWanted = False: with stars up only Defuse is left, and only on someone squaring up to or fighting
            // you (CanDefuse never passes a cop while you're wanted)
            bool wanted = WantedSilence();
            if (wanted) fightOnly = true;
            if (CanDefuse(ped) && (!wanted || Attitude.IsHostile(ped))) _options.Add(new Option { Verb = Verb.Defuse, Label = "defuse", First = true });
            else if (!fightOnly && CanGreet(ped)) _options.Add(new Option { Verb = Verb.Greet, Label = "greet", First = true });
            // someone a script runs is only greeted (TalkToScriptPeds): nothing that could start a fight or send them off
            if (!fightOnly && !ScriptPed(ped)) _options.Add(new Option { Verb = Verb.Antagonize, Label = "antagonize", First = false });
        }

        /// <summary>The option on the first key (Greet's) or the second (Antagonize's), if there is one.</summary>
        private static bool OptionOn(bool first, out Verb verb)
        {
            foreach (Option o in _options)
                if (o.First == first)
                {
                    verb = o.Verb;
                    return true;
                }
            verb = Verb.Greet;
            return false;
        }

        // the prompt's owner in ViExtras.log, once and again when it changes (1 this prompt, 2 GTA6Hud's stranger talk)
        private static int _ownerLogged;

        private static void LogOwner(bool gta6hud)
        {
            int now = gta6hud ? 2 : 1;
            if (_ownerLogged == now) return;
            _ownerLogged = now;
            Log.Write("Memory", gta6hud
                ? "prompt: GTA6Hud's stranger talk is on (GTA6Hud.ini [Interactions] NpcConversations): its GREET / TAUNT has strangers and this Greet / Antagonize / Defuse stands aside"
                : "prompt: Greet / Antagonize / Defuse are this prompt's (HoldAim " + MemCfg.HoldAim + ", SteadyFocusAim " + MemCfg.SteadyFocusAim
                    + ", DefuseWhenAngry " + MemCfg.DefuseWhenAngry + ", PlayerLinesTheyHave " + MemCfg.PlayerLinesTheyHave + ", FocusPastProps "
                    + MemCfg.FocusPastProps + ", TalkToScriptPeds " + MemCfg.TalkToScriptPeds + ", TalkFromVehicle " + MemCfg.TalkFromVehicle
                    + ", TalkWhileWanted " + MemCfg.TalkWhileWanted + ", DefuseInFights " + MemCfg.DefuseInFights + ", TalkWhileRunning "
                    + MemCfg.TalkWhileRunning + ", FistsUpIsNoFight " + MemCfg.FistsUpIsNoFight + ", AntagonizeEndsInFight "
                    + MemCfg.AntagonizeEndsInFight + ", PlayerLinesVary " + MemCfg.PlayerLinesVary + ")");
        }

        public static void Hide()
        {
            _target = null;
            _options.Clear();
            _greetPressed = _antagonizePressed = false;
        }

        /// <summary>Every frame while Memory runs: find (every ScanMs), take the keys, draw.</summary>
        public static void Frame(Ped player)
        {
            if (!MemCfg.Interact) return;
            // N28: GTA6Hud's own stranger talk (GREET / TAUNT / ATTACK, [Interactions] NpcConversations) is on: this
            // prompt stands aside altogether. With HoldAim it used to stay, so both drew in the corner on the same aim and
            // the pad buttons fired both (Circle = its TAUNT and this Antagonize, Triangle = its ATTACK and this Greet).
            bool gta6hud = MemCfg.YieldToConversations && OtherScripts.NpcConversations;
            LogOwner(gta6hud);
            if (gta6hud)
            {
                if (_target != null) Hide();
                _greetPressed = _antagonizePressed = false;
                _aimWas = false;
                _hold = HoldKind.None;
                _promptOwns.Clear();
                return;
            }
            bool steady = MemCfg.HoldAim && MemCfg.SteadyFocusAim;
            if (MemCfg.HoldAim)
            {
                if (steady) TrackFight(player);
                else NoFistsWhileFocusing(player);   // beta 8
                bool aim = AimHeld();
                if (!aim)
                {
                    if (_aimWas && _focusLogs < 6) { _focusLogs++; Log.Write("Memory", "focus: aim let go"); }
                    _aimWas = false;
                    if (_hold != HoldKind.None) SetHold(HoldKind.None, "aim let go");
                    _whyLogged = false;
                    _ahead = false;
                    _promptOwns.Clear();
                    if (_target != null) Hide();
                    _greetPressed = _antagonizePressed = false;
                    return;
                }
                if (!_aimWas)
                {
                    _nextScan = 0;   // look for someone the moment aim goes down
                    if (_focusLogs < 6) Log.Write("Memory", "focus: aim held (control " + Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, 25)
                        + ", disabled " + Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 25)
                        + ", key " + (!Glyphs.UsingPad && Game.IsKeyPressed(Keys.RButton)) + ", pad " + Glyphs.UsingPad + ")");
                }
                _aimWas = true;
            }
            int now = UM.Now;
            if (now >= _nextScan)
            {
                _nextScan = now + MemCfg.ScanMs;
                // focus holds on one person while aim is held (RDR2): no hopping to whoever walks past
                Ped keep = MemCfg.HoldAim && _target != null && StillFocused(player, _target) ? _target : null;
                Ped ped = keep ?? (!YieldToGta6Hud() && PlayerCanInteract(player) ? FindTarget(player) : null);
                if (ped == null) Hide();
                else
                {
                    _target = ped;
                    BuildOptions(ped);
                    if (_options.Count == 0) Hide();   // nothing on offer (only with the beta 9 switches): no prompt, no buttons taken
                }
                // only when you could have talked: not for every aimed gun, a car, or a fist fight
                if (_target == null && MemCfg.HoldAim && !(steady && _hold == HoldKind.Fight) && !UM.Armed(player, 7)
                    && WhyPlayerCant(player) == null && !(_wantedWhyLogged && WantedSilence()))
                    WhyNobody(player);
                // DefuseInFights: in a fist fight with nothing on offer, why the one fighting you wasn't picked
                else if (_target == null && steady && _hold == HoldKind.Fight && MemCfg.DefuseInFights)
                    WhyNoDefuse(player);
                // TalkWhileRunning: is somebody still ahead (the pad's talk buttons wait for the prompt, below)
                _ahead = steady && _target == null && (_hold == HoldKind.Focus || _hold == HoldKind.Free) && SomeoneAhead(player);
            }

            // SteadyFocusAim: whose aim this is decided after this frame's scan, so the first frame of a hold on someone
            // already has no fists, and before anything below returns
            if (steady)
            {
                HoldKind before = _hold;
                SteadyAim(player);
                if (_hold == HoldKind.Fight && before != HoldKind.Fight && _target != null && _target.Exists())
                {
                    BuildOptions(_target);   // into a fight: the prompt drops to Defuse at once (or goes)
                    if (_options.Count == 0) Hide();
                }
            }
            _promptOwns.Clear();

            if (_target == null || !_target.Exists())
            {
                _greetPressed = _antagonizePressed = false;
                if (_target != null) Hide();
                // TalkWhileRunning: on the way to someone with aim held (fists down, nobody in reach yet) the pad's
                // Antagonize button is no punch: pressed a step early it used to hit the person you ran up to
                if (_ahead && steady && _hold == HoldKind.Focus && Glyphs.UsingPad) BlockShared(MemCfg.PadAntagonize);
                return;
            }

            // beta 9 (SteadyFocusAim / DefuseWhenAngry): a pad button is taken only while there's an option on it, and a
            // press does that option; before, both were always taken and Y did Greet's work whatever was shown
            bool own = MemCfg.SteadyFocusAim || MemCfg.DefuseWhenAngry;
            bool hasFirst = OptionOn(true, out Verb firstVerb), hasSecond = OptionOn(false, out Verb secondVerb);
            bool takeFirst = !own || hasFirst, takeSecond = !own || hasSecond;

            bool pad = Glyphs.UsingPad;
            if (pad)
            {
                // the game's own use of the same buttons waits while the prompt is up (osm-target's
                // blocks), or one press would greet and get you into a car, or antagonize and punch
                if (takeFirst) BlockShared(MemCfg.PadGreet);
                if (takeSecond) BlockShared(MemCfg.PadAntagonize);
            }
            bool first = _greetPressed, second = _antagonizePressed;
            _greetPressed = _antagonizePressed = false;
            if (pad && MemCfg.PadGreet >= 0 && takeFirst)
            {
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, MemCfg.PadGreet, true);
                first |= Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, MemCfg.PadGreet);
            }
            if (pad && MemCfg.PadAntagonize >= 0 && takeSecond)
            {
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, MemCfg.PadAntagonize, true);
                second |= Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, MemCfg.PadAntagonize);
            }

            Ped target = _target;
            if (own)
            {
                if (first && hasFirst) Do(firstVerb, target);
                else if (second && hasSecond) Do(secondVerb, target);
            }
            else if (first)
            {
                if (CanIntimidate(target)) Intimidate(target);
                else if (CanDefuse(target)) Defuse(target);
                else Greet(target);
            }
            else if (second)
            {
                Antagonize(target);
            }

            if (_target == null) return;
            if (MemCfg.HoldAim && now >= _nextLook && !(steady && _hold == HoldKind.Fight))
            {
                _nextLook = now + 1000;
                Function.Call(Hash.TASK_LOOK_AT_ENTITY, player, _target, 1500, 2048, 3);   // your head turns to them
            }
            if (MemCfg.PromptOnPerson) Draw(player, _target, pad);
            else DrawCorner(pad);
        }

        private static int _fightUntil;
        private static readonly int[] PunchControls = { 24, 140, 141, 142, 257, 263, 264 };

        private static void NoFistsWhileFocusing(Ped player)
        {
            if (UM.InVehicle(player) || UM.Armed(player, 7)) return;
            int now = UM.Now;
            bool fighting = Function.Call<bool>(Hash.IS_PED_IN_MELEE_COMBAT, player);
            if (!fighting)
                foreach (int c in PunchControls)
                    if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, c)) { fighting = true; break; }
            if (fighting) _fightUntil = now + 2000;
            if (now < _fightUntil) return;
            // DefuseWhenAngry: only someone actually trading blows gets your fists; someone squaring up gets Defuse
            if (_target != null && _target.Exists() && Attitude.IsHostile(_target)
                && (!MemCfg.DefuseWhenAngry || UM.InCombatWith(_target, player))) return;
            Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 25, true);   // aim (RMB / LT)
        }

        private static void Do(Verb verb, Ped target)
        {
            switch (verb)
            {
                case Verb.Intimidate: Intimidate(target); break;
                case Verb.Defuse: Defuse(target); break;
                case Verb.Greet: Greet(target); break;
                case Verb.Antagonize: Antagonize(target); break;
            }
        }

        private enum HoldKind { None, Focus, Free, Fight }
        private static HoldKind _hold;
        private static int _attackUntil, _meleeUntil, _aimLogs;
        private static bool _attackNow;
        // the melee controls the prompt's own pad buttons held off last frame: pressing B / Circle to antagonize is no punch
        private static readonly HashSet<int> _promptOwns = new HashSet<int>();
        // RT / LMB (attack) and B / R (light melee) punch any time; A / Q (heavy melee) are sprint and cover until you're
        // already in a fist fight (beta 8 counted sprinting as punching)
        private static readonly int[] PunchAlways = { 24, 142, 257, 140, 263 };
        private static readonly int[] PunchInFight = { 141, 264 };

        private static void TrackFight(Ped player)
        {
            _attackNow = false;
            // Shooting and drive-by controls must not put the next unarmed aim press into Fight.
            if (MemCfg.UnarmedFocusOnly && (UM.InVehicle(player) || UM.Armed(player, 7)))
            {
                _attackUntil = _meleeUntil = 0;
                _hold = HoldKind.None;
                return;
            }
            if (UM.InVehicle(player)) return;
            int now = UM.Now;
            bool melee = Function.Call<bool>(Hash.IS_PED_IN_MELEE_COMBAT, player);
            // FistsUpIsNoFight (beta 11): the game calls it melee combat as soon as your fists are up, and they come up
            // whenever aim is the game's with someone near (a press with nobody in reach). That alone made the next
            // presses of aim "in a fist fight" (no Greet / Antagonize), each one putting the fists up again, and with
            // them up the pad's sprint button counted as a punch. Now it's a fist fight only while somebody is in
            // combat with you; a punch thrown still counts on its own, as before.
            if (melee && MemCfg.FistsUpIsNoFight) melee = OpponentNear(player);
            bool attack = Function.Call<bool>(Hash.IS_PED_PERFORMING_MELEE_ACTION, player);
            if (!attack) attack = Pressed(PunchAlways);
            if (!attack && melee) attack = Pressed(PunchInFight);
            if (attack)
            {
                if (now >= _attackUntil && !UM.Armed(player, 7)) PunchCamera();
                _attackNow = true;
                _attackUntil = now + 2000;
            }
            if (melee) _meleeUntil = now + 2000;
        }

        private static int _punchLogs;

        private static void PunchCamera()
        {
            if (_punchLogs >= 12) return;
            _punchLogs++;
            try
            {
                string own = "?";
                object hud = HudBridge.Gta6Hud();
                System.Reflection.FieldInfo f = hud?.GetType().Assembly.GetType("GTA6Hud.Ref")?.GetField("CameraEnabled",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                if (f != null) own = f.GetValue(null).ToString();
                Vector3 cam = Function.Call<Vector3>(Hash.GET_GAMEPLAY_CAM_COORD);
                Log.Write("Memory", "punch: GTA6Hud [Camera] Enabled " + own + ", script camera " + Function.Call<int>(Hash.GET_RENDERING_CAM)
                    + ", aim camera " + Function.Call<bool>(Hash.IS_AIM_CAM_ACTIVE) + ", free aiming " + Function.Call<bool>(Hash.IS_PLAYER_FREE_AIMING, Game.Player)
                    + ", view " + Function.Call<int>(Hash.GET_FOLLOW_PED_CAM_VIEW_MODE) + ", " + cam.DistanceTo(UM.Player.Position).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                    + " m away, hold " + _hold + ", pad " + Glyphs.UsingPad);
            }
            catch (Exception) { }
        }

        private static int _opponentLook;
        private static bool _opponent;

        /// <summary>Somebody within 15 m is in combat with the player (FistsUpIsNoFight); looked for every 300 ms at most.</summary>
        private static bool OpponentNear(Ped player)
        {
            int now = UM.Now;
            if (now < _opponentLook) return _opponent;
            _opponentLook = now + 300;
            _opponent = false;
            foreach (Ped p in World.GetNearbyPeds(player.Position, 15f))
            {
                if (p == null || !p.Exists() || p.IsPlayer || p.IsDead || !UM.InCombatWith(p, player)) continue;
                _opponent = true;
                break;
            }
            return _opponent;
        }

        private static bool _ahead;

        private static bool SomeoneAhead(Ped player)
        {
            if (!MemCfg.TalkWhileRunning || MemCfg.ApproachRange <= 0f || WantedSilence() || !PlayerCanInteract(player)) return false;
            Vector3 o = player.Position;
            foreach (UM.Near e in UM.NearbyPeople(o, MemCfg.ApproachRange, (p, d) => Eligible(p), MemCfg.TalkToScriptPeds))
            {
                if (Witness.IsWitness(e.Ped) || Fighting(e.Ped) || UM.Fleeing(e.Ped)) continue;
                if (UM.AngleFromCamera(o, e.Ped.Position) <= MemCfg.Cone) return true;
            }
            return false;
        }

        // ---- why no Defuse: one ViExtras.log line per aim hold in a fist fight (DefuseInFights) ---------------------
        private static int _noDefuseLogs;

        private static void WhyNoDefuse(Ped player)
        {
            if (_whyLogged || _noDefuseLogs >= 15) return;
            Vector3 o = player.Position;
            Ped foe = null;
            float fd = float.MaxValue;
            foreach (Ped p in World.GetNearbyPeds(o, 12f))
            {
                if (p == null || !p.Exists() || p.IsPlayer || p.IsDead || !UM.InCombatWith(p, player)) continue;
                float d = p.Position.DistanceTo(o);
                if (d < fd)
                {
                    fd = d;
                    foe = p;
                }
            }
            if (foe == null) return;   // nobody is fighting you: nothing to explain
            _whyLogged = true;
            _noDefuseLogs++;
            float reach = RangeFor(player) * FightReach, angle = UM.AngleFromCamera(o, foe.Position);
            string why = WhyPlayerCant(player);
            if (why != null) why = "you can't talk now: " + why;
            else if ((why = UM.WhyNotPerson(foe)) != null) { }
            else if (!Eligible(foe)) why = UM.IsCop(foe) ? "a cop (never while you're wanted, or Cops = False)" : "in a vehicle";
            else if (fd > reach) why = "too far (" + fd.ToString("0.0") + " m, reach " + reach.ToString("0.0") + ")";
            else if (angle > MemCfg.Cone * FightCone) why = "off the middle of the screen (" + (int)angle + " deg, " + (int)(MemCfg.Cone * FightCone) + " allowed)";
            else if (!Sees(player, foe)) why = "something in the way";
            else why = "no reason found";
            Log.Write("Memory", "focus: in a fist fight and no Defuse; nearest fighting you " + fd.ToString("0.0") + " m (model 0x"
                + ((uint)foe.Model.Hash).ToString("X8") + ", ped type " + UM.PedType(foe) + "): " + why);
        }

        private static bool Pressed(int[] controls)
        {
            foreach (int c in controls)
                if (!_promptOwns.Contains(c) && Function.Call<bool>(MemCfg.UnarmedFocusOnly
                    ? Hash.IS_CONTROL_PRESSED : Hash.IS_DISABLED_CONTROL_PRESSED, 0, c)) return true;
            return false;
        }

        private static void SteadyAim(Ped player)
        {
            // a gun or a vehicle: nothing to hold off, and the press isn't decided until you're on foot with empty hands
            if (UM.InVehicle(player) || UM.Armed(player, 7)) return;
            int now = UM.Now;
            Ped t = _target != null && _target.Exists() ? _target : null;
            bool talk = t != null && _options.Count > 0;
            bool fighting = Fighting(t);
            bool angry = t != null && !MemCfg.DefuseWhenAngry && Attitude.IsHostile(t);   // beta 8: fists on anyone angry
            switch (_hold)
            {
                case HoldKind.None:   // the press's first frame on foot, empty-handed
                    if (now < _attackUntil) SetHold(HoldKind.Fight, "a punch in the last 2 s");
                    else if (now < _meleeUntil) SetHold(HoldKind.Fight, "in a fist fight");
                    else if (fighting) SetHold(HoldKind.Fight, "they're trading blows with you");
                    else if (angry) SetHold(HoldKind.Fight, "they're angry (DefuseWhenAngry = False)");
                    else if (talk) SetHold(HoldKind.Focus, "someone to talk to");
                    else if (SomeoneAhead(player)) SetHold(HoldKind.Focus, "someone to talk to ahead (TalkWhileRunning)");
                    else SetHold(HoldKind.Free, "nobody to talk to");
                    break;
                case HoldKind.Free:
                    if (_attackNow) SetHold(HoldKind.Fight, "a punch");
                    else if (talk && !fighting && !angry && now >= _attackUntil) SetHold(HoldKind.Focus, "someone to talk to");
                    // TalkWhileRunning: aim went down with nobody about, and now there's somebody ahead to talk to
                    else if (_ahead && t == null && now >= _attackUntil) SetHold(HoldKind.Focus, "someone to talk to ahead (TalkWhileRunning)");
                    break;
                case HoldKind.Focus:
                    if (_attackNow) SetHold(HoldKind.Fight, "a punch");
                    else if (fighting) SetHold(HoldKind.Fight, "they're trading blows with you");
                    else if (angry) SetHold(HoldKind.Fight, "they're angry (DefuseWhenAngry = False)");
                    break;
            }
            if (_hold == HoldKind.Focus) Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 25, true);   // aim (RMB / LT): no fists
        }

        private static void SetHold(HoldKind to, string why)
        {
            HoldKind was = _hold;
            _hold = to;
            // only the changes that move the camera mid-press are logged (into a fight, or Free back to Focus); every
            // press starting and ending would use the lines up before the case the next video needs
            if (was == to || _aimLogs >= 40 || to == HoldKind.None || was == HoldKind.None) return;
            _aimLogs++;
            Log.Write("Memory", "focus aim: " + was + " -> " + to + " (" + why + "; aim control " + Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, 25)
                + ", disabled " + Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 25) + ", melee " + Function.Call<bool>(Hash.IS_PED_IN_MELEE_COMBAT, UM.Player)
                + ", pad " + Glyphs.UsingPad + ")");
        }

        /// <summary>The focused person can still be talked to: there, alive, near and roughly in front.</summary>
        private static bool StillFocused(Ped player, Ped ped)
        {
            if (!ped.Exists() || ped.IsDead || !Eligible(ped) || YieldToGta6Hud() || !PlayerCanInteract(player)) return false;
            float near = RangeFor(player);
            float reach = Witness.IsWitness(ped) && MemCfg.IntimidatePrompt ? Math.Max(near, MemCfg.IntimidatePromptRange) : near;
            if (player.Position.DistanceTo(ped.Position) > reach * 1.5f) return false;
            return UM.AngleFromCamera(player.Position, ped.Position) <= MemCfg.Cone * 1.75f;
        }

        // ---- drawing: vice_hud's #world-actions -------------------------------------------------

        private static string KeyToken(Keys k)
        {
            if (k >= Keys.A && k <= Keys.Z) return k.ToString();
            if (k >= Keys.D0 && k <= Keys.D9) return ((int)(k - Keys.D0)).ToString();
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return "NUM " + (int)(k - Keys.NumPad0);
            if (k >= Keys.F1 && k <= Keys.F12) return "F" + (int)(k - Keys.F1 + 1);
            switch (k)
            {
                case Keys.Up: return "UP";
                case Keys.Down: return "DOWN";
                case Keys.Left: return "LEFT";
                case Keys.Right: return "RIGHT";
                case Keys.Space: return "SPACE";
                case Keys.Tab: return "TAB";
                case Keys.Return: return "ENTER";
                case Keys.Back: return "BKSP";
                case Keys.Delete: return "DEL";
                case Keys.Insert: return "INS";
                case Keys.Home: return "HOME";
                case Keys.End: return "END";
                case Keys.PageUp: return "PGUP";
                case Keys.PageDown: return "PGDN";
                case Keys.CapsLock: return "CAPS";
                case Keys.Escape: return "ESC";
                case Keys.ShiftKey: case Keys.LShiftKey: case Keys.RShiftKey: return "SHIFT";
                case Keys.ControlKey: case Keys.LControlKey: case Keys.RControlKey: return "CTRL";
                case Keys.Menu: case Keys.LMenu: case Keys.RMenu: return "ALT";
                case Keys.Add: return "NUM +";
                case Keys.Subtract: return "NUM -";
                case Keys.OemMinus: return "-";
                case Keys.Oemplus: return "=";
                case Keys.OemOpenBrackets: return "[";
                case Keys.OemCloseBrackets: return "]";
                case Keys.OemSemicolon: return ";";
                case Keys.OemQuotes: return "'";
                case Keys.Oemcomma: return ",";
                case Keys.OemPeriod: return ".";
                case Keys.OemQuestion: return "/";
                case Keys.OemBackslash: case Keys.OemPipe: return "\\";
                case Keys.Oemtilde: return "`";
                case Keys.LButton: return "LMB";
                case Keys.RButton: return "RMB";
                case Keys.MButton: return "MMB";
                case Keys.XButton1: return "MOUSE4";
                case Keys.XButton2: return "MOUSE5";
            }
            return null;
        }

        private static string FileName(string token)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in token.Replace(' ', '_'))
                sb.Append(char.IsLetterOrDigit(c) || c == '_' ? c.ToString() : "x" + ((int)c).ToString("X2"));
            return sb.ToString();
        }

        // What else each pad button does on foot (osm-target's Config.Input blocks).
        private static readonly Dictionary<int, int[]> PadBlocks = new Dictionary<int, int[]>
        {
            [204] = new[] { 23, 75, 53, 56 },     // Y / Triangle: get in or out of a car, weapon special, drop weapon
            [203] = new[] { 22 },                 // X / Square: jump
            [194] = new[] { 45, 140, 141, 142 },  // B / Circle: reload and melee
        };

        // What they do from a seat (TalkFromVehicle): Y / Triangle gets you out, B / Circle is the cinematic camera.
        private static readonly Dictionary<int, int[]> PadBlocksInVehicle = new Dictionary<int, int[]>
        {
            [204] = new[] { 75 },
            [194] = new[] { 80 },
        };

        private static void BlockShared(int padControl)
        {
            if (padControl < 0 || !PadBlocks.TryGetValue(padControl, out int[] blocks)) return;
            foreach (int c in blocks)
            {
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, c, true);
                _promptOwns.Add(c);
            }
            // SteadyFocusAim: B / Circle's other melee control too (INPUT_MELEE_ATTACK1), so antagonizing can't throw a punch
            if (MemCfg.SteadyFocusAim && padControl == 194)
            {
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 263, true);
                _promptOwns.Add(263);
            }
            if (UM.InVehicle(UM.Player) && PadBlocksInVehicle.TryGetValue(padControl, out int[] seat))
                foreach (int c in seat) Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, c, true);
        }

        /// <summary>
        /// The button for one option, as it is drawn inside the world prompt
        /// (wa_glyph_*). Each option shows the device its own button is on: the
        /// pad's when one is in hand and a pad control is set, otherwise the key.
        /// </summary>
        private static Art.Entry Button(Keys key, int padControl, bool pad)
        {
            if (padControl >= 0 && (pad || key == Keys.None))
            {
                Art.Entry shared = Glyphs.ForControl(padControl);
                if (shared != null) return Art.Get("wa_" + System.IO.Path.GetFileNameWithoutExtension(shared.Path));
            }
            string token = key != Keys.None ? KeyToken(key) : null;
            return token != null ? Art.Get("wa_glyph_kbm_" + FileName(token)) : null;
        }

        // Bottom right, right-aligned rows (the word, then its button), as the phone's SELECT / EXIT and vice_hud's
        // #prompts; the notifications stay above them (FeedRoom).
        private const float CornerPx = 25.3f, CornerGlyphH = 28f, CornerGap = 13f, CornerRowH = 42f, CornerRowGap = 10.8f;
        private static readonly float CornerRight = 1.31f * 1.7778f * 10.8f;
        private const float CornerBottom = 3.75f * 10.8f;
        private static readonly Color CornerWhite = Color.FromArgb(250, 250, 247);

        private static Art.Entry CornerButton(Keys key, int padControl, bool pad)
        {
            if (padControl >= 0 && (pad || key == Keys.None))
            {
                Art.Entry g = Glyphs.ForControl(padControl);
                if (g != null) return g;
            }
            string token = key != Keys.None ? KeyToken(key) : null;
            return token != null ? Glyphs.ForToken(token, "kbm") : null;
        }

        private static void DrawCorner(bool pad)
        {
            if (_options.Count == 0) return;
            float y = Canvas.H - CornerBottom;
            for (int i = _options.Count - 1; i >= 0; i--)
            {
                Option o = _options[i];
                Art.Entry g = o.First ? CornerButton(MemCfg.GreetKey, MemCfg.PadGreet, pad) : CornerButton(MemCfg.AntagonizeKey, MemCfg.PadAntagonize, pad);
                float top = y - CornerRowH, cy = top + CornerRowH * 0.5f;
                float x = Canvas.W - CornerRight;
                if (g != null && g.BoxH > 0f)
                {
                    float s = CornerGlyphH / g.BoxH, w = g.BoxW * s;
                    x -= w;
                    Art.Draw(g, x, cy - CornerGlyphH * 0.5f, Color.White, s);
                    x -= CornerGap;
                }
                float cap = TextKit.CapHeight(TextFace.Display, CornerPx);
                float textY = cy - cap * 0.5f - (TextKit.Baseline(TextFace.Display, CornerPx) - cap);
                TextKit.Draw(o.Label.ToUpperInvariant(), TextFace.Display, CornerPx, x, textY, CornerWhite, TextAlign.Right, true);
                y = top - CornerRowGap;
            }
            FeedRoom.Claim(y);
        }

        private static void Draw(Ped player, Ped ped, bool pad)
        {
            if (_options.Count == 0) return;
            Vector3 head = Function.Call<Vector3>(Hash.GET_PED_BONE_COORDS, ped, HeadBone, 0f, 0f, 0f) + HeadOffset;
            var sx = new OutputArgument();
            var sy = new OutputArgument();
            // Behind the camera this frame: hidden, not closed (.wa-offscreen).
            if (!Function.Call<bool>(Hash.GET_SCREEN_COORD_FROM_WORLD_COORD, head.X, head.Y, head.Z, sx, sy)) return;

            // The words drop away at range (.wa-compact), the buttons stay.
            bool compact = player.Position.DistanceTo(head) > CompactDistance;
            // The box's top-left on the point: left = x * 100cqw, top = y * 100cqh.
            float left = Canvas.FromScreen(sx.GetResult<float>() * Canvas.RealW);
            float top = sy.GetResult<float>() * Canvas.H;

            foreach (Option o in _options)
            {
                Art.Entry button = o.First ? Button(MemCfg.GreetKey, MemCfg.PadGreet, pad) : Button(MemCfg.AntagonizeKey, MemCfg.PadAntagonize, pad);
                Art.Entry word = compact ? null : Art.Get("wa_label_" + o.Label);
                float bh = button != null ? button.BoxH : 0f;
                float wh = word != null ? word.BoxH : 0f;
                float rowH = Math.Max(bh, wh);   // .wa-row: align-items center

                float x = left;
                if (button != null)
                {
                    Art.Draw(button, x, top + (rowH - bh) * 0.5f, Color.White);
                    x += button.BoxW + ButtonToWord;
                }
                if (word != null) Art.Draw(word, x, top + (rowH - wh) * 0.5f, Color.White);
                top += rowH + RowGap;
            }
        }
    }
}
