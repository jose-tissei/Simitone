using System.Collections.Generic;
using FSO.SimAntics;

namespace Simitone.Mods.Pie
{
    /// <summary>An entry of the pie: a category with children, or an interaction.</summary>
    public class PieNode
    {
        public string Name;
        public PieNode Parent;
        public readonly List<PieNode> Children = new List<PieNode>();
        /// <summary>Null for a category and for the root.</summary>
        public VMPieMenuInteraction Interaction;
        /// <summary>The game marks some entries with ";1" and shows them highlighted.</summary>
        public bool Highlight;
        public bool IsCategory => Interaction == null;
    }

    public enum PieClick { Opened, Selected, Backed, Cancelled }

    /// <summary>
    /// The menu of one object as the player walks it. Same rules as the game's own pie: "/" in a name makes categories,
    /// a click outside any slot cancels. No UI: unit-testable.
    /// </summary>
    public class PieTree
    {
        public PieNode Root { get; } = new PieNode();
        public PieNode Current { get; private set; }

        public PieTree(IEnumerable<VMPieMenuInteraction> menu)
        {
            Current = Root;
            // categories by path: an interaction may have the same name as a category next to it
            var categories = new Dictionary<(PieNode, string), PieNode>();
            foreach (var interaction in menu)
            {
                var path = (interaction.Name ?? "???").Split('/');
                var node = Root;
                for (var i = 0; i < path.Length - 1; i++)
                {
                    if (!categories.TryGetValue((node, path[i]), out var category))
                    {
                        category = new PieNode { Name = path[i], Parent = node };
                        node.Children.Add(category);
                        categories[(node, path[i])] = category;
                    }
                    node = category;
                }

                var name = path[path.Length - 1];
                var highlight = false;
                var semicolon = name.LastIndexOf(';');
                if (semicolon > -1)
                {
                    highlight = int.TryParse(name.Substring(semicolon + 1), out var mark) && mark > 0;
                    name = name.Substring(0, semicolon);
                }
                node.Children.Add(new PieNode { Name = name, Parent = node, Interaction = interaction, Highlight = highlight });
            }
        }

        /// <summary>
        /// A click on a slot of the current level (<see cref="PieLayout.Back"/> for the middle button, null for anywhere
        /// else). <paramref name="chosen"/> is set when the result is Selected.
        /// </summary>
        public PieClick Click(int? slot, out VMPieMenuInteraction chosen)
        {
            chosen = null;
            if (slot == PieLayout.Back && Current.Parent != null)
            {
                Current = Current.Parent;
                return PieClick.Backed;
            }
            if (slot == null || slot < 0 || slot >= Current.Children.Count) return PieClick.Cancelled;
            var node = Current.Children[slot.Value];
            if (node.IsCategory)
            {
                Current = node;
                return PieClick.Opened;
            }
            chosen = node.Interaction;
            return PieClick.Selected;
        }
    }
}
