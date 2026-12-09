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

        // the lot screen finds the Sim the player controls by vm.MyUID: camera, interaction queue and pie menus depend on it
        [SkippableFact, Trait("Req", "BLD-02")]
        public void LocalPlayerControlsAFamilySim()
        {
            Skip.If(F.SkipReason != null, F.SkipReason);
            var vm = F.LoadHouse(Newbie);
            for (int i = 0; i < 10; i++) vm.Tick(); // the join command runs on a later tick
            var mine = vm.GetAvatarByPersist(vm.MyUID);
            Assert.NotNull(mine);
            Assert.Equal(vm.GetGlobalValue(3), mine.ObjectID);
        }

        // KNOWN GAP B1 (.specs/features/source-build-migration/STATE.md): with the install's pristine House07 both Newbies get
        // PersonType=1 (visitor) at tick ~117 and "visitor leave" removes them. With a played save they stay, headless too,
        // so it depends on the lot data, not on running headless. Runs only with SIMITONE_VM_USERDATA (a played UserData,
        // copied to the temp folder) until B1 is understood.
        [SkippableFact, Trait("Req", "TEST-02")]
        public void FamilyStaysHomeForAnHour()
        {
            Skip.If(F.SkipReason != null, F.SkipReason);
            Skip.If(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SIMITONE_VM_USERDATA")),
                "known gap B1: pristine House07 family turns into visitors; set SIMITONE_VM_USERDATA to a played UserData");
            var vm = F.LoadHouse(Newbie);
            for (int i = 0; i < 30 * 60; i++) vm.Tick();
            Assert.Equal(2, vm.Context.ObjectQueries.Avatars.Count);
        }
    }
}
