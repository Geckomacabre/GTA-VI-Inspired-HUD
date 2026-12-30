using System;
using GTA;
using GTA.Math;
using GTA.Native;

namespace ViExtras
{

    public sealed class StoreHoldUps : Script
    {
        private const string StoreScript = "shoprobberies";
        private const float KeepOffRange = 90f;          // ended again if the game starts it within this of the store
        private static readonly int StoreScriptHash = Game.GenerateHash(StoreScript);
        private static readonly int ClerkModel = Game.GenerateHash("mp_m_shopkeep_01");

        private bool _keepingOff, _replaceAll;
        private Vector3 _store;
        private long _nextLook;
        private int _errors;

        public StoreHoldUps()
        {
            Paths.Init(this);

            _replaceAll = Config.Get(Config.Switches, "ReplaceStoreHoldUps", false);
            Tick += OnTick;
        }

        private void OnTick(object sender, EventArgs e)
        {
            try
            {
                Ped player = Game.Player.Character;
                if (player == null || !player.Exists() || player.IsDead || Game.IsMissionActive
                    || !(_replaceAll || HostedCharacter(player)))
                {
                    _keepingOff = false;
                    return;
                }
                if (_keepingOff)
                {
                    if (player.Position.DistanceTo(_store) > KeepOffRange)
                    {
                        _keepingOff = false;   // gone: the game can start it again next time
                        Log.Write("StoreHoldUps", "left the store, GTA's store script is allowed again");
                    }
                    else if (StoreScriptRunning())
                    {
                        End("started again while you were still at the store");
                    }
                }
                // only while a gun is out and aimed: no work on most frames
                if (!AimingAGun(player))
                {
                    return;
                }
                long now = RealTime.Ms;
                if (now < _nextLook)
                {
                    return;
                }
                _nextLook = now + 100;
                Ped clerk = AimedClerk();
                if (clerk == null || !StoreScriptRunning())
                {
                    return;
                }
                _store = clerk.Position;
                _keepingOff = true;
                End("you aimed at the clerk: the HUD's hold-up takes it");
            }
            catch (Exception ex)
            {
                if (++_errors <= 3) Log.Write("StoreHoldUps", ex.Message);
            }
        }

        private static readonly int[] StoryModels =
        {
            Game.GenerateHash("player_zero"), Game.GenerateHash("player_one"), Game.GenerateHash("player_two"),
        };

        private static bool StoryCharacter(Ped p) => Array.IndexOf(StoryModels, p.Model.Hash) >= 0;

        // Jason or Lucia: not a story character, and GTA6Hud's wallet knows whose money is theirs (PlayerCash.HostSlot,
        // set by GTA6Hud for Lucia and ViSwitch for Jason). A trainer skin or add-on ped has no host and keeps GTA's
        // own hold-up.
        private static System.Reflection.FieldInfo _hostSlot;
        private static bool _hostSlotLooked;

        private static bool HostedCharacter(Ped p)
        {
            if (StoryCharacter(p)) return false;
            if (!_hostSlotLooked)
            {
                _hostSlotLooked = true;
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type t = null;
                    try { t = a.GetType("GTA6Hud.PlayerCash", false); } catch { }
                    if (t == null) continue;
                    _hostSlot = t.GetField("HostSlot", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    break;
                }
                Log.Write("StoreHoldUps", _hostSlot != null ? "GTA6Hud's wallet found: as Jason or Lucia the HUD's hold-up takes stores"
                    : "GTA6Hud's PlayerCash.HostSlot not found: GTA's store script stays for every character");
            }
            try { return _hostSlot != null && (int)_hostSlot.GetValue(null) >= 0; }
            catch { _hostSlot = null; return false; }
        }

        private static bool StoreScriptRunning() =>
            Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, StoreScriptHash) > 0;

        private static void End(string why)
        {
            Function.Call(Hash.TERMINATE_ALL_SCRIPTS_WITH_THIS_NAME, StoreScript);
            Log.Write("StoreHoldUps", "ended GTA's " + StoreScript + " (" + why + ")");
        }

        // GTA6Hud's Armed: a gun, not fists, a melee weapon or something thrown
        private static bool AimingAGun(Ped player)
        {
            Weapon w = player.Weapons.Current;
            if (w == null || w.Hash == WeaponHash.Unarmed || w.Group == WeaponGroup.Melee || w.Group == WeaponGroup.Thrown)
            {
                return false;
            }
            return Function.Call<bool>(Hash.IS_PLAYER_FREE_AIMING, Game.Player) ||
                   Function.Call<bool>(Hash.IS_PLAYER_TARGETTING_ANYTHING, Game.Player);
        }

        private static Ped AimedClerk()
        {
            OutputArgument target = new OutputArgument();
            Entity e = null;
            if (Function.Call<bool>(Hash.GET_ENTITY_PLAYER_IS_FREE_AIMING_AT, Game.Player, target))
            {
                e = target.GetResult<Entity>();
            }
            if (e == null)
            {
                OutputArgument locked = new OutputArgument();
                if (Function.Call<bool>(Hash.GET_PLAYER_TARGET_ENTITY, Game.Player, locked))
                {
                    e = locked.GetResult<Entity>();
                }
            }
            Ped ped = e as Ped;
            if (ped == null || !ped.Exists() || ped.IsDead || ped.Model.Hash != ClerkModel)
            {
                return null;
            }
            return ped;
        }
    }
}
