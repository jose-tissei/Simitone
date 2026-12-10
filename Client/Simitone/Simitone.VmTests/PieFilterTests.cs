using System.Collections.Generic;
using System.Linq;
using FSO.SimAntics;
using FSO.SimAntics.Model;
using Simitone.Mods;
using Simitone.Mods.Pie;
using Xunit;

namespace Simitone.VmTests
{
    /// <summary>The pie module's filter on real menus from the Newbie lot (PIE-04).</summary>
    [Collection("vm")]
    [Trait("Req", "PIE-04")]
    public class PieFilterTests
    {
        private readonly VmFixture _fixture;
        public PieFilterTests(VmFixture fixture) => _fixture = fixture;

        private static List<string> Names(VM vm, VMAvatar target, VMAvatar caller) =>
            target.GetPieMenu(vm, caller, false, true).Select(i => i.Name).ToList();

        [SkippableFact]
        public void AdultsGetOneTalkBubbleAndRomanceAndTheRestIsUntouched()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var vm = _fixture.LoadHouse(7);
            var sims = vm.Entities.OfType<VMAvatar>().Where(s => !s.IsPet).ToList();
            var me = sims[0];
            var other = sims[1];
            var raw = Names(vm, other, me);
            var rawSelf = Names(vm, me, me);

            var host = new ModHost(new ModsConfig(), _ => { });
            host.Register(new PieModule());
            host.Start();
            try
            {
                var shown = Names(vm, other, me);
                Assert.Contains(raw, n => n.StartsWith("Talk")); // otherwise this proves nothing
                Assert.Single(shown, n => n == "Talk");
                Assert.DoesNotContain(shown, n => n.StartsWith("Talk..."));
                Assert.NotEqual(raw, shown);

                Assert.Equal(rawSelf, Names(vm, me, me));

                other.SetPersonData(VMPersonDataVariable.PersonsAge, 9);
                var asChild = Names(vm, other, me);
                Assert.DoesNotContain("Talk", asChild);
                Assert.DoesNotContain(asChild, n => n.StartsWith("Romance/"));
            }
            finally { host.Stop(); }
        }
    }
}
