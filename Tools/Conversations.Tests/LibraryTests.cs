using Simitone.Conversations;
using Xunit;

namespace Simitone.Conversations.Tests
{
    public class LibraryTests
    {
        // every other test here proves the logic; this one that it is proven on the code the game ships (CONV-03)
        [Fact, Trait("Req", "CONV-03")]
        public void TheTestsRunAgainstTheShippedLibrary() =>
            Assert.Equal("Simitone.Conversations", typeof(PieStyle).Assembly.GetName().Name);
    }
}
