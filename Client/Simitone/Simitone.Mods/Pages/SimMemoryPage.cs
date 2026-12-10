using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using FSO.Client.UI.Framework;
using FSO.Common.Rendering.Framework.Model;
using FSO.SimAntics;
using FSO.SimAntics.Model;
using Newtonsoft.Json;
using Simitone.Client.UI.Screens;
using Simitone.Conversations;
using Simitone.Mods.Conversations;

namespace Simitone.Mods.Pages
{
    /// <summary>
    /// What a Sim of the household knows about the Sims they met, and the news they heard (ui/sim_memory.html). Opened
    /// from the Memory tab of the Live panel, or from the Talk sheet while the game is already waiting.
    /// </summary>
    public class SimMemoryPage : HtmlPage
    {
        private const string Page = "sim_memory.html";
        private const int RefreshFrames = 45;

        private readonly ConversationsModule _module;
        private readonly List<SpeakerIdentity> _speakers = new List<SpeakerIdentity>();
        private readonly StringBuilder _search = new StringBuilder();
        private SimMemorySnapshot _snapshot = new SimMemorySnapshot();
        private string _speakerKey = "", _speakerName = "", _listenerKey = "", _newsFilter = "all", _dataKey = "";
        private bool _showNews, _newsAll, _dirty, _overSheet;
        private int _scroll, _totalKnown, _frames, _wheel;

        // over the Talk sheet the game is already waiting, and pausing would close the sheet
        public override bool PausesGame => !_overSheet;

        public SimMemoryPage(ModContext context, ConversationsModule module) : base(context, Page) => _module = module;

        /// <summary>Set before opening.</summary>
        public bool OverSheet { set => _overSheet = value; }

        public override void Attach()
        {
            _search.Clear();
            _showNews = _newsAll = false;
            _newsFilter = "all";
            _scroll = _frames = 0;
            Refresh(true);
            base.Attach();
        }

        private void Refresh(bool toActiveSim)
        {
            _dirty = true;
            _speakers.Clear();
            var memory = _module.Memory;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> household = null;
            string activeKey = null, activeName = null;

            void Add(VMAvatar sim)
            {
                var key = KeyOf(sim);
                if (seen.Add(key)) _speakers.Add(new SpeakerIdentity { Key = key, Name = NameOf(sim), KnownCount = memory.GetKnownSims(key).Count });
            }

            // the Sim being played and those on the lot first, so they can always be picked
            if (UIScreen.Current is TS1GameScreen screen)
            {
                if (screen.LotControl?.ActiveEntity is VMAvatar active)
                {
                    activeKey = KeyOf(active);
                    activeName = NameOf(active);
                    Add(active);
                }
                if (screen.vm != null && screen.vm.Ready)
                {
                    var family = screen.ActiveFamily?.FamilyGUIDs;
                    if (family != null && family.Length == 0) family = null;
                    foreach (var sim in screen.vm.Entities.OfType<VMAvatar>().Where(a => !a.Dead && !a.IsPet &&
                        (family != null ? family.Contains(a.Object.OBJ.GUID) : a.GetPersonData(VMPersonDataVariable.PersonsAge) >= 18)))
                        Add(sim);
                    // the household only: other Sims' memories are not shown
                    if (family != null) household = new HashSet<string>(_speakers.Select(s => s.Key), StringComparer.OrdinalIgnoreCase);
                }
            }
            foreach (var speaker in memory.GetAllSpeakers())
                if ((household == null || household.Contains(speaker.Key)) && seen.Add(speaker.Key)) _speakers.Add(speaker);

            if (toActiveSim && activeKey != null)
            {
                _speakerKey = activeKey;
                _speakerName = activeName;
            }
            else if (_speakers.Count > 0 && _speakers.All(s => !s.Key.Equals(_speakerKey, StringComparison.OrdinalIgnoreCase)))
            {
                _speakerKey = _speakers[0].Key;
                _speakerName = _speakers[0].Name;
            }
            if (string.IsNullOrEmpty(_speakerName)) _speakerName = "Sim";

            _snapshot = SimMemoryViewModel.Build(memory, _speakerKey, _speakerName, _module.Subjects);
            _totalKnown = _snapshot.KnownSims.Count;
            if (_search.Length > 0) _snapshot.KnownSims.RemoveAll(k => !SimMemoryPageData.NameMatches(k.ListenerName, _search.ToString()));
            if (_snapshot.KnownSims.Count == 0)
            {
                _listenerKey = "";
                _scroll = 0;
            }
            else if (!_snapshot.KnownSims.Any(k => k.ListenerKey.Equals(_listenerKey, StringComparison.OrdinalIgnoreCase)))
            {
                _listenerKey = _snapshot.KnownSims[0].ListenerKey;
                _scroll = 0;
            }
        }

