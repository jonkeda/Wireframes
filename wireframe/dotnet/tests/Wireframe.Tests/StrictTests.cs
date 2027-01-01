using Wireframe.Rendering;
using Wireframe.Syntax;

namespace Wireframe.Tests;

/// <summary>The strict check: attributes nothing reads and targets that lead nowhere.</summary>
public sealed class StrictTests : IDisposable
{
    private readonly CliFolder folder = new();

    public void Dispose() => folder.Dispose();

    private static string[] Messages(string body, params string[] screens)
    {
        var document = WireframeParser.Parse("wireframe clean\n" + body + "\n/wireframe\n").Document!;
        return StrictCheck.Run(document, screens).Select(d => $"{d.Line},{d.Column}: {d.Message}").ToArray();
    }

    [Theory]
    [InlineData("    Button \"A\" widht=200", "2,5: Nothing reads the attribute 'widht'. Did you mean 'width'?")]
    [InlineData("    Button \"A\" color=\"red\"", "2,5: Nothing reads the attribute 'color'.")]
    [InlineData("    Button \"A\" constructor=1", "2,5: Nothing reads the attribute 'constructor'.")]
    [InlineData("    Button \"A\" icon=\"save\"", "2,5: Nothing reads the attribute 'icon'. Write the icon as '$name'.")]
    [InlineData("    Checkbox \"A\" checked=true", "2,5: Nothing reads the attribute 'checked'. Write 'checked' as a bare word.")]
    public void An_attribute_nothing_reads_is_an_error(string body, string expected)
    {
        Assert.Equal(new[] { expected }, Messages(body));
    }

    [Theory]
    [InlineData("    Button \"A\" @Nowhere", "2,5: '@Nowhere' leads nowhere: no screen or id has that name.")]
    [InlineData("    Button \"A\" @Libary", "2,5: '@Libary' leads nowhere: no screen or id has that name. Did you mean 'Library'?")]
    [InlineData("    Button \"A\" @:modal:Help", "2,5: '@:modal:Help' leads nowhere: no screen or id has that name.")]
    [InlineData("    Button \"A\" @:bakc", "2,5: '@:bakc' is not a special target: use @:back, @:close, @:modal:<name> or @:drawer:<name>.")]
    public void A_target_that_leads_nowhere_is_an_error(string body, string expected)
    {
        Assert.Equal(new[] { expected }, Messages(body, "Library"));
    }

    [Theory]
    [InlineData("    Button \"A\" @library")]
    [InlineData("    Button \"A\" @:back")]
    [InlineData("    Button \"A\" @:close")]
    [InlineData("    Button \"A\" @:drawer:Library")]
    [InlineData("    Button \"A\" @txtName\n    TextInput :txtName")]
    [InlineData("    Button \"A\" w=100 height=40 tooltip=\"T\" primary $save")]
    public void What_is_right_gives_no_error(string body)
    {
        Assert.Empty(Messages(body, "Library"));
    }

    [Fact]
    public void Elements_inside_others_are_checked()
    {
        var messages = Messages("    Card\n        if x\n            Label \"A\" foo=1\n        else\n            Label \"B\" bar=1\n        /if\n    /Card\n    Repeat 2\n        Label \"C\" baz=1\n    /Repeat");
        Assert.Equal(3, messages.Length);
    }

    private const string Misspelt = "wireframe\n    Button \"A\" widht=200\n/wireframe\n";

    [Theory]
    [InlineData("--validate")]
    [InlineData("-o", "x.svg")]
    [InlineData("parse")]
    public void Only_strict_reports_it(params string[] args)
    {
        folder.File("a.wire", Misspelt);
        Assert.Equal(0, folder.Run(args.Append("a.wire").ToArray()).Code);

        var r = folder.Run(args.Append("a.wire").Append("--strict").ToArray());
        Assert.Equal(1, r.Code);
        Assert.Contains("a.wire(2,5): error: Nothing reads the attribute 'widht'", r.Err, StringComparison.Ordinal);
    }

    [Fact]
    public void Check_is_strict_when_asked()
    {
        folder.File("a.wire", Misspelt);
        Assert.Equal(0, folder.Run("a.wire").Code);
        Assert.Equal(0, folder.Run("--check", "a.wire").Code);
        Assert.Equal(1, folder.Run("--check", "--strict", "a.wire").Code);
    }

    [Fact]
    public void A_screen_is_a_file_beside_it_or_another_input()
    {
        folder.File("a.wire", "wireframe\n    Button \"A\" @Beside\n    Button \"B\" @Elsewhere\n/wireframe\n");
        folder.File("Beside.wire", Misspelt);
        folder.File("sub/Elsewhere.wire", "wireframe\n    Label \"E\"\n/wireframe\n");
        var alone = folder.Run("--validate", "--strict", "a.wire");
        Assert.Single(alone.ErrLines);
        Assert.Contains("'@Elsewhere'", alone.Err, StringComparison.Ordinal);
        Assert.Equal(0, folder.Run("--validate", "--strict", "a.wire", "sub/Elsewhere.wire").Code);
    }

    [Fact]
    public void A_screen_is_a_block_of_the_same_document_or_of_another_input()
    {
        folder.File("a.md", "```wireframe id=one\nwireframe\n    Button \"A\" @two\n    Button \"B\" @three\n/wireframe\n```\n\n```wireframe id=two\nwireframe\n    Label \"T\"\n/wireframe\n```\n");
        folder.File("b.md", "```wireframe id=three\nwireframe\n    Label \"T\"\n/wireframe\n```\n");
        var alone = folder.Run("--validate", "--strict", "a.md");
        Assert.Equal(1, alone.Code);
        Assert.Contains("a.md(4,5): error: '@three'", alone.Err, StringComparison.Ordinal);
        Assert.Equal(0, folder.Run("--validate", "--strict", "a.md", "b.md").Code);
    }

    // ============ Spacer ============

    /// <summary>The boxes of the children of a row of 400 wide with no padding.</summary>
    private static List<BoundingBox> Row(string children)
    {
        var source = "wireframe clean\n    Horizontal gap=10 padding=0\n" + children + "\n    /Horizontal\n/wireframe\n";
        var row = new LayoutEngine(Themes.Clean).CalculateLayout(WireframeParser.Parse(source).Document!, 400, 600).Children[0];
        return row.Children.Select(c => new BoundingBox(c.Bounds.X - row.Bounds.X, 0, c.Bounds.Width, 0)).ToList();
    }

    [Fact]
    public void A_spacer_pushes_what_follows_to_the_far_side()
    {
        var row = Row("        Button \"A\" w=100\n        Spacer\n        Button \"B\" w=100");
        Assert.Equal(new double[] { 0, 110, 300 }, row.Select(b => b.X));
        Assert.Equal(180, row[1].Width);
    }

    [Fact]
    public void Two_spacers_share_the_room()
    {
        var row = Row("        Spacer\n        Button \"A\" w=100\n        Spacer");
        Assert.Equal(row[0].Width, row[2].Width);
        Assert.Equal(150, row[1].X);
    }

    [Theory]
    [InlineData("        Spacer w=30\n        Button \"A\" w=100", 30)] // its own width
    [InlineData("        Spacer\n        Button \"A\" w=500", 16)] // no room
    [InlineData("        Spacer\n        Vertical\n            Label \"A\"\n        /Vertical", 16)] // the Vertical takes the room
    public void A_spacer_that_has_nothing_to_take_keeps_its_width(string children, double width)
    {
        Assert.Equal(width, Row(children)[0].Width);
    }
}
