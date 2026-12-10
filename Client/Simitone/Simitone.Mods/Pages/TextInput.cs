using System.Text;
using FSO.Common.Rendering.Framework.IO;
using FSO.Common.Rendering.Framework.Model;
using Microsoft.Xna.Framework.Input;

namespace Simitone.Mods.Pages
{
    /// <summary>Typing into a field of a page, with the game's own text routine.</summary>
    internal static class TextInput
    {
        /// <summary>Applies this frame's keys to <paramref name="text"/>; true when it changed.</summary>
        public static bool Apply(StringBuilder text, UpdateState state, int limit)
        {
            var was = text.ToString();
            state.InputManager.ApplyKeyboardInput(text, state, -1, -1, true);
            // a keyboard that only reports key presses (no text events, like the test hook) still types letters, digits and space
            if ((state.FrameTextInput == null || state.FrameTextInput.Count == 0) && text.ToString() == was)
            {
                var shift = state.KeyboardState.IsKeyDown(Keys.LeftShift) || state.KeyboardState.IsKeyDown(Keys.RightShift);
                foreach (var key in state.NewKeys)
                {
                    if (!((key >= Keys.A && key <= Keys.Z) || (key >= Keys.D0 && key <= Keys.D9) || key == Keys.Space)) continue;
                    var c = InputManager.TranslateChar(key, shift, state.KeyboardState.CapsLock, false);
                    if (c != 0) text.Append(c);
                }
            }
            text.Replace("\r", "").Replace("\n", "").Replace("\t", "");
            if (text.Length > limit) text.Length = limit;
            return text.ToString() != was;
        }
    }
}
