using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using FSO.Client;
using FSO.Client.UI.Framework;
using FSO.SimAntics;
using Simitone.Client.UI.Screens;
using Simitone.Conversations;

namespace Simitone.Mods.Conversations
{
    /// <summary>What one conversation step decided.</summary>
    public class ConvoDecision
    {
        public string Interaction;
        public Tone Tone;
        /// <summary>The outcome the game computed and the one it got back: at most one step apart.</summary>
        public int GameOutcome, Outcome;
        public string Line, Reply;
    }

    /// <summary>
    /// Social interactions with words (CONV-01): the player picks one of three lines, the receiver's temperament moves the
    /// outcome by at most one step, and both lines show as balloons. Talk subjects come from the subject bank.
    /// </summary>
    public class ConversationsModule : IModule
    {
        // how long a pie built for a pair still means "the player asked for this"
        private const long AskedWindowMs = 60000;

        private readonly string _folder;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly Dictionary<int, long> _asked = new Dictionary<int, long>();
        private Balloons _balloons;
        private bool _enabled = true;
        private readonly ILayaServer _server;
        private Task<string> _connecting;
        private bool _toldAboutLaya;

        // UIScreen.Current throws when there is no interface at all (headless)
        private static UIScreen Screen => GameFacade.Screens?.CurrentUIScreen;

        internal ModContext Context { get; private set; }
        internal DialogueBank Bank { get; private set; }
        internal AiSubjectBank Subjects { get; private set; }
        internal SocialMemory Memory { get; private set; }
        internal LayaClient Laya { get; }

        /// <summary>Test aid: 0..2 answers every choice with that tone, without a dialog.</summary>
        public int AutoTone = -1;
        /// <summary>Whether the player, not free will, is behind this interaction: only then is there a dialog.</summary>
        public Func<VMEntity, VMEntity, bool> PlayerControls;
        public event Action<ConvoDecision> Decided;
        public ConvoDecision LastDecision { get; private set; }

        public string Id => "conversations";

        /// <param name="folder">Where the settings and what Sims remember are kept; null keeps nothing.</param>
        /// <param name="server">Started when a lot first runs; null leaves <paramref name="laya"/> as it was given.</param>
        public ConversationsModule(string folder = null, LayaClient laya = null, ILayaServer server = null)
        {
            _folder = folder;
            _server = server;
            Laya = laya ?? new LayaClient(new HttpLayaTransport()) { TimeoutMs = 3000 };
            PlayerControls = AskedByPlayer;
        }

        /// <summary>The Options page switch. Off leaves every interaction as the game has it.</summary>
        public bool Enabled
        {
            get => _enabled;
            set
            {
                _enabled = value;
                if (_folder != null) File.WriteAllText(ProfilePath, value ? "on" : "off");
            }
        }

        private string ProfilePath => Path.Combine(_folder, "conversations.profile");
        private string MemoryPath => Path.Combine(_folder, "conversations.memory.json");

        public void Start(ModContext context)
        {
            Context = context;
            Bank = DialogueBank.Load(Path.Combine(AppContext.BaseDirectory, "Content", "conversations", "bank.json"));
            Subjects = AiSubjectBank.FromBank(Bank);
            Memory = _folder == null ? new SocialMemory() : SocialMemory.Load(MemoryPath);
            _enabled = _folder == null || !File.Exists(ProfilePath) || File.ReadAllText(ProfilePath).Trim().ToLowerInvariant() != "off";

            var outcome = new OutcomeStep(this);
            var talk = new TalkStep(this);
            context.Hooks.ContextReady(lot => outcome.Install(lot, talk));
            context.Hooks.SubroutineCalled(talk.OnSubroutine);
            context.Hooks.Tick((_, _) => WatchLaya());
            context.Hooks.PieMenuRequested(request =>
            {
                MarkAsked(request.Caller, request.Target);
                return false; // the pie itself is another module's
            });
        }

        public void Stop()
        {
            _balloons = null;
            _server?.Dispose();
        }

        // starts the server once a lot runs, and says once when Laya cannot be used: outcomes then stay the game's own
        private void WatchLaya()
        {
            if (_connecting == null && _server != null && _enabled) _connecting = Task.Run(() => _server.Connect(Laya));
            if (_toldAboutLaya) return;
            var why = _connecting != null && _connecting.IsCompleted
                ? _connecting.IsCompletedSuccessfully ? _connecting.Result : _connecting.Exception.GetBaseException().Message
                : null;
            if (why == null && Laya.Failures > 0) why = Laya.LastError;
            if (why == null) return;
            _toldAboutLaya = true;
            Context.Log($"Laya is not available, conversations keep the game's own outcomes: {why}");
        }

        // saving catches its own errors, and writing must not stall the simulation
        internal void SaveMemory()
        {
            if (_folder == null) return;
            var memory = Memory;
            var path = MemoryPath;
            Task.Run(() => memory.Save(path));
        }

        private static int PairKey(VMEntity a, VMEntity b) => (a.ObjectID << 16) ^ (ushort)b.ObjectID;

        // the game builds a pie only when the player points at something, never for free will
        private void MarkAsked(VMEntity caller, VMEntity target)
        {
            if (caller != null && target != null && caller != target) _asked[PairKey(caller, target)] = _clock.ElapsedMilliseconds;
        }

        private bool AskedByPlayer(VMEntity speaker, VMEntity listener) =>
            Screen is TS1GameScreen screen && screen.LotControl?.ActiveEntity == speaker &&
            _asked.TryGetValue(PairKey(speaker, listener), out var at) && _clock.ElapsedMilliseconds - at <= AskedWindowMs;

        internal void Report(ConvoDecision decision, VM vm, VMEntity speaker, string speakerName, VMEntity listener, string listenerName)
        {
            LastDecision = decision;
            Context.Log($"{speakerName} -> {listenerName}: {decision.Interaction} ({decision.Tone}) outcome {decision.GameOutcome} -> {decision.Outcome}");
            if (Screen != null) // none headless
            {
                _balloons ??= new Balloons(Context);
                Context.Pages.Open(_balloons);
                _balloons.Say(vm, speaker, speakerName, decision.Line, listener, listenerName, decision.Reply);
            }
            Decided?.Invoke(decision);
        }
    }
}
