using Microsoft.Xna.Framework.Audio;
using System.Runtime.InteropServices;

namespace Simitone.Windows
{
    /// <summary>
    /// Test runs (-testhook, or -background) must not get in the way of whoever is using the computer: the window opens behind every
    /// other window, gives the keyboard focus straight back and plays no sound. Screenshots and test input work the
    /// same. -foreground turns this off. (Off-screen does not work: the game's presents are not captured there.)
    /// </summary>
    internal static class BackgroundWindow
    {
        public static bool Enabled;

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out int process);

        /// <summary>Whether the window in front is one of ours.</summary>
        public static bool IsForeground()
        {
            GetWindowThreadProcessId(GetForegroundWindow(), out var process);
            return process == Environment.ProcessId;
        }

        static readonly IntPtr Bottom = new IntPtr(1);
        const uint NoSize = 0x1, NoMove = 0x2, NoActivate = 0x10;

        /// <summary>Call before the game window exists: the window that has the focus now.</summary>
        public static IntPtr CurrentFocus() => GetForegroundWindow();

        public static void Apply(Microsoft.Xna.Framework.Game game, IntPtr previousFocus)
        {
            // test runs are silent, unless a test asks to measure the sound (SIMITONE_TEST_SOUND=1)
            if (Environment.GetEnvironmentVariable("SIMITONE_TEST_SOUND") != "1") SoundEffect.MasterVolume = 0f;
            var form = Control.FromHandle(game.Window.Handle) as Form;
            if (form == null) return; // not the DirectX window (OpenGL is not used by tests)

            var startup = DateTime.UtcNow;
            bool Starting() => DateTime.UtcNow - startup < TimeSpan.FromSeconds(30);
            void SendBack()
            {
                // only while starting up: later, bringing the game forward from the taskbar is the user's own choice
                if (!Starting()) return;
                if (form.TopMost) form.TopMost = false;
                SetWindowPos(form.Handle, Bottom, 0, 0, 0, 0, NoSize | NoMove | NoActivate);
                if (previousFocus != IntPtr.Zero && GetForegroundWindow() == form.Handle) SetForegroundWindow(previousFocus);
            }
            form.Opacity = 0; // invisible until it is behind the others, so it does not flash on top
            form.Shown += (s, e) => { SendBack(); form.Opacity = 1; SendBack(); };
            form.Activated += (s, e) => SendBack();
            form.SizeChanged += (s, e) => SendBack(); // MonoGame sizes it again after showing it
            form.LocationChanged += (s, e) => SendBack();
        }
    }
}
