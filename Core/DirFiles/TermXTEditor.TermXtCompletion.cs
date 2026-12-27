using System;
using System.Collections.Generic;
using System.Globalization;

namespace Core.DirFiles
{
    public sealed partial class TermXTEditor
    {
        private enum TermXtCompletionKind
        {
            None,
            Keyword,
            Expression,
            Function,
            Variable,
            LinesVariable,
            EachIn,
            EachSource,
            Graphics,
            GraphicsColor,
            Condition,
            Command
        }

        private TermXtCompletionKind _termXtCompletionKind;
        private bool _termXtCompletionManual;
        private readonly HashSet<string> _termXtCommandNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, string> s_termXtCompletionDetails =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["set"] = "set <name> = <value>",
                ["print"] = "print <text>",
                ["gfx"] = "gfx window <width> <height> \"title\" ... gfx show",
                ["run"] = "run <command>",
                ["capture"] = "capture <name> = <command>",
                ["input"] = "input <name> = <prompt>",
                ["read"] = "read <name> = <path>",
                ["write"] = "write <path> <text>",
                ["append"] = "append <path> <text>",
                ["wait"] = "wait <milliseconds>",
                ["call"] = "call <function> [arguments]",
                ["if"] = "if <condition> ... end",
                ["elif"] = "elif <condition>",
                ["else"] = "else branch",
                ["end"] = "close the current block",
                ["loop"] = "loop <count> ... end",
                ["while"] = "while <condition> ... end",
                ["each"] = "each <name> in <values> ... end",
                ["func"] = "func <name> ... end",
                ["try"] = "try ... catch ... end",
                ["catch"] = "handle an error in try",
                ["break"] = "exit the current loop",
                ["continue"] = "next loop iteration",
                ["return"] = "return [value] from a function",
                ["exit"] = "stop the script",
                ["eval"] = "eval <arithmetic expression>",
                ["upper"] = "upper <text>",
                ["lower"] = "lower <text>",
                ["len"] = "len <text>",
                ["trim"] = "trim <text>",
                ["substr"] = "substr <text> <start> <length>",
                ["replace"] = "replace <text> <old> <new>",
                ["in"] = "each <name> in <values>",
                ["lines:"] = "lines:<variable> - iterate nonempty lines",
                ["not"] = "negate a condition",
                ["contains"] = "<text> contains <value>",
                ["startswith"] = "<text> startswith <prefix>",
                ["endswith"] = "<text> endswith <suffix>",
                ["true"] = "true condition",
                ["false"] = "false condition",
                ["&&"] = "both conditions must be true",
                ["||"] = "either condition may be true"
            };

