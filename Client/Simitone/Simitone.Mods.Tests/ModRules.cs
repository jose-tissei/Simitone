using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// The rules mod code must follow (HOST-05): no reflection, no patching libraries, no swallowed exceptions.
public static class ModRules
{
    // names that reach members by string; allowed only when they positively resolve to something else (JsonElement.GetProperty)
    static readonly HashSet<string> ByName = new HashSet<string>
    {
        "GetField", "GetFields", "GetProperty", "GetProperties", "GetMethod", "GetMethods", "GetMember", "GetMembers",
        "GetConstructor", "GetConstructors", "GetEvent", "GetNestedType", "InvokeMember", "GetRuntimeField",
        "GetRuntimeProperty", "GetRuntimeMethod"
    };
    static readonly string[] BannedNamespaces = { "System.Reflection", "HarmonyLib", "MonoMod", "Mono.Cecil" };

    static readonly MetadataReference[] Framework = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))
        .Split(Path.PathSeparator).Select(p => (MetadataReference)MetadataReference.CreateFromFile(p)).ToArray();

    public static List<string> Check(IEnumerable<(string Path, string Source)> files)
    {
        var trees = files.Select(f => CSharpSyntaxTree.ParseText(f.Source, path: f.Path)).ToList();
        // game assemblies are deliberately not referenced: an unresolved banned name counts as a violation
        var compilation = CSharpCompilation.Create("mods", trees, Framework);
        var found = new List<string>();
        foreach (var tree in trees)
        {
            var model = compilation.GetSemanticModel(tree);
            var root = tree.GetRoot();
            void Report(SyntaxNode at, string what) =>
                found.Add($"{tree.FilePath}({at.GetLocation().GetLineSpan().StartLinePosition.Line + 1}): {what}");

            foreach (var name in root.DescendantNodes().OfType<SimpleNameSyntax>())
            {
                var text = name.Identifier.ValueText;
                if (text == "BindingFlags") Report(name, "reflection: BindingFlags");
                if (!ByName.Contains(text) || !IsAccess(name)) continue;
                var type = model.GetSymbolInfo(name).Symbol?.ContainingType;
                if (type == null || IsReflection(type)) Report(name, "reflection: " + text);
            }
            foreach (var node in root.DescendantNodes())
            {
                var qualified = node is UsingDirectiveSyntax u ? u.Name?.ToString() : node is QualifiedNameSyntax q && !(q.Parent is QualifiedNameSyntax) && !(q.Parent is UsingDirectiveSyntax) ? q.ToString()
                    : node is MemberAccessExpressionSyntax m && !(m.Parent is MemberAccessExpressionSyntax) ? m.ToString() : null;
                if (qualified == null) continue;
                if (qualified.StartsWith("global::")) qualified = qualified.Substring(8);
                var ns = BannedNamespaces.FirstOrDefault(b => qualified == b || qualified.StartsWith(b + "."));
                if (ns != null) Report(node, "banned namespace: " + ns);
            }
            foreach (var c in root.DescendantNodes().OfType<CatchClauseSyntax>())
                if (!c.Block.Statements.Any(Surfaces))
                    Report(c, "catch must rethrow or call ModHost (as a direct statement of the block)");
        }
        return found;
    }

    static bool IsAccess(SimpleNameSyntax n) =>
        (n.Parent is MemberAccessExpressionSyntax m && m.Name == n) || n.Parent is MemberBindingExpressionSyntax ||
        (n.Parent is InvocationExpressionSyntax i && i.Expression == n);

    static bool IsReflection(INamedTypeSymbol type)
    {
        var full = type.ToDisplayString();
        return full == "System.Type" || full.StartsWith("System.Reflection.");
    }

    static bool Surfaces(StatementSyntax s) =>
        s is ThrowStatementSyntax ||
        (s is ExpressionStatementSyntax e && e.Expression is InvocationExpressionSyntax i &&
         i.Expression is MemberAccessExpressionSyntax m && (m.Expression.ToString() == "ModHost" || m.Expression.ToString().EndsWith(".ModHost")));
}
