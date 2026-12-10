using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using FSO.Client;
using FSO.Client.UI.Framework;
using FSO.SimAntics;
using FSO.SimAntics.Model;
using Simitone.Client.UI.Controls;
using Simitone.Client.UI.Panels;
using Simitone.Client.UI.Screens;
using Simitone.Conversations;
using Simitone.Mods.Pages;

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
        /// <summary>How it went, 1 bad to 3 great.</summary>
        public int Quality;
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
        private readonly ModSettings _settings;
        private readonly Dictionary<int, int> _newsSeen = new Dictionary<int, int>(); // neighbour number -> stories shown
        private SimMemoryPage _memoryPage;
        private TalkSheetPage _talkSheet;
        private GossipBook _news = new GossipBook();
        private GossipDirector _gossip;
        private ParallelSocialDriver _social;
        private bool _gossipEnabled = true;
        private bool _running;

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
        /// <summary>Two Sims chatted on their own.</summary>
        public event Action<SocialExchange> Exchanged;

        /// <summary>Started and not switched off in mods.ini or after a fault.</summary>
        public bool Running => _running;

        public string Id => "conversations";

        /// <param name="folder">Where the settings and what Sims remember are kept; null keeps nothing.</param>
        /// <param name="settings">The look of the pages; null is the night theme.</param>
        /// <param name="server">Started when a lot first runs; null leaves <paramref name="laya"/> as it was given.</param>
        public ConversationsModule(string folder = null, LayaClient laya = null, ILayaServer server = null, ModSettings settings = null)
        {
            _settings = settings;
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

        /// <summary>The Options page switch for news going round.</summary>
        public bool GossipEnabled
        {
            get => _gossipEnabled;
            set
            {
                _gossipEnabled = value;
                if (_folder != null) File.WriteAllText(GossipFlagPath, value ? "on" : "off");
            }
        }

        // for the Options page: a server that has just failed is not "running", also before the client gives it a rest
        internal string LayaState => Laya.Available && Laya.Failures == 0 ? "up" : Laya.Configured ? "paused" : "off";

        private string ProfilePath => Path.Combine(_folder, "conversations.profile");
        private string GossipFlagPath => Path.Combine(_folder, "conversations.gossip.flag");
        private string GossipPath => Path.Combine(_folder, "conversations.gossip.json");
        private string MemoryPath => Path.Combine(_folder, "conversations.memory.json");

        public void Start(ModContext context)
        {
            Context = context;
            Bank = DialogueBank.Load(Path.Combine(AppContext.BaseDirectory, "Content", "conversations", "bank.json"));
            Subjects = AiSubjectBank.FromBank(Bank);
            Memory = _folder == null ? new SocialMemory() : SocialMemory.Load(MemoryPath);
            _enabled = _folder == null || !File.Exists(ProfilePath) || File.ReadAllText(ProfilePath).Trim().ToLowerInvariant() != "off";

            _gossipEnabled = _folder == null || !File.Exists(GossipFlagPath) || File.ReadAllText(GossipFlagPath).Trim().ToLowerInvariant() != "off";
            _news = _folder == null ? new GossipBook() : GossipBook.Load(GossipPath);
            _gossip = new GossipDirector(context, _news, _folder == null ? null : GossipPath);
            _social = new ParallelSocialDriver(this, _gossip);
            _running = true;
            context.Hooks.MainPanelCreated(AddToPanel);

            var outcome = new OutcomeStep(this);
            var talk = new TalkStep(this);
            context.Hooks.ContextReady(lot => outcome.Install(lot, talk));
            context.Hooks.SubroutineCalled(talk.OnSubroutine);
            context.Hooks.Tick((vm, _) =>
            {
                WatchLaya();
                _social.OnTick(vm);
            });
            context.Hooks.PieMenuRequested(request =>
            {
                MarkAsked(request.Caller, request.Target);
                return false; // the pie itself is another module's
            });
        }

        internal string Theme => _settings?.DayTheme == true ? "day" : "night";

        public bool MemoryOpen => _memoryPage != null && Context.Pages.IsOpen(_memoryPage);

        /// <summary>The Sim Memory window; over the Talk sheet it does not pause (the game is already waiting).</summary>
        public void OpenMemory(bool overSheet = false)
        {
            _memoryPage ??= new SimMemoryPage(Context, this);
            if (!_memoryPage.CanShow || MemoryOpen) return;
            _memoryPage.OverSheet = overSheet;
            Context.Pages.Open(_memoryPage);
        }

        // the sheet in place of the engine's dialog; false when it cannot be shown (no screen, as in the tests, or no page)
        internal bool OpenTalkSheet(TalkAsk ask)
        {
            if (Screen is not TS1GameScreen) return false;
            _talkSheet ??= new TalkSheetPage(Context, this);
            if (!_talkSheet.CanShow) return false;
            if (MemoryOpen) Context.Pages.Close(_memoryPage);
            _talkSheet.Show(ask);
            Context.Pages.Open(_talkSheet);
            return Context.Pages.IsOpen(_talkSheet);
        }

        private void AddToPanel(UIMainPanel panel)
        {
            panel.AddLiveTab(new UICategory { ID = 5, IconName = "live_memory.png", Command = () => Context.Run(() => OpenMemory()) });
            panel.Add(new TabBadge(Context, panel, Unread, () => OpenMemory(), SampleSheet));
        }

        private void SampleSheet()
        {
            if (Screen is not TS1GameScreen screen || screen.LotControl?.ActiveEntity is not VMAvatar sim) return;
            var vm = screen.vm;
            vm.GlobalBlockingDialog = sim;
            vm.LastSpeedMultiplier = vm.SpeedMultiplier;
            vm.SpeedMultiplier = -2;
            var ask = new TalkAsk { Vm = vm, Speaker = sim, SpeakerName = sim.Name, ListenerName = "Betty", Prompt = "What should " + sim.Name + " talk about?" };
            foreach (var title in new[] { "Cooking", "The weather", "Old films" }) ask.Rows.Add(new TalkRow { Title = title, Why = "New topic" });
            OpenTalkSheet(ask);
        }

        internal List<NewsEntry> NewsOf(int neighbour)
        {
            var clock = (Screen as TS1GameScreen)?.vm?.Context.Clock;
            if (neighbour <= 0 || clock == null) return new List<NewsEntry>();
            return GossipView.NewsOf(_news, neighbour, Math.Max(0, clock.Year * 360 + (clock.Month - 1) * 30 + clock.DayOfMonth));
        }

        internal void MarkNewsSeen(int neighbour, int total) => _newsSeen[neighbour] = total;

        // news of the Sim being played that the News tab has not shown yet
        private int Unread()
        {
            var active = (Screen as TS1GameScreen)?.LotControl?.ActiveEntity as VMAvatar;
            var neighbour = active?.GetPersonData(VMPersonDataVariable.NeighborId) ?? 0;
            return TabBadgeLogic.Unread(NewsOf(neighbour).Count, _newsSeen.GetValueOrDefault(neighbour));
        }

        public void Stop()
        {
            _running = false;
            _balloons = null;
            _memoryPage = null;
            _talkSheet = null;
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
            Say(vm, speaker, speakerName, decision.Line, listener, listenerName, decision.Reply);
            if (_gossipEnabled) _gossip.OnInteraction(vm, speaker as VMAvatar, listener as VMAvatar, decision.Interaction, decision.Quality);
            Decided?.Invoke(decision);
        }

        internal void Report(SocialExchange exchange) => Exchanged?.Invoke(exchange);

        internal void Log(string message) => Context.Log(message);

        internal void Say(VM vm, VMEntity speaker, string speakerName, string line, VMEntity listener, string listenerName, string reply)
        {
            if (Screen == null) return; // none headless
            _balloons ??= new Balloons(Context);
            Context.Pages.Open(_balloons);
            _balloons.Say(vm, speaker, speakerName, line, listener, listenerName, reply);
        }
    }
}