        private static readonly Dictionary<string, string> s_termXtBuiltinVariables =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["argc"] = "argument count",
                ["DATE"] = "current date (yyyy-MM-dd)",
                ["TIME"] = "current time (HH:mm:ss)",
                ["USER"] = "current account name",
                ["PC"] = "computer name",
                ["CWD"] = "current working directory",
                ["i"] = "loop iteration (starting at 1)",
                ["result"] = "most recent function return value",
                ["error"] = "whether the last operation failed",
                ["error_message"] = "most recent error message"
            };

        private bool IsTermXtCompletionContext()
        {
            return _syntax == TermXTEditorSyntax.TermXt && !IsCSharpCompletionContext();
        }

        private bool HasTermXtStatements()
        {
            foreach (string source in _lines)
            {
                switch (FirstWord(source.TrimStart()).ToLowerInvariant())
                {
                    case "set": case "print": case "run": case "capture": case "input":
                    case "read": case "write": case "append": case "wait": case "loop":
                    case "each": case "func": case "call": case "gfx": case "elif": case "end": return true;
                }
            }
            return false;
        }

        private bool RefreshTermXtCompletion(bool manual)
        {
            if (_mode != Mode.Insert || !TryGetTermXtCompletionContext(
                out TermXtCompletionKind kind, out int startColumn, out string prefix))
            {
                DismissCompletion();
                return false;
            }

            bool reuse = _completionActive && _termXtCompletionKind == kind &&
                _completionStartLine == _cursorLine && _completionStartCol == startColumn;
            manual |= reuse && _termXtCompletionManual;
            bool immediate = kind == TermXtCompletionKind.Variable ||
                kind == TermXtCompletionKind.LinesVariable || kind == TermXtCompletionKind.Function ||
                kind == TermXtCompletionKind.Command || kind == TermXtCompletionKind.Graphics ||
                kind == TermXtCompletionKind.GraphicsColor;
            if (!manual && !immediate && prefix.Length < 2)
            {
                DismissCompletion();
                return false;
            }

            string selectedLabel = reuse ? _completionItems[_completionSelectedIndex].Label : null;
            List<CompletionItem> allItems = reuse
                ? new List<CompletionItem>(_completionAllItems)
                : BuildTermXtCompletionItems(kind);

            // Positional arguments have no fixed upper limit.
            if ((kind == TermXtCompletionKind.Variable || kind == TermXtCompletionKind.LinesVariable) &&
                int.TryParse(prefix, NumberStyles.None, CultureInfo.InvariantCulture, out int argument) && argument > 0 &&
                !allItems.Exists(item => item.Label == prefix))
            {
                allItems.Add(new CompletionItem(prefix, prefix, "variable", "argument " + prefix, 20));
            }

            int limit = kind == TermXtCompletionKind.GraphicsColor ? allItems.Count : CompletionMaxItems;
            List<CompletionItem> items = FilterCompletionItems(allItems, prefix, limit);
            if (items.Count == 0)
            {
                DismissCompletion();
                if (manual)
                    Status("No TermXT completions");
                return false;
            }

            SetCompletionSession(new CompletionSession(_cursorLine, startColumn, false, allItems, items), selectedLabel);
            _termXtCompletionKind = kind;
            _termXtCompletionManual = manual;
            if (manual)
                Status("IntelliSense " + items.Count + " " + Pluralize("item", items.Count));
            return true;
        }

        private bool TryGetTermXtCompletionContext(
            out TermXtCompletionKind kind, out int startColumn, out string prefix)
        {
            kind = TermXtCompletionKind.None;
            startColumn = _cursorCol;
            prefix = string.Empty;
            if (_cursorLine < 0 || _cursorLine >= _lines.Count || HasSelection())
                return false;

            string line = CurrentLine();
            if (_cursorCol < 0 || _cursorCol > line.Length || line.TrimStart().StartsWith("#", StringComparison.Ordinal))
                return false;

            // Interpolation is valid even inside quoted text.
            while (startColumn > 0 && IsTermXtVariablePart(line[startColumn - 1]))
                startColumn--;
            prefix = line.Substring(startColumn, _cursorCol - startColumn);
            if (startColumn > 0 && line[startColumn - 1] == '{')
            {
                kind = TermXtCompletionKind.Variable;
                return true;
            }

            string typed = line.Substring(0, _cursorCol).TrimStart();
            string command = FirstWord(typed).ToLowerInvariant();
            int commandStart = _cursorCol - typed.Length;
            int commandEnd = commandStart + command.Length;
            if (commandEnd == _cursorCol)
            {
                startColumn = commandStart;
                prefix = typed;
                kind = TermXtCompletionKind.Keyword;
                return IsTermXtVariableName(prefix) || prefix.Length == 0;
            }

            // All other completion contexts are outside double-quoted text.
            bool inQuotes = false;
            for (int i = 0; i < _cursorCol; i++)
                if (line[i] == '"') inQuotes = !inQuotes;
            if (inQuotes)
                return false;

            int argumentStart = commandEnd;
            while (argumentStart < _cursorCol && char.IsWhiteSpace(line[argumentStart]))
                argumentStart++;

            if (command == "gfx" && startColumn == argumentStart)
            {
                kind = TermXtCompletionKind.Graphics;
                return true;
            }

            if (command == "gfx" && startColumn > argumentStart && char.IsWhiteSpace(line[startColumn - 1]) &&
                IsGraphicsColorArgument(line[argumentStart..startColumn]))
            {
                kind = TermXtCompletionKind.GraphicsColor;
                return true;
            }

            int handlerStart = command == "gfx" ? GraphicsHandlerStart(line, argumentStart) : -1;
            if (command == "call" || (handlerStart >= 0 && handlerStart <= _cursorCol))
            {
                startColumn = command == "call" ? argumentStart : handlerStart;
                prefix = line.Substring(startColumn, _cursorCol - startColumn);
                foreach (char c in prefix)
                    if (!IsTermXtCompletionPart(c, TermXtCompletionKind.Function)) return false;
                kind = TermXtCompletionKind.Function;
                return true;
            }

            if (command == "set")
            {
                int equals = line.IndexOf('=', commandEnd);
                if (equals < 0 || equals >= _cursorCol)
                    return false;
                int expressionStart = equals + 1;
                while (expressionStart < _cursorCol && char.IsWhiteSpace(line[expressionStart]))
                    expressionStart++;
                if (expressionStart != startColumn)
                    return false;
                kind = TermXtCompletionKind.Expression;
                return true;
            }

            int commandTextStart = command == "run" ? argumentStart :
                command == "capture" ? line.IndexOf('=', commandEnd) + 1 : -1;
            if (commandTextStart > 0 && commandTextStart <= _cursorCol &&
                TryGetTermXtCommandPrefix(line, commandTextStart, _cursorCol, out startColumn, out prefix))
            {
                kind = TermXtCompletionKind.Command;
                return true;
            }

            string beforePrefix = line.Substring(argumentStart, Math.Max(0, startColumn - argumentStart)).Trim();
            if (command == "each")
            {
                string name = FirstWord(beforePrefix);
                if (!IsTermXtVariableName(name))
                    return false;
                string afterName = beforePrefix.Substring(name.Length).TrimStart();
                if (afterName.Length == 0 && startColumn > argumentStart + name.Length)
                    kind = TermXtCompletionKind.EachIn;
                else if (string.Equals(afterName, "in", StringComparison.OrdinalIgnoreCase) &&
                    startColumn > 0 && char.IsWhiteSpace(line[startColumn - 1]))
                    kind = TermXtCompletionKind.EachSource;
                else if (string.Equals(FirstWord(afterName), "in", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(afterName.Substring(2).Trim(), "lines:", StringComparison.OrdinalIgnoreCase))
                    kind = TermXtCompletionKind.LinesVariable;
                return kind != TermXtCompletionKind.None;
            }

            if ((command == "if" || command == "elif" || command == "while") &&
                startColumn > 0 && (char.IsWhiteSpace(line[startColumn - 1]) || line[startColumn - 1] == '('))
            {
                kind = TermXtCompletionKind.Condition;
                return true;
            }

            return false;
        }

        private List<CompletionItem> BuildTermXtCompletionItems(TermXtCompletionKind kind)
        {
            var items = new List<CompletionItem>();
            var labels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            switch (kind)
            {
                case TermXtCompletionKind.Keyword:
                    foreach (string keyword in s_termXtLineKeywords)
                    {
                        AddTermXtWordCompletion(items, keyword, "keyword");
                        labels.Add(keyword);
                    }
                    foreach (string command in _termXtCommandNames)
                        if (labels.Add(command)) items.Add(new CompletionItem(command, command, "command", "xTerminal command", 10));
                    break;
                case TermXtCompletionKind.Graphics:
                    foreach (var command in TermXtSyntax.GraphicsCommands)
                        items.Add(new CompletionItem(command.Key, command.Key, "graphics", command.Value.Usage, 0));
                    break;
                case TermXtCompletionKind.GraphicsColor:
                    foreach (var color in TermXtSyntax.GraphicsColors)
                        items.Add(new CompletionItem(color.Key, color.Key, "color", color.Value, 0));
                    break;
                case TermXtCompletionKind.Command:
                    foreach (string command in _termXtCommandNames)
                        items.Add(new CompletionItem(command, command, "command", "xTerminal command: " + command, 0));
                    break;
                case TermXtCompletionKind.Expression:
                    foreach (string function in s_functionKeywords)
                        if (function != "lines") AddTermXtWordCompletion(items, function, "function");
                    break;
                case TermXtCompletionKind.EachIn:
                    AddTermXtWordCompletion(items, "in", "keyword");
                    break;
                case TermXtCompletionKind.EachSource:
                    AddTermXtWordCompletion(items, "lines:", "source");
                    break;
                case TermXtCompletionKind.Condition:
                    foreach (string word in new[] { "not", "contains", "startswith", "endswith", "&&", "||", "true", "false" })
                        AddTermXtWordCompletion(items, word, "operator");
                    break;
                case TermXtCompletionKind.Function:
                    foreach (string name in CollectTermXtFunctionNames())
                        items.Add(new CompletionItem(name, name.IndexOfAny(new[] { ' ', '\t' }) >= 0 ? "\"" + name + "\"" : name,
                            "function", "call " + name + " [arguments]", 0));
                    break;
                case TermXtCompletionKind.Variable:
                case TermXtCompletionKind.LinesVariable:
                    foreach (var variable in s_termXtBuiltinVariables)
                    {
                        labels.Add(variable.Key);
                        items.Add(new CompletionItem(variable.Key, variable.Key, "variable", variable.Value, 10));
                    }
                    for (int i = 1; i <= 9; i++)
                    {
                        string name = i.ToString(CultureInfo.InvariantCulture);
                        labels.Add(name);
                        items.Add(new CompletionItem(name, name, "variable", "argument " + name, 20));
                    }
                    foreach (var variable in CollectTermXtDeclaredVariables())
                    {
                        if (labels.Add(variable.Key))
                            items.Add(new CompletionItem(variable.Key, variable.Key, "variable", variable.Value, 0));
                    }
                    break;
            }
            return items;
        }

        private static void AddTermXtWordCompletion(List<CompletionItem> items, string word, string kind)
        {
            items.Add(new CompletionItem(word, word, kind, s_termXtCompletionDetails[word], 0));
        }

        private static bool IsGraphicsColorArgument(string beforePrefix)
        {
            string[] args = TermXtSyntax.ParseArguments(beforePrefix);
            return args[0].ToLowerInvariant() switch
            {
                "clear" or "polygon" => args.Length == 1,
                "circle" or "text" => args.Length == 4,
                "line" => args.Length == 5,
                "rect" => args.Length is 5 or 6,
                "label" => args.Length == 7,
                "button" => args.Length == 8,
                _ => false
            };
        }

        private static int GraphicsHandlerStart(string line, int position)
        {
            try
            {
                int index = TermXtSyntax.GraphicsHandlerIndex(TermXtSyntax.ReadArgument(line, ref position));
                if (index < 0) return -1;
                for (int i = 1; i < index; i++)
                {
                    if (position == line.Length) return -1;
                    TermXtSyntax.ReadArgument(line, ref position);
                }
                if (position == line.Length) return -1;
                while (position < line.Length && char.IsWhiteSpace(line[position])) position++;
                return position;
            }
            catch (FormatException) { return -1; } // A quoted caption is still being typed.
        }

        private static bool IsTermXtCompletionPart(char c, TermXtCompletionKind kind)
        {
            if (kind == TermXtCompletionKind.Command && c == '|') return false;
            return kind == TermXtCompletionKind.Function || kind == TermXtCompletionKind.Command
                ? !char.IsWhiteSpace(c) && c != '"' && c != '{' && c != '}'
                : IsTermXtVariablePart(c);
        }

        private static bool TryGetTermXtCommandPrefix(string line, int start, int cursor, out int startColumn, out string prefix)
        {
            bool quoted = false;
            for (int i = start; i < cursor; i++)
            {
                if (line[i] == '"') quoted = !quoted;
                if (!quoted && line[i] == '|' && (i == 0 || line[i - 1] != '|') &&
                    (i + 1 >= line.Length || line[i + 1] != '|')) start = i + 1;
            }
            while (start < cursor && char.IsWhiteSpace(line[start])) start++;
            startColumn = start;
            prefix = line.Substring(start, cursor - start);
            foreach (char c in prefix)
                if (!IsTermXtCompletionPart(c, TermXtCompletionKind.Command)) return false;
            return !quoted;
        }

        private Dictionary<string, string> CollectTermXtDeclaredVariables()
        {
            var variables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _lines.Count; i++)
            {
                string line = _lines[i].Trim();
                string command = FirstWord(line).ToLowerInvariant();
                string name = string.Empty;
                if (command == "set" || command == "input" || command == "read" || command == "capture")
                {
                    int equals = line.IndexOf('=');
                    if (equals > command.Length) name = line.Substring(command.Length, equals - command.Length).Trim();
                }
                else if (command == "each") name = SecondWord(line);
                if (IsTermXtVariableName(name) && !variables.ContainsKey(name))
                    variables.Add(name, command + " - line " + (i + 1));
            }
            return variables;
        }

        private static bool IsTermXtVariableName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            foreach (char c in name)
                if (!IsTermXtVariablePart(c)) return false;
            return true;
        }

        private static bool IsTermXtVariablePart(char c)
        {
            UnicodeCategory category = char.GetUnicodeCategory(c);
            return char.IsLetterOrDigit(c) || category == UnicodeCategory.NonSpacingMark ||
                category == UnicodeCategory.ConnectorPunctuation;
        }
    }
}
