using System.Runtime.Versioning;
using System.Text;
using Core;
using Core.Abstractions;
using Core.Commands;
using FluentAssertions;
using Xunit;

namespace Tests.Commands.ConsoleSystem;

[SupportedOSPlatform("Windows")]
[Collection("TermXT interpreter")]
public sealed class AutoSuggestionCommandsTests : IDisposable
{
    private readonly int _savedTabPressCount = GlobalVariables.tabPressCount;
    private readonly string _savedCurrentDirectory = GlobalVariables.currentDirectory;
    private readonly string _savedAliasFile = GlobalVariables.aliasFile;
    private readonly string _tempDirectory = Path.Combine(Path.GetTempPath(), "xt_completion_" + Guid.NewGuid().ToString("N"));
    private readonly string _completionDirectory;

    public AutoSuggestionCommandsTests()
    {
        GlobalVariables.tabPressCount = 0;
        _completionDirectory = Path.Combine(_tempDirectory, "files");
        Directory.CreateDirectory(_completionDirectory);
        GlobalVariables.currentDirectory = Path.Combine(_tempDirectory, "current-directory.txt");
        File.WriteAllText(GlobalVariables.currentDirectory, _completionDirectory);
        GlobalVariables.aliasFile = Path.Combine(_tempDirectory, "aliases.json");
    }

    public void Dispose()
    {
        GlobalVariables.tabPressCount = _savedTabPressCount;
        GlobalVariables.currentDirectory = _savedCurrentDirectory;
        GlobalVariables.aliasFile = _savedAliasFile;
        Directory.Delete(_tempDirectory, true);
    }

    [Theory]
    [InlineData("ls -cf", "-cf", "-cf")]
    [InlineData("wget --n", "--n", "--noping")]
    [InlineData("grep --line-n", "--line-n", "--line-number")]
    [InlineData("ctx li", "li", "list")]
    [InlineData("note -a", "-a", "-add")]
    [InlineData("  hash   -sha2", "-sha2", "-sha256")]
    public void CommandSuggestion_ReturnsMatchingParameter(string input, string prefix, string expected)
    {
        AutoSuggestionCommands.CommandSuggestion(input, prefix).Should().Equal(expected);
    }

    [Theory]
    [InlineData(null, "-")]
    [InlineData("", "-")]
    [InlineData("   ", "-")]
    [InlineData("ls -", null)]
    [InlineData("ls ", "")]
    [InlineData("ls", "ls")]
    [InlineData("ls -unknown", "-unknown")]
    [InlineData("unknown -", "-")]
    [InlineData("cd -", "-")]
    [InlineData("ls l", "l")]
    public void CommandSuggestion_WithoutMatchingParameter_ReturnsEmpty(string? input, string? prefix)
    {
        AutoSuggestionCommands.CommandSuggestion(input!, prefix!).Should().BeEmpty();
    }

    [Fact]
    public void Tab_CyclesMatchingParametersAndWrapsWithoutChangingThePrompt()
    {
        var console = new TestConsole();
        var handler = new KeyHandler(console, null, null);
        Type(handler, "ls -c");

        foreach (var expected in new[] { "ls -c", "ls -cf", "ls -cd", "ls -ct", "ls -c" })
        {
            Press(handler, ConsoleKey.Tab);

            AssertInput(handler, console, expected);
        }
    }

    [Fact]
    public void Tab_PreservesEarlierArgumentsSpacingAndLiteralCharactersAcrossConsoleLines()
    {
        var console = new TestConsole();
        var handler = new KeyHandler(console, null, null);
        const string prefix = "cat -o \"a+b {folder}(1).txt\"   ";
        Type(handler, prefix + "-sm");

        Press(handler, ConsoleKey.Tab);
        Press(handler, ConsoleKey.Tab);

        AssertInput(handler, console, prefix + "-smo");
    }

    [Theory]
    [InlineData("wget --n", "wget --noping")]
    [InlineData("ctx li", "ctx list")]
    [InlineData("note -a", "note -add")]
    [InlineData("hash -sha2", "hash -sha256")]
    public void Tab_SingleMatchRemainsStableOnRepeatedTabs(string input, string expected)
    {
        var console = new TestConsole();
        var handler = new KeyHandler(console, null, null);
        Type(handler, input);

        for (int i = 0; i < 3; i++)
            Press(handler, ConsoleKey.Tab);

        AssertInput(handler, console, expected);
    }

