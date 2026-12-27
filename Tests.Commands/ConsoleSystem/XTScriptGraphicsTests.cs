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
    [InlineData("gfx timer 32")]
    [InlineData("gfx key")]
    [InlineData("gfx key steer extra")]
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
    public void Graphics_NamedColorsMixWithHexAndKeepAlpha()
    {
        RunScript(CreateScript(
            "gfx window 100 60 Test", "gfx clear navy", "set tint = GrEeN",
            "gfx circle 12 12 8 {tint}", "gfx circle 36 12 8 #008000",
            "gfx circle 60 12 8 #26FFE3A5", "gfx circle 84 12 8 transparent",
            "gfx rect 0 25 20 35 black #FFFFFF", "gfx line 25 30 45 30 LightGrey 4",
            "gfx polygon gold 50 25 70 25 60 45", "gfx text 70 35 12 white Test",
            "gfx label title 0 0 30 20 Test purple", "gfx button go 0 20 30 30 Go start teal",
            "gfx save mixed.png", "func start", "end")).Should().BeEmpty();
        using var bitmap = new Bitmap(Path.Combine(_tempDir, "mixed.png"));
        bitmap.GetPixel(12, 12).ToArgb().Should().Be(Color.Green.ToArgb());
        bitmap.GetPixel(36, 12).Should().Be(bitmap.GetPixel(12, 12));
        bitmap.GetPixel(60, 12).R.Should().BeInRange(37, 39);
        bitmap.GetPixel(84, 12).ToArgb().Should().Be(Color.Navy.ToArgb());
        bitmap.GetPixel(10, 30).R.Should().BeLessThan(bitmap.GetPixel(10, 50).R);
        bitmap.GetPixel(34, 30).ToArgb().Should().Be(Color.LightGray.ToArgb());
        bitmap.GetPixel(60, 30).ToArgb().Should().Be(Color.Gold.ToArgb());
    }

    [Fact]
    public void Graphics_ColorListMatchesThePalette()
    {
        string list = RunScript("-colors");
        list.Should().MatchRegex(@"\bgreen\s+#008000\b").And.Contain("rebeccapurple");
        foreach (var color in TermXtSyntax.GraphicsColors)
            list.Should().Contain($"{color.Key,-20} {color.Value}");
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
    [InlineData("gfx clear gren", "xt -colors")]
    [InlineData("gfx clear 123", "color")]
    [InlineData("gfx clear activeborder", "color")]
    [InlineData("gfx key missing", "Function 'missing' not found")]
    [InlineData("gfx timer 20 missing", "Function 'missing' not found")]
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
    public void Graphics_TimerRejectsANonPositiveInterval()
    {
        RunScript(CreateScript("gfx window 40 30 Test", "gfx timer 0 tick", "func tick", "end"))
            .Should().Contain("[line 2]").And.Contain("integer");
    }

    [Fact]
    public void Graphics_StarDriftSteeringPauseScoringAndReplay()
    {
        string example = Path.Combine(AppContext.BaseDirectory, "TermXT_Examples", "star_drift.xt");
        var source = File.ReadAllLines(example);
        Array.IndexOf(source, "gfx show").Should().BeGreaterThan(0);
        // Call the actual event handlers without opening a desktop window.
        const string play = """
            call advance
            print {state} {y}
            call steer Space
            call steer Right
            call steer Space
            call steer Left
            call advance
            print {state} {ship} {y}
            call steer Space
            set y = 439
            call advance
            print {state} {score} {lives}
            loop 9
                set starOffset = eval {star} % 100
                set mineOffset = eval {mine} % 100
                if {starOffset} != 50 || {mineOffset} != 50
                    print "unreachable lane"
                end
                if {star} == {mine}
                    print "overlapping lanes"
                end
                set ship = {star}
                set y = 439
                call advance
            end
            print {state} {score} {lives}
            call steer Space
            loop 3
                set ship = {mine}
                set y = 439
                call advance
            end
            print {state} {score} {lives}
            call steer Space
            loop 3
                call steer A
            end
            print {state} {score} {lives} {ship}
            """;
        RunScriptLines(CreateScript(source.Select(line => line == "gfx show" ? play : line).ToArray()))
            .Should().Equal("ready 206", "paused 350 206", "flying 1 3", "won 10 3", "lost 0 0", "flying 0 3 50");
        GlobalVariables.isErrorCommand.Should().BeFalse();
    }

    [Fact]
    public void Graphics_SkyRelayProjectsDepthAndCanBeFlownFromStartToFinish()
    {
        string example = Path.Combine(AppContext.BaseDirectory, "TermXT_Examples", "sky_relay.xt");
        var source = File.ReadAllLines(example);
        Array.IndexOf(source, "gfx show").Should().BeGreaterThan(0);
        // Use the real flight controls. Advance the simulation between gates without drawing every frame.
        const string flight = """
            call project 84 108 72
            print {u} {v}
            call project 84 108 144
            print {u} {v}
            call fly
            print {state} {distance}
            call steer Space
            call steer Space
            call steer Right
            call fly
            print {state} {distance} {aimX}
            call steer Space
            each keys in wait,D,W,AA,S,DS,WW,DSS,AA
                set gateNumber = {passed}
                if {keys} != wait
                    set length = len {keys}
                    loop {length}
                        set offset = eval {i} - 1
                        set key = substr {keys} {offset} 1
                        call steer {key}
                    end
                end
                loop 80
                    if {passed} != {gateNumber} || {state} != flying
                        break
                    end
                    call move
                end
            end
            call render
            print {state} {passed} {score} {hull}
            call steer Space
            loop 300
                if {state} != flying
                    break
                end
                call move
            end
            call render
            print {state} {passed} {score} {hull}
            call steer Space
            print {state} {passed} {score} {hull}
            """;

        RunScriptLines(CreateScript(source.Select(line => line == "gfx show" ? flight : line).ToArray()))
            .Should().Equal("640 218", "560 218", "ready 224", "paused 224 64",
                "won 9 9 3", "lost 4 1 0", "flying 0 0 3");
        GlobalVariables.isErrorCommand.Should().BeFalse();
    }

    [Fact]
    public void Graphics_SunsetExampleRendersWithoutOpeningAWindow()
    {
        string example = Path.Combine(AppContext.BaseDirectory, "TermXT_Examples", "sunset.xt");
        RunScript('"' + example + '"', "-p scene.png").Should().BeEmpty();
        using var scene = new Bitmap(Path.Combine(_tempDir, "scene.png"));
        // The export must match the canvas declared by the example, including custom sizes.
        File.ReadLines(example).First(line => line.StartsWith("gfx window "))
            .Should().StartWith($"gfx window {scene.Width} {scene.Height} ");
        scene.GetPixel(609, 210).R.Should().BeGreaterThan(scene.GetPixel(4, 5).R);
    }
}
