using System;
using System.Linq;
using FSO.Content;
using FSO.SimAntics;
using Xunit;
using Xunit.Abstractions;

namespace Simitone.VmTests
{
    [Collection("vm")]
    public class LotLoadTests
    {
        readonly VmFixture F;
        readonly ITestOutputHelper Out;
        public LotLoadTests(VmFixture f, ITestOutputHelper o) { F = f; Out = o; }

        // Newbie family's lot in the stock neighbourhood
        const short Newbie = 7; // "7 Sim Lane": Bob and Betty Newbie

        [SkippableFact, Trait("Req", "TEST-02")]
        public void NewbieLotLoadsWithItsFamily()
        {
            Skip.If(F.SkipReason != null, F.SkipReason);
            var family = Content.Get().Neighborhood.GetFamilyForHouse(Newbie);
            Assert.NotNull(family);
            var vm = F.LoadHouse(Newbie);
            var sims = vm.Context.ObjectQueries.Avatars.Count;
            Out.WriteLine($"entities={vm.Entities.Count} avatars={sims} familyMembers={family.FamilyGUIDs.Length} loadErrors={vm.LoadErrors.Count}");
            Assert.Empty(vm.LoadErrors);
            Assert.Equal(family.FamilyGUIDs.Length, sims);
            Assert.True(vm.Entities.Count > 20, "lot has objects");
        }

        [SkippableFact, Trait("Req", "TEST-02")]
        public void TenThousandTicksRunClean()
        {
            Skip.If(F.SkipReason != null, F.SkipReason);
            var vm = F.LoadHouse(Newbie);
            var start = vm.Scheduler.CurrentTickID;
            for (int i = 0; i < 10000; i++) vm.Tick(); // throws on any VM fault
            Out.WriteLine($"ticks {start} -> {vm.Scheduler.CurrentTickID}, entities={vm.Entities.Count}, avatars={vm.Context.ObjectQueries.Avatars.Count}");
            Assert.True(vm.Scheduler.CurrentTickID - start >= 9999, "clock advanced");
            Assert.True(vm.Entities.Count > 20, "lot still has its objects");
        }

        // Regression: TS1 house files store 1 slot per Sim; Delete() (leaving for work, ~tick 700) read past it.
        [SkippableFact, Trait("Req", "TEST-02")]
        public void LoadedSimsHaveAllThreeSlots()
        {
            Skip.If(F.SkipReason != null, F.SkipReason);
            var vm = F.LoadHouse(Newbie);
            Assert.All(vm.Context.ObjectQueries.Avatars, a => Assert.Equal(3, a.Contained.Length));
        }

        // KNOWN GAP (T4 spike, see .specs/features/source-build-migration/STATE.md): headless, both Newbies get
        // PersonType=1 (visitor) at tick ~117 without SetPersonData being called, then "visitor leave" removes them.
        // Un-skip when fixed; the game itself keeps them home.
        [Fact(Skip = "known gap: headless family turns into visitors at tick ~117 (STATE.md, T4)"), Trait("Req", "TEST-02")]
        public void FamilyStaysHomeForAnHour()
        {
            var vm = F.LoadHouse(Newbie);
            for (int i = 0; i < 30 * 60; i++) vm.Tick();
            Assert.Equal(2, vm.Context.ObjectQueries.Avatars.Count);
        }
    }
}