    [Theory]
    [InlineData("ls -unknown")]
    [InlineData("unknown -")]
    [InlineData("cd -")]
    public void Tab_NoMatchLeavesInputUnchangedOnRepeatedTabs(string input)
    {
        var console = new TestConsole();
        var handler = new KeyHandler(console, null, null);
        Type(handler, input);

        for (int i = 0; i < 3; i++)
            Press(handler, ConsoleKey.Tab);

        AssertInput(handler, console, input);
    }

    [Fact]
    public void Tab_EditingThePrefixResetsTheMatches()
    {
        var console = new TestConsole();
        var handler = new KeyHandler(console, null, null);
        Type(handler, "ls -c");
        Press(handler, ConsoleKey.Tab);
        Type(handler, "f");

        Press(handler, ConsoleKey.Tab);
        Press(handler, ConsoleKey.Tab);

        AssertInput(handler, console, "ls -cf");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TypingInTheMiddle_KeepsTheCaretWithTheInsertedTextWhenTheBufferScrolls(bool deferWrap)
    {
        var console = new TestConsole { DeferWrap = deferWrap };
        console.SetBufferSize(12, 3);
        console.WriteLine("");
        console.Write(TestConsole.Prompt);
        var handler = new KeyHandler(console, null, null);
        Type(handler, "abc0123456789xy");
        Press(handler, ConsoleKey.Home);
        for (int i = 0; i < 3; i++)
            Press(handler, ConsoleKey.RightArrow);

        Type(handler, "AB");
        Press(handler, ConsoleKey.Backspace);
        Press(handler, ConsoleKey.Delete);
        Type(handler, "BC");

        const string expected = "abcABC123456789xy";
        handler.Text.Should().Be(expected);
        console.Text.Should().Be(TestConsole.Prompt + expected);
        (console.CursorLeft, console.CursorTop).Should().Be((2, 1));
        handler.MoveCursorEnd();
        (console.CursorLeft, console.CursorTop).Should().Be((1, 2));
    }

    [Fact]
    public void MiddleInsertion_RestoresTheCaretInOneMove()
    {
        var console = new TestConsole();
        var handler = new KeyHandler(console, null, null);
        Type(handler, "ac");
        Press(handler, ConsoleKey.LeftArrow);
        int movesBefore = console.CursorMoves;

        Type(handler, "b");

        handler.Text.Should().Be("abc");
        console.Text.Should().Be(TestConsole.Prompt + "abc");
        console.CursorLeft.Should().Be(TestConsole.Prompt.Length + 2);
        (console.CursorMoves - movesBefore).Should().BeLessThanOrEqualTo(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WrappingExistingWordsInQuotes_KeepsBothQuotes(bool closingQuoteFirst)
    {
        AssertWrapInQuotes("i ", "was in", " here", closingQuoteFirst);
    }

    [Theory]
    [InlineData(" tail", false)]
    [InlineData(" tail", true)]
    [InlineData("", false)]
    [InlineData("", true)]
    public void WrappingAnExistingPathInQuotes_KeepsBothQuotes(string suffix, bool closingQuoteFirst)
    {
        string path = Path.Combine(_completionDirectory, "some file.txt");
        File.WriteAllText(path, "");
        AssertWrapInQuotes("cat ", path, suffix, closingQuoteFirst);
    }

    private static void AssertWrapInQuotes(string prefix, string words, string suffix, bool closingQuoteFirst)
    {
        var console = new TestConsole();
        var handler = new KeyHandler(console, null, null);
        Type(handler, prefix + words + suffix);
        var quote = new ConsoleKeyInfo('"', ConsoleKey.Oem7, true, false, false);

        int first = closingQuoteFirst ? prefix.Length + words.Length : prefix.Length;
        int second = closingQuoteFirst ? prefix.Length : prefix.Length + words.Length + 1;
        for (int i = handler.Text.Length; i > first; i--)
            Press(handler, ConsoleKey.LeftArrow);
        handler.Handle(quote);

        if (closingQuoteFirst)
        {
            for (int i = first + 1; i > second; i--)
                Press(handler, ConsoleKey.LeftArrow);
        }
        else if (suffix.Length == 0)
            handler.MoveCursorEnd();
        else
        {
            foreach (char unused in words)
                Press(handler, ConsoleKey.RightArrow);
        }
        handler.Handle(quote);

        string expected = $"{prefix}\"{words}\"{suffix}";
        handler.Text.Should().Be(expected);
        console.Text.Should().Be(TestConsole.Prompt + expected);
        (console.CursorTop * console.BufferWidth + console.CursorLeft)
            .Should().Be(TestConsole.Prompt.Length + second + 1);
    }

    [Fact]
    public void EditingAQuotedPath_PreservesQuotesAndCaretWhenThePathBecomesValid()
    {
        string path = Path.Combine(_completionDirectory, "some file.txt");
        File.WriteAllText(path, "");
        var console = new TestConsole();
        var handler = new KeyHandler(console, null, null);
        Type(handler, $"cat \"{path.Replace("some file", "some ile")}\" tail");
        foreach (char unused in "ile.txt\" tail")
            Press(handler, ConsoleKey.LeftArrow);

        Type(handler, "f");
        Type(handler, "X");

        string expected = $"cat \"{path.Replace("some file", "some fXile")}\" tail";
        handler.Text.Should().Be(expected);
        console.Text.Should().Be(TestConsole.Prompt + expected);
        (console.CursorTop * console.BufferWidth + console.CursorLeft)
            .Should().Be(TestConsole.Prompt.Length + expected.Length - "ile.txt\" tail".Length);
    }

    [Fact]
    public void InsertingAnEntireQuotedPathAtOnce_StillTrimsDroppedPathQuotes()
    {
        string path = Path.Combine(_completionDirectory, "some file.txt");
        File.WriteAllText(path, "");
        var console = new TestConsole();
        var handler = new KeyHandler(console, null, null);
        Type(handler, "cat  tail");
        foreach (char unused in " tail")
            Press(handler, ConsoleKey.LeftArrow);

        Type(handler, $"\"{path}\"");
        Type(handler, "!");

        handler.Text.Should().Be($"cat {path}! tail");
        console.Text.Should().Be(TestConsole.Prompt + handler.Text);
        (console.CursorTop * console.BufferWidth + console.CursorLeft)
            .Should().Be(TestConsole.Prompt.Length + $"cat {path}!".Length);
    }

    [Fact]
    public void Tab_NewArgumentStartsItsOwnCompletion()
    {
        var console = new TestConsole();
        var handler = new KeyHandler(console, null, null);
        Type(handler, "ls -c");
        Press(handler, ConsoleKey.Tab);
        Press(handler, ConsoleKey.Tab);
        Type(handler, " -d");

        Press(handler, ConsoleKey.Tab);

        AssertInput(handler, console, "ls -cf -d");
    }

    [Fact]
    public void Tab_NewInputHandlerStartsWithTheFirstMatch()
    {
        var firstHandler = new KeyHandler(new TestConsole(), null, null);
        Type(firstHandler, "ls -c");
        Press(firstHandler, ConsoleKey.Tab);
        Press(firstHandler, ConsoleKey.Tab);
        var console = new TestConsole();
        var nextHandler = new KeyHandler(console, null, null);
        Type(nextHandler, "ls -c");

        Press(nextHandler, ConsoleKey.Tab);

        AssertInput(nextHandler, console, "ls -c");
    }

    [Fact]
    public void Tab_CompletesParametersEvenAfterAFileCompletionTab()
    {
        var console = new TestConsole();
        var handler = new KeyHandler(console, null, null);
        Type(handler, "ls ");
        Press(handler, ConsoleKey.Tab);
        Type(handler, "-du");

        Press(handler, ConsoleKey.Tab);

        AssertInput(handler, console, "ls -dup");
    }

    [Theory]
    [InlineData("xte -raw someFi", "someFile.txt", "xte -raw someFile.txt")]
    [InlineData("xte -raw   someFi", "someFile.txt", "xte -raw   someFile.txt")]
    [InlineData("xte -syntax text -raw someFi", "someFile.txt", "xte -syntax text -raw someFile.txt")]
    [InlineData("xte -raw ", "someFile.txt", "xte -raw someFile.txt")]
    [InlineData("xte someFi", "someFile.txt", "xte someFile.txt")]
    [InlineData("xte", "someFile.txt", "xte someFile.txt")]
    [InlineData("cat -o output.txt someFi", "someFile.txt", "cat -o output.txt someFile.txt")]
    [InlineData("grep -n error someFi", "someFile.txt", "grep -n error someFile.txt")]
    [InlineData("xte -raw \"some Fi", "some File.txt", "xte -raw \"some File.txt\"")]
    [InlineData("xte -raw some Fi", "some File.txt", "xte -raw some File.txt")]
    public void DoubleTab_CompletesFileAfterParameters(string input, string fileName, string expected)
    {
        File.WriteAllText(Path.Combine(_completionDirectory, fileName), "test");
        var console = new TestConsole();
        var handler = new KeyHandler(console, null, null);
        Type(handler, input);

        Press(handler, ConsoleKey.Tab);
        AssertInput(handler, console, input);
        Press(handler, ConsoleKey.Tab);

        AssertInput(handler, console, expected);
    }

    [Theory]
    [InlineData("xte -raw someDir", "xte -raw someDirectory\\")]
    [InlineData("ls -d someDir", "ls -d someDirectory\\")]
    [InlineData("snap save someDir", "snap save someDirectory\\")]
    public void DoubleTab_CompletesDirectoryAfterParameters(string input, string expected)
    {
        Directory.CreateDirectory(Path.Combine(_completionDirectory, "someDirectory"));
        var console = new TestConsole();
        var handler = new KeyHandler(console, null, null);
        Type(handler, input);

        Press(handler, ConsoleKey.Tab);
        Press(handler, ConsoleKey.Tab);

        AssertInput(handler, console, expected);
    }

    [Theory]
    [InlineData("someDirectory\\someFi", "someDirectory\\someFile.txt")]
    [InlineData("someDirectory/someFi", "someDirectory/someFile.txt")]
    public void DoubleTab_CompletesNestedPathAfterParameters(string path, string expected)
    {
        Directory.CreateDirectory(Path.Combine(_completionDirectory, "someDirectory"));
        File.WriteAllText(Path.Combine(_completionDirectory, "someDirectory", "someFile.txt"), "test");
        var console = new TestConsole();
        var handler = new KeyHandler(console, null, null);
        Type(handler, "xte -raw " + path);

        Press(handler, ConsoleKey.Tab);
        Press(handler, ConsoleKey.Tab);

        AssertInput(handler, console, "xte -raw " + expected);
    }

    [Fact]
    public void DoubleTab_CompletesAbsolutePathAfterParameters()
    {
        File.WriteAllText(Path.Combine(_completionDirectory, "someFile.txt"), "test");
        var console = new TestConsole();
        var handler = new KeyHandler(console, null, null);
        Type(handler, "xte -raw " + Path.Combine(_completionDirectory, "someFi"));

        Press(handler, ConsoleKey.Tab);
        Press(handler, ConsoleKey.Tab);

        AssertInput(handler, console, "xte -raw " + Path.Combine(_completionDirectory, "someFile.txt"));
    }

    [Fact]
    public void DoubleTab_CompletesFileAfterCompletingParameter()
    {
        File.WriteAllText(Path.Combine(_completionDirectory, "someFile.txt"), "test");
        var console = new TestConsole();
        var handler = new KeyHandler(console, null, null);
        Type(handler, "xte -r");
        Press(handler, ConsoleKey.Tab);
        Type(handler, " someFi");

        Press(handler, ConsoleKey.Tab);
        AssertInput(handler, console, "xte -raw someFi");
        Press(handler, ConsoleKey.Tab);

        AssertInput(handler, console, "xte -raw someFile.txt");
    }

    [Fact]
    public void DoubleTab_CompletesAliasPathAfterParameters()
    {
        File.WriteAllText(GlobalVariables.aliasFile, "[{\"CommandName\":\"myeditor\",\"Command\":\"xte %1\"}]");
        File.WriteAllText(Path.Combine(_completionDirectory, "someFile.txt"), "test");
        var console = new TestConsole();
        var handler = new KeyHandler(console, null, null);
        Type(handler, "myeditor -raw someFi");

        Press(handler, ConsoleKey.Tab);
        Press(handler, ConsoleKey.Tab);

        AssertInput(handler, console, "myeditor -raw someFile.txt");
    }

    [Fact]
    public void DoubleTab_WithoutMatchingPathLeavesInputUnchanged()
    {
        var console = new TestConsole();
        var handler = new KeyHandler(console, null, null);
        Type(handler, "xte -raw missing\\someFi");

        for (int i = 0; i < 4; i++)
            Press(handler, ConsoleKey.Tab);

        AssertInput(handler, console, "xte -raw missing\\someFi");
    }

    [Theory]
    [InlineData("xte -raw ", "")]
    [InlineData("xte -raw some", "some")]
    public void GetPathSuggestions_IncludesAllMatchingFilesAndDirectoriesAfterParameter(string input, string pathPrefix)
    {
        Directory.CreateDirectory(Path.Combine(_completionDirectory, "someDirectory"));
        File.WriteAllText(Path.Combine(_completionDirectory, "someFile.txt"), "test");
        File.WriteAllText(Path.Combine(_completionDirectory, "someOtherFile.txt"), "test");

        var suggestions = AutoSuggestionCommands.GetPathSuggestions(input, "xte", _completionDirectory,
            GlobalVariables.TypeSuggestions.All, out int pathStart);

        suggestions.Should().Equal("someDirectory\\", "someFile.txt", "someOtherFile.txt");
        input.Substring(pathStart).Should().Be(pathPrefix);
        input.Substring(0, pathStart).Should().Be("xte -raw ");
    }

    private static void Type(KeyHandler handler, string text)
    {
        foreach (char character in text)
            handler.Handle(new ConsoleKeyInfo(character, ConsoleKey.A, false, false, false));
    }

    private static void Press(KeyHandler handler, ConsoleKey key)
    {
        handler.Handle(new ConsoleKeyInfo('\0', key, false, false, false));
    }

    private static void AssertInput(KeyHandler handler, TestConsole console, string expected)
    {
        handler.Text.Should().Be(expected);
        console.Text.Should().Be((TestConsole.Prompt + expected).TrimEnd(' '));
        (console.CursorTop * console.BufferWidth + console.CursorLeft)
            .Should().Be(TestConsole.Prompt.Length + expected.Length);
    }

    private sealed class TestConsole : IConsole
    {
        public const string Prompt = "prompt> ";
        private readonly StringBuilder _buffer = new();
        public int CursorLeft { get; private set; }
        public int CursorTop { get; private set; }
        public int CursorMoves { get; private set; }
        public bool DeferWrap { get; init; }
        private bool _wrapPending;
        public int BufferWidth { get; private set; } = 32;
        public int BufferHeight { get; private set; } = 100;
        public string Text => _buffer.ToString().TrimEnd(' ');

        public TestConsole() => Write(Prompt);

        public void SetCursorPosition(int left, int top)
        {
            left.Should().BeInRange(0, BufferWidth - 1);
            top.Should().BeInRange(0, BufferHeight - 1);
            CursorMoves++;
            CursorLeft = left;
            CursorTop = top;
            _wrapPending = false;
        }

        public void SetBufferSize(int width, int height)
        {
            BufferWidth = width;
            BufferHeight = height;
        }

        public void Write(string value)
        {
            foreach (char character in value)
            {
                if (character == '\r')
                {
                    CursorLeft = 0;
                    _wrapPending = false;
                    continue;
                }
                if (character == '\n')
                {
                    AdvanceRow();
                    continue;
                }
                if (_wrapPending)
                    AdvanceRow();
                int position = CursorTop * BufferWidth + CursorLeft;
                while (_buffer.Length <= position)
                    _buffer.Append(' ');
                _buffer[position] = character;
                if (CursorLeft < BufferWidth - 1)
                    CursorLeft++;
                else if (DeferWrap)
                    _wrapPending = true;
                else
                    AdvanceRow();
            }
        }

        private void AdvanceRow()
        {
            CursorLeft = 0;
            _wrapPending = false;
            if (CursorTop < BufferHeight - 1)
                CursorTop++;
            else
                _buffer.Remove(0, Math.Min(_buffer.Length, BufferWidth));
        }

        public void WriteLine(string value) => Write(value + Environment.NewLine);
    }
}
