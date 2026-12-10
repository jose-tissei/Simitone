using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using FSO.Common.Rendering.Framework.Model;
using FSO.SimAntics;
using FSO.SimAntics.NetPlay.Model.Commands;
using Microsoft.Xna.Framework.Input;
using Simitone.Conversations;
using Simitone.Mods.Conversations;

namespace Simitone.Mods.Pages
{
    /// <summary>What the Talk sheet asks.</summary>
    public class TalkAsk
    {
        public VM Vm;
        public VMEntity Speaker;
        public string SpeakerName, ListenerName, Prompt;
        public List<TalkRow> Rows = new List<TalkRow>();
        /// <summary>The "three lines to say" variant: the rows are the tones, there is no free text.</summary>
        public bool Lines;
        public string Tone = "gentle";
        public double[] ToneAdj = new double[3];
    }

    /// <summary>
    /// The Talk sheet (ui/talk_sheet.html) in place of the engine's three-button dialog. The game waits on the Sim's thread
    /// exactly as with that dialog, and the sheet answers with the same command. Leaving it any other way (another window,
    /// the lot going away) answers "never mind", so the game is never left waiting.
    /// </summary>
    public class TalkSheetPage : HtmlPage
    {
        /// <summary>The response code of "Never mind"; the rows use 0..2.</summary>
        public const byte NeverMind = 255;
        private const string Page = "talk_sheet.html";

        private readonly ConversationsModule _module;
        private readonly StringBuilder _text = new StringBuilder();
        private TalkAsk _ask;
        private int _selected;
        private string _tone = "gentle", _dataKey = "";
        private bool _enterWasDown;

        public override bool PausesGame => false; // the engine has stopped the clock itself

        public TalkSheetPage(ModContext context, ConversationsModule module) : base(context, Page) => _module = module;

        /// <summary>Set before opening.</summary>
        public void Show(TalkAsk ask)
        {
            Answer(NeverMind, ""); // an unanswered one (two Sims asking at once) is let go
            _ask = ask;
            _selected = 0;
            _tone = ask.Tone ?? "gentle";
            _text.Clear();
            _dataKey = "";
        }

        public override void Attach()
        {
            _enterWasDown = true;
            base.Attach();
        }

        public override void Detach()
        {
            Answer(NeverMind, "");
            base.Detach();
        }

        private static bool Waiting(TalkAsk ask) => ask.Vm.GlobalBlockingDialog != null || !ask.Vm.TS1;

        private void Answer(byte code, string reply)
        {
            var ask = _ask;
            _ask = null;
            if (ask == null || !Waiting(ask)) return;
            ask.Vm.SendCommand(new VMNetDialogResponseCmd { ActorUID = ask.Speaker?.PersistID ?? 0, ResponseCode = code, ResponseText = reply });
            if (ask.Vm.SpeedMultiplier == 0) ask.Vm.SpeedMultiplier = 1;
        }

        private void Reply(byte code, string reply)
        {
            Answer(code, reply);
            Close();
        }

        private void Say()
        {
            var code = _selected;
            var words = _text.ToString().Trim();
            if (words.Length > 0 && !_ask.Lines && _ask.Rows.Count > 1) code = Classify(words, _selected);
            Reply((byte)code, TalkSheetPageData.EncodeReply(_tone, words));
        }

        // the player's own words can steer to another of the offered topics: Laya reads which one they are about
        private int Classify(string words, int fallback)
        {
            if (!_module.Laya.Available) return fallback;
            var scores = _module.Laya.ScoreChoices(_ask.SpeakerName + " says to " + _ask.ListenerName + ": \"" + words + "\"",
                "Which of these topics is this about?", _ask.Rows.Select((r, i) => i + "|" + r.Title).ToList());
            if (scores == null) return fallback;
            string best = null;
            var top = 0.5; // a clear match only; otherwise the row the player picked stays
            foreach (var pair in scores)
                if (pair.Value > top)
                {
                    top = pair.Value;
                    best = pair.Key;
                }
            return best != null && int.TryParse(best.Split('|')[0], out var row) && row >= 0 && row < _ask.Rows.Count ? row : fallback;
        }

        protected override void Act(string action)
        {
            if (_ask == null) return;
            if (action == "close" || action == "never") Reply(NeverMind, "");
            else if (action == "say") Say();
            else if (action == "memory") _module.OpenMemory(overSheet: true); // a read-only side trip: the sheet stays behind
            else if (action.StartsWith("pick-") && int.TryParse(action.Substring(5), out var row) && row >= 0 && row < _ask.Rows.Count)
            {
                _selected = row;
                if (_ask.Lines) Say();
            }
            else if (action.StartsWith("tone-")) _tone = action.Substring(5);
        }

        protected override void Escape() => Act("never");
        protected override void ClickOutside() { } // an answer is needed: a stray click must not give one

        protected override bool Input(UpdateState state)
        {
            // answered some other way (the test harness, or the VM moved on)
            if (_ask == null || !Waiting(_ask))
            {
                _ask = null;
                Close();
                return false;
            }
            var enter = state.KeyboardState.IsKeyDown(Keys.Enter);
            if (_module.MemoryOpen)
            {
                _enterWasDown = true;
                return false;
            }
            if (enter && !_enterWasDown)
            {
                _enterWasDown = true;
                Act("say");
                return false;
            }
            _enterWasDown = enter;

            // 1-3 pick a row while nothing has been typed (then digits are text)
            if (_text.Length == 0)
                foreach (var key in state.NewKeys)
                {
                    var row = key >= Keys.D1 && key <= Keys.D9 ? key - Keys.D1
                        : key >= Keys.NumPad1 && key <= Keys.NumPad9 ? key - Keys.NumPad1 : -1;
                    if (row < 0 || row >= _ask.Rows.Count) continue;
                    Act("pick-" + row);
                    return false;
                }
            if (!_ask.Lines) TextInput.Apply(_text, state, 120);
            return true;
        }

        protected override void Prepare()
        {
            if (_ask == null) return;
            var words = _text.ToString();
            var theme = _module.Theme;
            var key = _selected + "|" + _tone + "|" + words + "|" + theme;
            Surface.Theme = theme;
            if (key == _dataKey) return;
            _dataKey = key;
            Surface.SetData(TalkSheetPageData.Build(_ask.SpeakerName, _ask.ListenerName, _ask.Prompt, _ask.Rows, _selected, _tone, _ask.Lines,
                words, _ask.ToneAdj, !_ask.Lines), key);
            Surface.Invalidate();
        }
    }
}
