using System.Linq;
using FSO.Content;
using Xunit;

namespace Simitone.VmTests
{
    /// <summary>.iff files in the mod objects folder are objects like the game's own (OBJ-01, OBJ-03).</summary>
    [Collection("vm")]
    public class ModObjectsTests
    {
        private readonly VmFixture _fixture;
        public ModObjectsTests(VmFixture fixture) => _fixture = fixture;

        [SkippableFact, Trait("Req", "OBJ-01")]
        public void AnObjectFileInTheFolderIsInTheCatalogAndCanBePlaced()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var catalog = Content.Get().WorldCatalog;
            var item = catalog.GetItemByGUID(ModObjectFiles.NewGuid);
            Assert.NotNull(item);
            Assert.Equal("Test Thing", item.Value.Name);
            Assert.Equal(100u, (uint)item.Value.Price);

            var vm = _fixture.LoadHouse(5);
            var group = vm.Context.CreateObjectInstance(ModObjectFiles.NewGuid, FSO.LotView.Model.LotTilePos.OUT_OF_WORLD, FSO.LotView.Model.Direction.NORTH);
            Assert.NotNull(group);
            Assert.Equal("Test Thing", group.BaseObject.Object.OBJ.ChunkLabel);
        }

        [SkippableFact, Trait("Req", "OBJ-03")]
        public void AModObjectNeverReplacesAGameObject()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var item = Content.Get().WorldCatalog.GetItemByGUID(ModObjectFiles.TvGuid);
            Assert.NotNull(item);
            Assert.NotEqual("Imposter", item.Value.Name);
        }
    }
}