        private static string NameOf(VMAvatar sim) => string.IsNullOrWhiteSpace(sim.Name) ? "Sim" : sim.Name.Trim();

        private static string KeyOf(VMAvatar sim)
        {
            var neighbour = sim.GetPersonData(VMPersonDataVariable.NeighborId);
            return neighbour > 0 ? "n:" + neighbour : "name:" + NameOf(sim).ToLowerInvariant();
        }

        // "n:48" -> 48, the number the news book uses
        private int SpeakerNumber() => _speakerKey.StartsWith("n:") && int.TryParse(_speakerKey.Substring(2), out var id) ? id : 0;

        protected override void Prepare()
        {
            var theme = _module.Theme;
            if (Surface.Theme != theme)
            {
                Surface.Theme = theme;
                Surface.Invalidate();
            }
            if (!_dirty) return;
            _dirty = false;
            var news = _module.NewsOf(SpeakerNumber());
            var data = SimMemoryPageData.Build(_snapshot, _speakers, _speakerKey, _listenerKey, _showNews, news, _speakerName,
                _newsFilter, _newsAll, _search.ToString(), _totalKnown);
            if (_scroll > 0 && data["known"] is List<object> known) data["known"] = known.Skip(Math.Min(_scroll, known.Count)).ToList();
            if (_showNews) _module.MarkNewsSeen(SpeakerNumber(), news.Count);
            var key = JsonConvert.SerializeObject(data);
            if (key == _dataKey) return;
            _dataKey = key;
            Surface.SetData(data, key);
        }

        protected override bool Input(UpdateState state)
        {
            if (++_frames >= RefreshFrames)
            {
                _frames = 0;
                Refresh(false);
            }
            // what is typed while the dossier shows goes to the search field
            if (!_showNews && TextInput.Apply(_search, state, 40))
            {
                _scroll = 0;
                Refresh(false);
            }
            var wheel = state.MouseState.ScrollWheelValue;
            if (wheel != _wheel && PointInside(state))
            {
                // the list shows only the rows that fit: the wheel moves the first row shown
                var last = Math.Max(0, _snapshot.KnownSims.Count - 1);
                _scroll = wheel < _wheel ? Math.Min(last, _scroll + 1) : Math.Max(0, _scroll - 1);
                _dirty = true;
            }
            _wheel = wheel;
            return true;
        }

        // Esc clears the search first, then closes
        protected override void Escape()
        {
            if (_search.Length == 0)
            {
                Close();
                return;
            }
            _search.Clear();
            _scroll = 0;
            Refresh(false);
        }

        protected override void Act(string action)
        {
            _dirty = true;
            if (action == "close") Close();
            else if (action == "switch") _showNews = !_showNews;
            else if (action == "more") _newsAll = true;
            else if (action.StartsWith("filter-"))
            {
                _newsFilter = action.Substring(7);
                _newsAll = false;
            }
            else if (action.StartsWith("speaker-") && int.TryParse(action.Substring(8), out var s) && s < _speakers.Count)
            {
                _speakerKey = _speakers[s].Key;
                _speakerName = _speakers[s].Name;
                _listenerKey = "";
                _scroll = 0;
                Refresh(false);
            }
            else if (action.StartsWith("pick-") && int.TryParse(action.Substring(5), out var k) && k + _scroll < _snapshot.KnownSims.Count)
                _listenerKey = _snapshot.KnownSims[k + _scroll].ListenerKey;
        }
    }
}
