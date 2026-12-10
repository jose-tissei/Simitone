using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FSO.SimAntics;
using FSO.SimAntics.Model;
using Simitone.Conversations;

namespace Simitone.Mods.Conversations
{
    /// <summary>
    /// The game side of gossip: notices things worth talking about (a skill point, a promotion, two Sims becoming friends, a
    /// kiss, a fight, a gift), records them in the book with every Sim in the room as a witness, and lets memories fade as
    /// days pass. Runs on the VM tick; the book is thread-safe for the planning thread.
    /// </summary>
    internal class GossipDirector
    {
        private readonly ModContext _context;
        private readonly string _path; // null keeps nothing
        private readonly Dictionary<int, RawSim> _lastSeen = new Dictionary<int, RawSim>();
        private readonly Dictionary<string, short> _lastShortTerm = new Dictionary<string, short>();
        private int _lastDay = -1;
        private Task _saving = Task.CompletedTask;

        public GossipDirector(ModContext context, GossipBook book, string path)
        {
            _context = context;
            Book = book;
            _path = path;
        }

        public GossipBook Book { get; }

        /// <summary>Another lot: what was seen on the last one says nothing about this one.</summary>
        public void Reset()
        {
            _lastSeen.Clear();
            _lastShortTerm.Clear();
            _lastDay = -1;
        }

        // the game's calendar has 30-day months; only differences between days matter
        public static int Today(VM vm)
        {
            var clock = vm.Context.Clock;
            return Math.Max(0, clock.Year * 360 + (clock.Month - 1) * 30 + clock.DayOfMonth);
        }

        /// <summary>Looks at the Sims who are awake and on the lot for what changed since the last look.</summary>
        public void Observe(VM vm, List<VMAvatar> sims)
        {
            var today = Today(vm);
            if (_lastDay >= 0 && today > _lastDay) NewDay(today);
            _lastDay = today;

            var raws = new Dictionary<VMAvatar, RawSim>();
            foreach (var sim in sims)
            {
                var now = SimReader.Read(sim, null, vm);
                if (now.NeighborId <= 0) continue;
                raws[sim] = now;
                Book.SetName(now.NeighborId, now.Name);
                if (_lastSeen.TryGetValue(now.NeighborId, out var before))
                    foreach (var e in EventDetector.Diff(before, now)) Record(vm, e, sim, null, sims);
                _lastSeen[now.NeighborId] = now;
            }

            // two Sims who were not friends and now are; each pair once
            foreach (var a in raws.Keys)
                foreach (var b in raws.Keys)
                {
                    if (a == b || raws[a].NeighborId >= raws[b].NeighborId) continue;
                    SimReader.Relationship(vm, a, b, out var shortTerm, out _);
                    var key = raws[a].NeighborId + ":" + raws[b].NeighborId;
                    if (_lastShortTerm.TryGetValue(key, out var was) && EventDetector.BecameFriends(was, shortTerm))
                        Record(vm, new DetectedEvent { Kind = FactKind.Friendship, NeedsOther = true }, a, b, sims);
                    _lastShortTerm[key] = shortTerm;
                }
        }

        /// <summary>A social interaction ended, chosen by the player or not, with how it went.</summary>
        public void OnInteraction(VM vm, VMAvatar speaker, VMAvatar listener, string interaction, int quality)
        {
            if (speaker == null || listener == null) return;
            var events = EventDetector.FromInteraction(interaction, quality);
            if (events.Count == 0) return;
            var sims = vm.Entities.OfType<VMAvatar>().Where(ParallelSocialDriver.IsEligible).ToList();
            foreach (var e in events) Record(vm, e, speaker, listener, sims);
        }

        private void Record(VM vm, DetectedEvent e, VMAvatar who, VMAvatar with, List<VMAvatar> everyone)
        {
            int a = who.GetPersonData(VMPersonDataVariable.NeighborId);
            int b = with == null ? 0 : with.GetPersonData(VMPersonDataVariable.NeighborId);
            if (a <= 0 || (e.NeedsOther && b <= 0)) return;
            Book.SetName(a, who.Name);
            if (b > 0) Book.SetName(b, with.Name);
            if (e.Kind == FactKind.Friendship && a > b) (a, b) = (b, a); // mutual: one fact for the pair
            var fact = Book.AddFact(e.Kind, e.Label, a, b, e.Amount, Today(vm));
            foreach (var other in everyone)
            {
                int id = other.GetPersonData(VMPersonDataVariable.NeighborId);
                if (id <= 0) continue;
                if (id != a && id != b && !ParallelSocialDriver.SameRoom(vm, who, other)) continue;
                Book.SetName(id, other.Name);
                Book.Witness(id, fact.Id, vm.Context.Clock.Ticks);
            }
            Save();
        }

        // a new game day: memories fade a little and very old news is dropped
        private void NewDay(int today)
        {
            foreach (var id in Book.SimIds()) Book.Forget(id, 0xC0FFEEUL, today, GossipBook.DefaultForgetPpm, GossipBook.DefaultDoubtDropPpm);
            Book.Prune(today);
            Save();
        }

        /// <summary>Writes the book off the game thread, one write after the other; a failed write is logged on the next one.</summary>
        public void Save()
        {
            if (_path == null) return;
            if (_saving.IsFaulted) _context.Log("could not save the news: " + _saving.Exception.GetBaseException().Message);
            var book = Book;
            var path = _path;
            _saving = _saving.ContinueWith(_ => book.Save(path), TaskScheduler.Default);
        }
    }
}
