using System;
using Simitone.Conversations;

namespace Simitone.Mods.Conversations
{
    /// <summary>Where the classifier behind the conversations comes from.</summary>
    public interface ILayaServer : IDisposable
    {
        /// <summary>
        /// Points <paramref name="client"/> at a running server; slow, so never on the game thread. Returns null when it
        /// worked, otherwise why not.
        /// </summary>
        string Connect(LayaClient client);
    }

    /// <summary>
    /// The server the game starts for itself and takes down with it. SIMITONE_LAYA_URL (and SIMITONE_LAYA_KEY) point at an
    /// already running one instead, for development and tests.
    /// </summary>
    public class LayaServer : ILayaServer
    {
        private readonly LayaHost _host = new LayaHost();

        public string Connect(LayaClient client)
        {
            var url = Environment.GetEnvironmentVariable("SIMITONE_LAYA_URL");
            if (!string.IsNullOrEmpty(url))
            {
                client.Configure(url, Environment.GetEnvironmentVariable("SIMITONE_LAYA_KEY"));
                return null;
            }
            if (!_host.Start(AppContext.BaseDirectory)) return _host.Status;
            client.Configure(_host.BaseUrl, _host.ApiKey);
            return null;
        }

        public void Dispose() => _host.Stop();
    }
}
