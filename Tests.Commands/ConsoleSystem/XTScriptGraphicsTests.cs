using System.Drawing;
using Core;
using FluentAssertions;
using Xunit;

namespace Tests.Commands.ConsoleSystem;

public partial class XTScriptTests
{
    [Theory]
    [InlineData("gfx")]
    [InlineData("gfx unknown")]
    [InlineData("gfx window 32 32 \"missing quote")]
    [InlineData("gfx polygon #ff0000 1 1 2 2 3 3 4")]
    [InlineData("gfx circle 0 0 10")]
    [InlineData("gfx show extra")]
    [InlineData("gfx button send 10 20 100 32 \"Send\"")]
    [InlineData("gfx textbox name 20 30 180")]
    [InlineData("gfx label title 20 30 180 32")]
    [InlineData("gfx set name")]
    [InlineData("gfx get")]
    public void Graphics_InvalidSyntaxPreventsExecution(string statement)
    {
        string script = CreateScript("print started", statement);
        RunCheck(script).Should().Contain("Line 2:");
        RunScript(script).Should().Contain("Script not executed").And.NotContain("started");
    }

    [Fact]
    public void Graphics_CheckHasNoDrawingOrWindowSideEffects()
    {
        RunCheck(CreateScript("gfx window 32 32 Test", "gfx save check.png", "gfx show"))
            .Should().Contain("is valid");
        File.Exists(Path.Combine(_tempDir, "check.png")).Should().BeFalse();
    }

    [Fact]
    public void Graphics_InterpolatesValuesAndDrawsIntoAPerScriptCanvas()
    {
        string script = CreateScript(
            "set title = My Canvas", "gfx window 80 60 {title}", "gfx clear #112233",
            "set color = #ff0000", "gfx rect 5 5 10 10 {color}", "gfx circle 25 10 5 #00ff00",
            "gfx line 35 10 45 10 #0000ff 3", "gfx polygon #ffff00 50 5 70 5 60 17",
            "gfx rect 0 20 20 40 #000000 #ffffff", "gfx text 25 24 12 #FFFFFF {title}",
            "gfx save {1}");
        RunScript(script, "-p \"my canvas.png\"").Should().BeEmpty();
        GlobalVariables.isErrorCommand.Should().BeFalse();
        using var bitmap = new Bitmap(Path.Combine(_tempDir, "my canvas.png"));
        bitmap.Size.Should().Be(new Size(80, 60));
        bitmap.GetPixel(2, 2).ToArgb().Should().Be(Color.FromArgb(0x11, 0x22, 0x33).ToArgb());
        bitmap.GetPixel(10, 10).ToArgb().Should().Be(Color.Red.ToArgb());
        bitmap.GetPixel(25, 10).ToArgb().Should().Be(Color.Lime.ToArgb());
        bitmap.GetPixel(40, 10).ToArgb().Should().Be(Color.Blue.ToArgb());
        bitmap.GetPixel(60, 9).ToArgb().Should().Be(Color.Yellow.ToArgb());
        bitmap.GetPixel(10, 24).R.Should().BeLessThan(bitmap.GetPixel(10, 55).R);
        RunScript(CreateScript("gfx show")).Should().Contain("[line 1] Use 'gfx window'");
        GlobalVariables.isErrorCommand.Should().BeTrue();
    }

    [Theory]
    [InlineData("gfx window 0 64 Test", "integer")]
    [InlineData("gfx window 64 4097 Test", "integer")]
    [InlineData("gfx circle 0 0 -3 #000000", "integer")]
    [InlineData("gfx clear #12345Z", "color")]
    [InlineData("gfx save test.txt", ".png")]
    [InlineData("gfx get unknown", "Control 'unknown' not found")]
    [InlineData("gfx button save 0 0 20 20 Save missing", "Function 'missing' not found")]
    [InlineData("gfx close", "No graphics window")]
    [InlineData("gfx textbox empty 0 0 0 16", "integer")]
    public void Graphics_RuntimeErrorsAreCatchableAndKeepTheSourceLine(string statement, string message)
    {
        RunScript(CreateScript("gfx window 40 30 Test", "try", statement, "catch",
            "print {error_message}", "end")).Should().StartWith("[line 3]").And.Contain(message);
        GlobalVariables.isErrorCommand.Should().BeFalse();
    }

    [Fact]
    public void Graphics_ControlsKeepLiteralTextUntilReplacedOrAWindowIsReset()
    {
        string script = CreateScript(
            "gfx window 400 240 Test",
            "gfx textbox name 10 10 280 30 {1}",
            "gfx get NAME", "print {result}",
            "gfx label reply 10 50 280 30 \"\" #123456 18",
            "gfx set reply \"Hello {result}!\"",
            "gfx get reply", "print {result}",
            "gfx button ok 10 90 120 30 \"Say hello\" greet",
            "gfx get ok", "print {result}",
            "gfx set name \"\"", "gfx get name", "print cleared=[{result}]",
            "try", "gfx label Name 10 130 280 30 Duplicate", "catch", "print duplicate", "end",
            "gfx window 200 200 Next", "try", "gfx get reply", "catch", "print removed", "end",
            "func greet", "print unexpected", "end");

        RunScriptLines(script, "-p \"Ada & Max | {1}\"").Should().Equal(
            "Ada & Max | {1}", "Hello Ada & Max | {1}!", "Say hello", "cleared=[]", "duplicate", "removed");
        GlobalVariables.isErrorCommand.Should().BeFalse();
    }

    [Fact]
    public void Graphics_GreetingCardDeclaresControlsAndHandlersWithoutOpeningTheWindow()
    {
        string example = Path.Combine(AppContext.BaseDirectory, "TermXT_Examples", "greeting_card.xt");
        var source = File.ReadAllLines(example);
        Array.IndexOf(source, "gfx show").Should().BeGreaterThan(0);
        RunScriptLines(CreateScript(source.Select(line => line == "gfx show" ?
            "gfx set name Ada\ncall updateCard\ngfx get greeting\nprint {result}" : line).ToArray()))
            .Should().Equal("Hello, Ada!");
        GlobalVariables.isErrorCommand.Should().BeFalse();
    }

    [Fact]
    public void Graphics_SunsetExampleRendersWithoutOpeningAWindow()
    {
        string example = Path.Combine(AppContext.BaseDirectory, "TermXT_Examples", "sunset.xt");
        RunScript('"' + example + '"', "-p scene.png").Should().BeEmpty();
        using var scene = new Bitmap(Path.Combine(_tempDir, "scene.png"));
        scene.Size.Should().Be(new Size(960, 600));
        scene.GetPixel(609, 210).R.Should().BeGreaterThan(scene.GetPixel(4, 5).R);
    }
}
