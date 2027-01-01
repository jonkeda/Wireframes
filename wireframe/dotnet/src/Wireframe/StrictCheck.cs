using Wireframe.Syntax;

namespace Wireframe;

/// <summary>
/// The strict check: what the language accepts and then ignores. An attribute nothing reads, and a target
/// (<c>@name</c>) no screen or id answers to. The same as the TypeScript <c>checkStrict</c>, message for message.
/// </summary>
public static class StrictCheck
{
    /// <summary>The attributes the parser or the renderer reads, on any element (<c>strict.ts</c> has the same list).</summary>
    public static IReadOnlyList<string> Attributes { get; } = new[]
    {
        "align", "canvas", "cols", "current", "dock", "gap", "grid", "h", "height", "justify", "label", "level", "max",
        "min", "padding", "page", "placeholder", "rows", "show", "size", "steps", "title", "tooltip", "total", "type",
        "value", "variant", "w", "width", "x", "y",
    };

    private static readonly HashSet<string> known = new(Attributes, StringComparer.Ordinal);

    /// <summary>Check a document. Each error stands at the start of its element.</summary>
    /// <param name="document">The parsed document.</param>
    /// <param name="screens">The names of the other screens a target may lead to; upper and lower case are the same.</param>
    public static IReadOnlyList<Diagnostic> Run(DocumentNode document, IEnumerable<string>? screens = null)
    {
        var elements = new List<ElementNode>();
        Collect(document.Children, elements);
        foreach (var section in document.DataSections)
        {
            Collect(section.ComponentBody, elements);
        }

        var names = new List<string>();
        foreach (var element in elements)
        {
            if (!string.IsNullOrEmpty(element.Id))
            {
                names.Add(element.Id!);
            }
        }

        var ids = new HashSet<string>(names, StringComparer.Ordinal);
        var screenNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var screen in screens ?? Enumerable.Empty<string>())
        {
            names.Add(screen);
            screenNames.Add(screen.ToLowerInvariant());
        }

        var diagnostics = new List<Diagnostic>();
        foreach (var element in elements)
        {
            foreach (var name in element.Attributes.Keys)
            {
                if (!known.Contains(name))
                {
                    diagnostics.Add(Diagnostic.At($"Nothing reads the attribute '{name}'.{AttributeHint(name)}", element.Start));
                }
            }

            if (!string.IsNullOrEmpty(element.Navigation)
                && TargetProblem(element.Navigation!, ids, screenNames, names) is string problem)
            {
                diagnostics.Add(Diagnostic.At(problem, element.Start));
            }
        }

        return diagnostics;
    }

    private static string AttributeHint(string name)
    {
        if (name == "icon")
        {
            return " Write the icon as '$name'.";
        }

        return Keywords.TryGetKeyword(name, out var kind) && Keywords.IsModifier(kind)
            ? $" Write '{name}' as a bare word."
            : DidYouMean(name, Attributes);
    }

    private static string? TargetProblem(string target, HashSet<string> ids, HashSet<string> screens, List<string> names)
    {
        if (target is ":back" or ":close")
        {
            return null;
        }

        var name = target;
        if (target[0] == ':')
        {
            name = target.StartsWith(":modal:", StringComparison.Ordinal) ? target.Substring(7)
                : target.StartsWith(":drawer:", StringComparison.Ordinal) ? target.Substring(8)
                : "";
            if (name.Length == 0)
            {
                return $"'@{target}' is not a special target: use @:back, @:close, @:modal:<name> or @:drawer:<name>.";
            }
        }

        return ids.Contains(name) || screens.Contains(name.ToLowerInvariant())
            ? null
            : $"'@{target}' leads nowhere: no screen or id has that name.{DidYouMean(name, names)}";
    }

    private static void Collect(IReadOnlyList<ElementNode>? from, List<ElementNode> into)
    {
        foreach (var element in from ?? Array.Empty<ElementNode>())
        {
            into.Add(element);
            switch (element)
            {
                case LayoutNode n: Collect(n.Children, into); break;
                case SectionNode n: Collect(n.Children, into); break;
                case ControlNode n: Collect(n.Children, into); break;
                case ComponentNode n: Collect(n.Children, into); break;
                case RepeatNode n: Collect(n.Children, into); break;
                case ConditionalNode n:
                    Collect(n.ThenChildren, into);
                    Collect(n.ElseChildren, into);
                    break;
            }
        }
    }

    /// <summary>The first of the nearest names, when it is near: one slip, or one in every three letters.</summary>
    private static string DidYouMean(string name, IReadOnlyList<string> candidates)
    {
        if (name.Length < 3)
        {
            return "";
        }

        var nearest = Math.Max(1, name.Length / 3) + 1;
        string? best = null;
        foreach (var candidate in candidates)
        {
            var distance = candidate.Length < 3 ? nearest : Distance(name.ToLowerInvariant(), candidate.ToLowerInvariant());
            if (distance < nearest)
            {
                nearest = distance;
                best = candidate;
            }
        }

        return best is null ? "" : $" Did you mean '{best}'?";
    }

    /// <summary>The slips between two words: a letter more, less, other, or two next to each other changed about.</summary>
    private static int Distance(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++)
        {
            for (var j = 0; j <= b.Length; j++)
            {
                if (i == 0 || j == 0)
                {
                    d[i, j] = i + j;
                    continue;
                }

                var least = Math.Min(Math.Min(d[i - 1, j], d[i, j - 1]) + 1, d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                {
                    least = Math.Min(least, d[i - 2, j - 2] + 1);
                }

                d[i, j] = least;
            }
        }

        return d[a.Length, b.Length];
    }
}
