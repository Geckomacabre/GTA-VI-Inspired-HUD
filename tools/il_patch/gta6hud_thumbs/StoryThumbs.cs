

using System;
using System.Collections.Generic;
using System.Globalization;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace GTA6Hud
{
    internal static class Lay
    {
        public static float CanvasWidth => 1080f;
    }

    internal static class Scene
    {
        public static bool On;

        public static void Tex(string txd, string tex, float x, float y, float w, float h, System.Drawing.Color c, float rot = 0f, bool sprite = false) { }
    }

    internal static class UiFx
    {
        public static void Box(ref float x, ref float y, ref float w, ref float h) { }
    }

    public class GTA6Hud : Script
    {
        // ---- existing in GTA6Hud.dll ----
        private sealed class WItem
        {
            public string Cat;
            public string Src;
            public int Comp;
            public int Anchor;
            public int Local;
            public int[] SrcTex;
            public string[] Enums;
            public int[] Outfit;

            public bool Story => Cat == "STORY";

            public bool IsOutfit => Outfit != null;
        }

        private string _wPed;
        private readonly HashSet<string> _wTxds = new HashSet<string>();
        private static readonly System.Drawing.Color WGrey;

        private Camera _wCam;
        private Vector3 _wCamLook;
        private Vector3 _wCamPos;
        private WItem WCurrent => null;
        private bool BarberCamera(Ped p, bool snap) { return false; }
        private static string CamCat(WItem it) { return null; }
        private static float WardrobeClearance(Vector3 from, Vector3 to, Ped p) { return 0f; }

        private readonly struct ShopStand
        {
            public readonly string Key;
            public readonly Vector3 A;
            public readonly Vector3 B;
            public readonly Vector3 Rack;
            public readonly float Width;
        }

        private static readonly ShopStand[] ShopStands;
        private int _wStandNear = -1;
        private void DrawShopPrompt(string label) { }
        internal static bool ViDrawAt(GTA6Hud self, Vector3 at, string label, string glyph, string key) { return false; }

        private void TextPx(string s, float x, float capTop, float cap, System.Drawing.Color c, Alignment a, Font f = (Font)4) { }

        // DrawThumb's body is 2.8.2's with the story branch asking ViStoryThumb first.
        private void DrawThumb(WItem it, int colour, float x, float y, float size)
        {
            if (it.Story)
            {
                if (!ViStoryThumb(it, colour, x, y, size))
                {
                    TextPx((colour + 1).ToString(CultureInfo.InvariantCulture), x + size * 0.5f, y + size * 0.5f - 14f, 24f, WGrey, (Alignment)0, (Font)4);
                }
                return;
            }
            int num = it.SrcTex[Math.Min(colour, it.SrcTex.Length - 1)];
            uint num2 = (uint)Game.GenerateHash(it.Src);
            string text = "luth_" + (num2 % 64).ToString("00", CultureInfo.InvariantCulture);
            string text2 = num2.ToString("x8", CultureInfo.InvariantCulture) + "_" + num.ToString(CultureInfo.InvariantCulture);
            if (_wTxds.Add(text))
            {
                Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, text, false);
            }
            if (Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, text))
            {
                ViThumbSprite(text, text2, x, y, size);
            }
        }

        // UpdateWardrobeCamera's body is 2.8.2's with the character's directions taken once per menu camera.
        private void UpdateWardrobeCamera(Ped p, bool snap)
        {
            if (!BarberCamera(p, snap) && !(_wCam == (Camera)null) && _wCam.Exists())
            {
                float num;
                float num2;
                float num3;
                switch (CamCat(WCurrent))
                {
                    case "LEGS":
                        num = -0.42f;
                        num2 = 2f;
                        num3 = 0.15f;
                        break;
                    case "SHOES":
                        num = -0.85f;
                        num2 = 1.25f;
                        num3 = 0.35f;
                        break;
                    case "HATS":
                    case "GLASSES":
                    case "HAIR":
                        num = 0.62f;
                        num2 = 0.95f;
                        num3 = 0.02f;
                        break;
                    case "OUTFIT":
                        num = -0.05f;
                        num2 = 2.6f;
                        num3 = 0.1f;
                        break;
                    default:
                        num = 0.18f;
                        num2 = 1.85f;
                        num3 = 0.12f;
                        break;
                }
                if (_viCamFor != _wCam.Handle)
                {
                    _viCamFor = _wCam.Handle;
                    _viCamFwd = p.ForwardVector;
                    _viCamRight = p.RightVector;
                }
                Vector3 forwardVector = _viCamFwd;
                Vector3 rightVector = _viCamRight;
                Vector3 val = p.Position + new Vector3(0f, 0f, num) + rightVector * (num2 * 0.22f);
                Vector3 val2 = p.Position + new Vector3(0f, 0f, num + num3) + forwardVector * num2 + rightVector * (num2 * 0.22f);
                float num4 = WardrobeClearance(val, val2, p);
                Vector3 val3 = val2 - val;
                float num5 = val3.Length();
                if (num4 < num5)
                {
                    val2 = val + (val2 - val) * (Math.Max(0.35f, num4 - 0.25f) / num5);
                }
                float num6 = (snap ? 1f : (1f - (float)Math.Exp(-6f * Math.Min(Game.LastFrameTime, 0.1f))));
                _wCamLook = (snap ? val : (_wCamLook + (val - _wCamLook) * num6));
                _wCamPos = (snap ? val2 : (_wCamPos + (val2 - _wCamPos) * num6));
                _wCam.Position = _wCamPos;
                _wCam.PointAt(_wCamLook);
            }
        }

        // ---- NEW ----

        // DrawWardrobePrompt's call to DrawShopPrompt comes here (--redirect-call): the stand's prompt on its rack.
        private void ViStandPrompt(string label)
        {
            if (_wStandNear >= 0 && ShopStands != null && _wStandNear < ShopStands.Length
                && ViDrawAt(this, ShopStands[_wStandNear].Rack, label.ToUpperInvariant(), "square", "E"))
            {
                return;
            }
            DrawShopPrompt(label);
        }
        private int _viCamFor;       // the menu camera _viCamFwd / _viCamRight were taken for
        private Vector3 _viCamFwd;   // the character's forward and right when it was made
        private Vector3 _viCamRight;

        private static int _viThumbJasonFor;     // the model _viThumbJasonTxd was worked out for
        private static string _viThumbJasonTxd;

        // Jason's pictures (in the Jason kit): his pieces are his model's own drawables (ViPieces), and the two
        // versions players use have different ones, so each has its dictionary, named after how many drawables
        // he has of components 1, 2, 3, 4 and 6: vist_j + joaat("n1.n2.n3.n4.n6") as x8 (tools\storythumbs\render\jason.py).
        private static string ViJasonThumbTxd()
        {
            Ped p = Game.Player.Character;
            int model = p.Model.Hash;
            if (_viThumbJasonTxd == null || _viThumbJasonFor != model)
            {
                string sig = "";
                for (int i = 0; i < 5; i++)
                {
                    int comp = i == 4 ? 6 : i + 1;   // 1, 2, 3, 4, 6 (no array initialiser: it would need a type the real DLL lacks)
                    if (i > 0)
                    {
                        sig += ".";
                    }
                    sig += Function.Call<int>(Hash.GET_NUMBER_OF_PED_DRAWABLE_VARIATIONS, p.Handle, comp).ToString(CultureInfo.InvariantCulture);
                }
                _viThumbJasonTxd = "vist_j" + ((uint)Game.GenerateHash(sig)).ToString("x8", CultureInfo.InvariantCulture);
                _viThumbJasonFor = model;
            }
            return _viThumbJasonTxd;
        }

        // A story piece's picture, if there is one: true when drawn.
        private bool ViStoryThumb(WItem it, int colour, float x, float y, float size)
        {
            string ped = _wPed == "player_zero" ? "m" : _wPed == "player_one" ? "f" : _wPed == "player_two" ? "t" : _wPed == "jason" ? "j" : null;
            if (ped == null)
            {
                return false;
            }
            string txd;
            string tex;
            if (ped == "j")
            {
                if (it.IsOutfit || it.Comp < 0 || it.SrcTex == null || it.SrcTex.Length == 0)
                {
                    return false;
                }
                txd = ViJasonThumbTxd();
                tex = "c" + it.Comp.ToString(CultureInfo.InvariantCulture) + "_" + it.Local.ToString(CultureInfo.InvariantCulture) + "_"
                    + it.SrcTex[Math.Max(0, Math.Min(colour, it.SrcTex.Length - 1))].ToString(CultureInfo.InvariantCulture);
            }
            else if (it.IsOutfit)
            {
                if (it.Enums == null || it.Enums.Length == 0 || it.Enums[0] == null)
                {
                    return false;
                }
                txd = "vist_" + ped + "_of";
                tex = it.Enums[0].ToLowerInvariant();
            }
            else
            {
                if (it.SrcTex == null || it.SrcTex.Length == 0)
                {
                    return false;
                }
                int t = it.SrcTex[Math.Max(0, Math.Min(colour, it.SrcTex.Length - 1))];
                txd = "vist_" + ped + "_" + (it.Comp >= 0 ? "c" + it.Comp.ToString(CultureInfo.InvariantCulture) : "p" + it.Anchor.ToString(CultureInfo.InvariantCulture));
                tex = it.Local.ToString(CultureInfo.InvariantCulture) + "_" + t.ToString(CultureInfo.InvariantCulture);
            }
            if (_wTxds.Add(txd))
            {
                Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, txd, false);
            }
            if (!Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, txd))
            {
                return false;
            }
            // a texture the dictionary doesn't hold measures 4 x 4
            Vector3 res = Function.Call<Vector3>(Hash.GET_TEXTURE_RESOLUTION, txd, tex);
            if (res.X < 8f)
            {
                return false;
            }
            ViThumbSprite(txd, tex, x, y, size);
            return true;
        }

        // DrawThumb's drawing, as it was for Lucia's pictures.
        private void ViThumbSprite(string txd, string tex, float x, float y, float size)
        {
            float canvasWidth = Lay.CanvasWidth;
            float w = size;
            float h = size;
            UiFx.Box(ref x, ref y, ref w, ref h);
            size = w;
            if (Scene.On)
            {
                Scene.Tex(txd, tex, x, y, size, size, System.Drawing.Color.White);
            }
            else
            {
                Function.Call(Hash.DRAW_SPRITE, txd, tex, (x + size * 0.5f) / canvasWidth, (y + size * 0.5f) / 1080f, size / canvasWidth, size / 1080f, 0f, 255, 255, 255, 255, false, 0);
            }
        }
    }
}
