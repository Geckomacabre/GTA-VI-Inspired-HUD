

using System;
using System.IO;
using System.Reflection;
using GTA;

namespace ViSwitch
{
    public partial class ViSwitch
    {
        int _diedAs = -1, _diedAt;          // 3 Lucia, 4 Jason; real ms
        int _respawnedSince = -1;
        MethodInfo _mBecomeModel;
        bool _becomeLooked;
        const ulong IS_FADED_IN = 0x5A859503B0C08678;                  // IS_SCREEN_FADED_IN
        // GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH (0x2C83A9DA6BBFC4F1 here before: no such native)
        const ulong RESPAWN_THREADS = THREADS;
        int _putBack = -1;                  // [Switcher] RespawnPutBack, read at the first death as Lucia / Jason: 1 on, 0 off

        bool PutBackOn()
        {
            if (_putBack < 0)
            {
                _putBack = ReadIniBool(Path.Combine(BaseDirectory, "ViExtras.ini"), "Switcher", "RespawnPutBack", true) ? 1 : 0;
                Log("[Switcher] RespawnPutBack " + (_putBack == 1));
            }
            return _putBack == 1;
        }

        void KeepWhoDied(int ped)
        {
            int now = RealNow();
            int who = CurrentIndex(ped);
            bool down = Call<bool>(ENTITY_DEAD, ped, false) || Call<bool>(ARRESTED, Game.Player.Handle, true);
            if (who >= 3)
            {
                if (down && _diedAs != who) { _diedAs = who; Log("went down as " + (who == 3 ? "Lucia" : "Jason") + " (dead or arrested): will be put back after the respawn"); }
                if (down) _diedAt = now;
                else if (_diedAs >= 0 && _diedAs != who) _diedAs = -1;
                _respawnedSince = -1;
                return;
            }
            if (_diedAs < 0) return;
            if (!PutBackOn()) { Log("respawn: [Switcher] RespawnPutBack = False: staying " + (who >= 0 ? StoryNames[who] : "as the game gave back")); _diedAs = -1; return; }
            if (now - _diedAt > 120000) { Log("respawn: gave up putting " + (_diedAs == 3 ? "Lucia" : "Jason") + " back (over two minutes)"); _diedAs = -1; return; }
            if (who < 0 || down || _busy || _chainTarget >= 0 || _flyTo != null) { _respawnedSince = -1; return; }
            // the respawn is over: the game is faded in, its respawn script has ended, no switch is under way; held for 1.5 s
            // and the player is back in control, on foot, with no cutscene (the hospital's or the police station's own
            // scene done); his model is asked for meanwhile, so GTA6Hud's model change doesn't wait for it
            bool over = Call<bool>(IS_FADED_IN) && Call<int>(RESPAWN_THREADS, Game.GenerateHash("respawn_controller")) == 0
                        && !Call<bool>(SWITCH_IN_PROGRESS) && !Game.IsPaused
                        && Call<bool>(CONTROL_ON, Call<int>(PLAYER_ID)) && !Call<bool>(CUTSCENE_PLAYING) && !Call<bool>(IN_VEHICLE, ped, false);
            if (!over) { _respawnedSince = -1; return; }
            int want = _diedAs == 3 ? _lucia : _jason;
            if (_respawnedSince < 0) { _respawnedSince = now; Call(MODEL_REQUEST, want); }
            if (now - _respawnedSince < 1500) return;
            if (!Call<bool>(MODEL_LOADED, want))
            {
                Call(MODEL_REQUEST, want);
                if (now - _respawnedSince < 8000) return;
                Log("respawn: " + (_diedAs == 3 ? "Lucia" : "Jason") + "'s model didn't load in 8 s; staying " + StoryNames[who]);
                _diedAs = -1; _respawnedSince = -1;
                return;
            }
            int target = _diedAs;
            _diedAs = -1;
            _respawnedSince = -1;
            if (target == 4 && !_jasonOn) { Log("respawn: Jason's model isn't in the game; staying " + StoryNames[who]); return; }
            if (!_becomeLooked)
            {
                _becomeLooked = true;
                _mBecomeModel = _hud?.GetType().GetMethod("BecomeModel", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            }
            if (_mBecomeModel == null) { Log("respawn: GTA6Hud has no BecomeModel; staying " + StoryNames[who]); return; }
            try
            {
                Ped me = (Ped)Entity.FromHandle(ped);
                int model = target == 3 ? _lucia : _jason;
                Log("respawn: the game gave back " + StoryNames[who] + "; making the player " + (target == 3 ? "Lucia" : "Jason") + " again");
                _mBecomeModel.Invoke(_hud, new object[] { me, model });
                // GTA6Hud gives up quietly (a model it can't load, or not in the game): then the player is still the
                // story character, who mustn't be noted as Lucia (GTA6Hud would switch the player into himself)
                if (Call<int>(ENTITY_MODEL, Me()) != model) { Log("respawn: the model change didn't happen; staying " + StoryNames[who]); return; }
                _jasonHostPed = null;
                if (target == 4) { _jasonHost = who; _jasonPed = Game.Player.Character; if (ApplyLook(_jasonPed)) Log("respawn: Jason in his saved look"); HudLucia(true, who); }
                else
                {
                    _fHostPed?.SetValue(_hud, null);        // no host ped to fly back to: GTA6Hud turns the player back in place
                    HudLucia(true, who);
                    _fLuciaPed?.SetValue(_hud, Game.Player.Character);
                    _mLuciaSave?.Invoke(_hud, null);
                }
            }
            catch (Exception ex) { Log("respawn: couldn't put " + (target == 3 ? "Lucia" : "Jason") + " back: " + (ex.InnerException ?? ex).Message); }
        }
    }
}
