using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Simitone.Conversations;
using Simitone.Mods.Conversations;
using Xunit;

namespace Simitone.Mods.Tests
{
    /// <summary>A classifier that cannot be had costs one log line and nothing else (CONV-02).</summary>
    [Trait("Req", "CONV-02")]
    public class LayaFallbackTests
    {
        private class Server : ILayaServer
        {
            public int Connects;
            public bool Disposed;
            public Func<string> Answer;
            public string Connect(LayaClient client)
            {
                Interlocked.Increment(ref Connects);
                return Answer();
            }
            public void Dispose() => Disposed = true;
        }

        private static (List<string> Log, Server Server) Play(Func<string> answer, bool enabled = true)
        {
            var log = new List<string>();
            var server = new Server { Answer = answer };
            var module = new ConversationsModule(server: server);
            var host = new ModHost(new ModsConfig(), log.Add);
            host.Register(module);
            host.Start();
            module.Enabled = enabled;
            for (var tick = 0; tick < 50; tick++)
            {
                host.OnTick(null, (uint)tick);
                Thread.Sleep(2);
            }
            host.Stop();
            return (log, server);
        }

        [Fact]
        public void AServerThatDoesNotStartIsReportedOnce()
        {
            var (log, server) = Play(() => "server did not become healthy");
            Assert.Single(log, l => l.Contains("Laya is not available") && l.Contains("did not become healthy"));
            Assert.Equal(1, server.Connects);
            Assert.True(server.Disposed);
        }

        [Fact]
        public void AStartThatThrowsIsReportedOnceAndDoesNotFaultTheModule()
        {
            var (log, _) = Play(() => throw new InvalidOperationException("no python"));
            Assert.Single(log, l => l.Contains("Laya is not available") && l.Contains("no python"));
            Assert.DoesNotContain(log, l => l.StartsWith("ModHost fault"));
        }

        [Fact]
        public void AWorkingServerSaysNothing()
        {
            var (log, server) = Play(() => null);
            Assert.DoesNotContain(log, l => l.Contains("Laya"));
            Assert.Equal(1, server.Connects);
        }

        [Fact]
        public void SwitchedOffNoServerIsStarted()
        {
            var (_, server) = Play(() => null, enabled: false);
            Assert.Equal(0, server.Connects);
        }
    }
}
