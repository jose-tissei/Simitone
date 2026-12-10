using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using FSO.Common.Input;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace Simitone.Tests
{
    [Trait("Req", "HOOK-01")]
    public class TestInputStateTests
    {
        DateTime now = new DateTime(2026, 1, 1);
        TestInputState New() => new TestInputState(() => now);

        [Fact]
        public void DisabledUntilEnable()
        {
            var s = New();
            Assert.Equal("ok", s.Handle("mouse 10 20"));
            Assert.Null(s.Mouse());
            Assert.Null(s.Keyboard());
            Assert.Equal("ok enabled=False", s.Handle("ping"));
            s.Handle("enable");
            Assert.Equal("ok enabled=True", s.Handle("ping"));
            Assert.Equal(10, s.Mouse().Value.X);
        }

        [Fact]
        public void MouseButtonsWheelAndKeys()
        {
            var s = New();
            s.Handle("enable");
            s.Handle("mouse 300 200");
            s.Handle("down l");
            s.Handle("down r");
            s.Handle("wheel 120");
            s.Handle("wheel -40");
            s.Handle("keydown LeftControl");
            s.Handle("keydown escape"); // case-insensitive
            var m = s.Mouse().Value;
            Assert.Equal((300, 200, 80), (m.X, m.Y, m.ScrollWheelValue));
            Assert.Equal(ButtonState.Pressed, m.LeftButton);
            Assert.Equal(ButtonState.Pressed, m.RightButton);
            Assert.Equal(ButtonState.Released, m.MiddleButton);
            var k = s.Keyboard().Value;
            Assert.True(k.IsKeyDown(Keys.LeftControl) && k.IsKeyDown(Keys.Escape));
            s.Handle("up l");
            s.Handle("keyup escape");
            Assert.Equal(ButtonState.Released, s.Mouse().Value.LeftButton);
            Assert.False(s.Keyboard().Value.IsKeyDown(Keys.Escape));
        }

        [Theory]
        [InlineData("", "err empty command")]
        [InlineData("fly", "err unknown command")]
        [InlineData("mouse 10", "err missing argument 2 for mouse")]
        [InlineData("mouse x 1", "err not a number: x")]
        [InlineData("down q", "err button is l|r|m")]
        [InlineData("keydown NotAKey", "err unknown key NotAKey")]
        [InlineData("keydown 99999", "err unknown key 99999")]
        public void BadCommandsReplyErrNeverThrow(string line, string reply) => Assert.Equal(reply, New().Handle(line));

        [Fact]
        public void IdleDriverReleasesEverything()
        {
            var s = New();
            s.Handle("enable");
            s.Handle("down l");
            s.Handle("keydown A");
            now = now.AddSeconds(TestInputState.IdleSeconds + 1);
            Assert.False(s.Enabled);
            Assert.Null(s.Mouse());
            s.Handle("enable");
            Assert.Equal(ButtonState.Released, s.Mouse().Value.LeftButton);
            Assert.False(s.Keyboard().Value.IsKeyDown(Keys.A));
        }

        [Fact]
        public void DisableResets()
        {
            var s = New();
            s.Handle("enable");
            s.Handle("down m");
            s.Handle("disable");
            Assert.Null(s.Mouse());
        }
    }

    [Trait("Req", "HOOK-01")]
    public class PipeInputSourceTests
    {
        [Fact]
        public void RegisteredVerbsGoToTheirHandlerAndKeepTheGameActive()
        {
            var src = new PipeInputSource();
            var got = new List<string>();
            int frames = 0;
            src.AddCommands(new HashSet<string> { "sims" }, p => { got.Add(string.Join(" ", p)); return "ok 2"; }, () => frames++);
            Assert.False(src.IsActive(false));
            Assert.Equal("ok 2", src.Handle("sims  Bob"));
            Assert.Equal(new[] { "sims Bob" }, got);
            Assert.True(src.IsActive(false)); // game-control needs frames while in the background
            Assert.Equal("ok enabled=False", src.Handle("ping")); // input verbs still reach the state
            src.Poll();
            Assert.Equal(1, frames);
        }

        [Fact]
        public void HandlerExceptionBecomesErr()
        {
            var src = new PipeInputSource();
            src.AddCommands(new HashSet<string> { "boom" }, p => throw new InvalidOperationException("no lot"));
            Assert.Equal("err no lot", src.Handle("boom"));
        }

        [Fact]
        public void EnabledSourceOverridesFocusAndDevices()
        {
            var src = new PipeInputSource();
            src.Handle("enable");
            src.Handle("mouse 5 6");
            Assert.True(src.IsActive(false));
            Assert.Equal(5, src.GetMouse().X);
        }

        [Fact]
        public void DefaultSourceIsTheRealDevices() => Assert.IsType<RealInputSource>(InputSource.Current);

        [Fact]
        public void PipeRoundTrip()
        {
            var name = "simitone-test-unit-" + Guid.NewGuid().ToString("N");
            var src = new PipeInputSource(pipeName: name);
            src.Start();
            using var c = new NamedPipeClientStream(".", name, PipeDirection.InOut);
            c.Connect(5000);
            var w = new StreamWriter(c) { AutoFlush = true }; // the reader owns the stream
            var r = new StreamReader(c);
            w.WriteLine("enable"); Assert.Equal("ok", r.ReadLine());
            w.WriteLine("mouse 7 8"); Assert.Equal("ok", r.ReadLine());
            w.WriteLine("nope"); Assert.Equal("err unknown command", r.ReadLine());
            Assert.Equal(8, src.GetMouse().Y);
        }
    }

    [Trait("Req", "HOOK-02")]
    public class UnfocusedInputTests
    {
        [Fact]
        public void ThePlayersClicksDoNotReachAGameWithoutTheFocus()
        {
            var source = new PipeInputSource();
            source.RealMouse = () => new MouseState(40, 50, 120, ButtonState.Pressed, ButtonState.Pressed, ButtonState.Pressed,
                ButtonState.Released, ButtonState.Released);

            source.IsActive(false);
            var away = source.GetMouse();
            Assert.Equal((40, 50, 120), (away.X, away.Y, away.ScrollWheelValue));
            Assert.Equal(ButtonState.Released, away.LeftButton);
            Assert.Equal(ButtonState.Released, away.RightButton);
            Assert.Equal(ButtonState.Released, away.MiddleButton);

            source.IsActive(true);
            Assert.Equal(ButtonState.Pressed, source.GetMouse().LeftButton);
        }
    }
}
