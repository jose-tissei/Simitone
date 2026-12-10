using System.Linq;
using FSO.SimAntics;
using Simitone.Mods.Pie;
using Xunit;

[Trait("Req", "PIE-03")]
public class PieTreeTests
{
    private static PieTree Tree(params string[] names) =>
        new PieTree(names.Select((n, i) => new VMPieMenuInteraction { Name = n, ID = (byte)i }));

    [Fact]
    public void SlashesMakeCategoriesInMenuOrder()
    {
        var tree = Tree("Talk.../Chat", "Joke", "Talk.../Gossip", "A/B/C", "Hug;1");
        Assert.Equal(new[] { "Talk...", "Joke", "A", "Hug" }, tree.Root.Children.Select(c => c.Name));
        Assert.Equal(new[] { true, false, true, false }, tree.Root.Children.Select(c => c.IsCategory));
        Assert.Equal(new[] { "Chat", "Gossip" }, tree.Root.Children[0].Children.Select(c => c.Name));
        Assert.True(tree.Root.Children[3].Highlight);
        Assert.False(tree.Root.Children[1].Highlight);
    }

    [Fact]
    public void OpenSelectAndGoBack()
    {
        var tree = Tree("A/B/C", "Joke");
        Assert.Equal(PieClick.Opened, tree.Click(0, out var chosen));
        Assert.Equal(PieClick.Opened, tree.Click(0, out chosen));
        Assert.Equal("B", tree.Current.Name);
        Assert.Equal(PieClick.Backed, tree.Click(PieLayout.Back, out chosen));
        Assert.Equal("A", tree.Current.Name);
        Assert.Equal(PieClick.Backed, tree.Click(PieLayout.Back, out chosen));
        Assert.Same(tree.Root, tree.Current);
        Assert.Null(chosen);
        Assert.Equal(PieClick.Selected, tree.Click(1, out chosen));
        Assert.Equal(1, chosen.ID);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(PieLayout.Back)] // the top level has no back button
    [InlineData(5)]
    public void AnythingElseCancels(int? slot) => Assert.Equal(PieClick.Cancelled, Tree("Joke").Click(slot, out _));

    [Fact]
    public void AnInteractionNamedLikeACategoryKeepsBoth()
    {
        var tree = Tree("Kiss", "Kiss/Polite");
        Assert.Equal(2, tree.Root.Children.Count);
        Assert.Equal(PieClick.Selected, tree.Click(0, out _));
        Assert.Equal(PieClick.Opened, tree.Click(1, out _));
    }
}
