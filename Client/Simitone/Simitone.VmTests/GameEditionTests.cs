using FSO.SimAntics;
using Xunit;

namespace Simitone.VmTests
{
    /// <summary>Objects of the Seasons pack of SimReMods only start when flag 9 of the game edition global is set (OBJ-08).</summary>
    [Collection("vm")]
    public class GameEditionTests
    {
        private readonly VmFixture _fixture;
        public GameEditionTests(VmFixture fixture) => _fixture = fixture;

        [SkippableFact, Trait("Req", "OBJ-08")]
        public void ExtraEditionBitsReachTheGlobal()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            const short flag9 = 0x100; // IsFlagSet 9 tests 1 << (9 - 1)

            var plain = _fixture.LoadHouse(5);
            Assert.Equal(0, plain.GlobalState[20] & flag9);

            VM.ExtraGameEdition = flag9;
            try
            {
                var marked = _fixture.LoadHouse(5);
                Assert.Equal(flag9, marked.GlobalState[20] & flag9);
                Assert.Equal(255, marked.GlobalState[20] & 255); // the game's own bits stay
            }
            finally { VM.ExtraGameEdition = 0; }
        }
    }
}
