using System;
using GTA;

namespace ViExtras
{
    /// <summary>
    /// GitHub #39 (Xbox 360 pad: "press X to open the car hood: the hood opens but the player also jumps"). GTA6Hud's
    /// world prompts take Square / X (FrontendX) on a pad and hold off only that control, but on foot the same button is
    /// GTA's Jump, so every press at a prompt also jumped. While one of GTA6Hud's E / Square prompts is on screen (its
    /// ViPromptFrame, this frame or the last; N55), on foot with a pad, Jump is held off. Keyboard is untouched.
    /// ViExtras.ini [Prompts] NoJumpAtPrompt = False: as before.
    /// </summary>
    public sealed class PromptNoJump : Script
    {
        public PromptNoJump()
        {
            Paths.Init(this);
            if (!Config.Get("Prompts", "NoJumpAtPrompt", true)) return;
            Tick += OnTick;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (Game.LastInputMethod != InputMethod.GamePad || !HudBridge.Gta6HudPromptUp) return;
            Ped p = Game.Player.Character;
            if (p == null || !p.Exists() || p.IsInVehicle()) return;
            Game.DisableControlThisFrame(Control.Jump);
        }
    }
}
