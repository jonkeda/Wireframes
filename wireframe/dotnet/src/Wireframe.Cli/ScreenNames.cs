using Wireframe.Markdown;
using Wireframe.Syntax;

namespace Wireframe.Cli;

/// <summary>
/// The screens a target may lead to (<c>--strict</c>): a <c>.wire</c> file in the input's folder or among the
/// inputs, by its name, and a block of the input's own document or of another input, by its id.
/// </summary>
internal sealed class ScreenNames
{
    private readonly List<string> ofInputs = new();

    /// <summary>The names the inputs give.</summary>
    /// <param name="inputs">The full paths of the inputs.</param>
    public ScreenNames(IEnumerable<string> inputs)
    {
        foreach (var input in inputs)
        {
            if (!WireCli.IsMarkdown(input))
            {
                ofInputs.Add(Path.GetFileNameWithoutExtension(input));
            }
            else if (WireCli.ReadText(input) is string text)
            {
                ofInputs.AddRange(WireframeBlocks.Find(text).Where(b => b.Id is not null).Select(b => b.Id!));
            }
        }
    }

    /// <summary>A parse result with the strict check's errors after its own.</summary>
    /// <param name="parsed">What the parser gave.</param>
    /// <param name="input">The full path of the source, or null for standard input.</param>
    /// <param name="workingDirectory">The folder a source from standard input stands in.</param>
    public ParseResult Check(ParseResult parsed, string? input, string? workingDirectory)
    {
        if (parsed.Document is null)
        {
            return parsed;
        }

        var folder = input is null ? workingDirectory : Path.GetDirectoryName(input);
        var beside = Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*.wire").Select(f => Path.GetFileNameWithoutExtension(f)).Order(StringComparer.Ordinal)
            : Enumerable.Empty<string>();
        return parsed with { Diagnostics = parsed.Diagnostics.Concat(StrictCheck.Run(parsed.Document, ofInputs.Concat(beside))).ToList() };
    }
}
