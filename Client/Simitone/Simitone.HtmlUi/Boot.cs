using System;

namespace Simitone.Conversations
{
    // The two things HtmlSurface asks of its host. In the patched build they come from the injected module's Boot.
    internal static class Boot
    {
        public static string GameDir => AppContext.BaseDirectory;
        public static void Log(string message) => System.Diagnostics.Debug.WriteLine(message);
    }
}
