/*
 
 The MIT License (MIT)

Copyright (c) 2017 Toni Solarin-Sodara

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
Credits to : https://github.com/tonerdo/readline

Modified by: x_coding

 */


using Core.Abstractions;
using Core.Commands;
using Core.SystemTools;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Text;
using System.Text.RegularExpressions;
using Json = Core.SystemTools.JsonManage;
using AliasC = Core.SystemTools.AliasC;

namespace Core
{
    [SupportedOSPlatform("windows")]
    public class KeyHandler
    {
        private int _cursorPos;
        private int _inputStartColumn;
        private StringBuilder _text;
        private List<string> _history;
        private int _historyIndex;
        private ConsoleKeyInfo _keyInfo;
        private Dictionary<string, Action> _keyActions;
        private string[] _completions;
        private int _completionStart;
        private int _completionsIndex;
        private IConsole Console2;
        private static readonly Regex s_quotedPathRegex = new Regex(@"""([^""]+)""", RegexOptions.Compiled);
        private bool IsStartOfLine() => _cursorPos == 0;

        private bool IsEndOfLine() => _cursorPos == _text.Length;
        private bool IsInAutoCompleteMode() => _completions != null;

        private void OffsetConsoleCursor(int fromIndex, int cells)
        {
            if (cells == 0)
                return;

            var (left, top) = Console2.GetCursorPosition();
            int width = Console2.BufferWidth;
            // Some Windows consoles leave a completed row pending until the next write.
            if (left == width - 1 && (_inputStartColumn + fromIndex) % width == 0)
            {
                Console2.Write(Environment.NewLine);
                (left, top) = Console2.GetCursorPosition();
            }
            _inputStartColumn = (left - fromIndex % width + width) % width;
            int position = top * width + left + cells;
            Console2.SetCursorPosition(position % width, position / width);
        }

        private void MoveCursorTo(int index)
        {
            OffsetConsoleCursor(_cursorPos, index - _cursorPos);
            _cursorPos = index;
        }

        private void MoveCursorLeft() => MoveCursorTo(Math.Max(0, _cursorPos - 1));
        private void MoveCursorHome() => MoveCursorTo(0);
        private void MoveCursorRight() => MoveCursorTo(Math.Min(_text.Length, _cursorPos + 1));
        public void MoveCursorEnd() => MoveCursorTo(_text.Length);

        private string BuildKeyInput()
        {
            return (_keyInfo.Modifiers != ConsoleModifiers.Control && _keyInfo.Modifiers != ConsoleModifiers.Shift) ?
                _keyInfo.Key.ToString() : _keyInfo.Modifiers.ToString() + _keyInfo.Key.ToString();
        }

        private void NullVoid() { }
        private void ClearLine() => WriteNewString(string.Empty);
        private void WriteNewString(string str) => ReplaceText(0, _text.Length, str);

        private string ReplaceText(int start, int count, string value)
        {
            MoveCursorTo(start);
            _text.Remove(start, count);
            if (start == _text.Length)
                _text.Append(value);
            else
                _text.Insert(start, value);

            _cursorPos = start + value.Length;
            int tailLength = _text.Length - _cursorPos;
            string changedText = tailLength == 0 ? value : _text.ToString(start, value.Length + tailLength);
            int blanks = Math.Max(0, count - value.Length);
            Console2.Write(blanks == 0 ? changedText : changedText.PadRight(changedText.Length + blanks));

            // Wrapping at the bottom may have scrolled the line during the write.
            OffsetConsoleCursor(_text.Length + blanks, -tailLength - blanks);
            return changedText;
        }

        private void TrimDroppedPathQuotes(int editIndex)
        {
            foreach (Match match in s_quotedPathRegex.Matches(_text.ToString()))
            {
                if (match.Index > editIndex)
                    return;
                if (editIndex >= match.Index + match.Length)
                    continue;

                string contents = match.Groups[1].Value;
                string path = contents.Trim();
                if (IsExistingWindowsPath(path))
                {
                    int pathStart = match.Groups[1].Index + contents.Length - contents.TrimStart().Length;
                    int caret = match.Index + Math.Clamp(_cursorPos - pathStart, 0, path.Length);
                    ReplaceText(match.Index, match.Length, path);
                    MoveCursorTo(caret);
                }
                return;
            }
        }

        private static bool IsExistingWindowsPath(string path)
        {
            if (!LooksLikeWindowsPath(path))
                return false;

            try
            {
                return File.Exists(path) || Directory.Exists(path);
            }
            catch
            {
                return false;
            }
        }

        private static bool LooksLikeWindowsPath(string path)
        {
            if (path.Length < 3)
                return false;

            return char.IsLetter(path[0]) && path[1] == ':' && (path[2] == '\\' || path[2] == '/') ||
                path.StartsWith(@"\\") ||
                path.StartsWith("//");
        }

        private void Backspace()
        {
            if (!IsStartOfLine())
                ReplaceText(_cursorPos - 1, 1, string.Empty);
        }

        private void Delete()
        {
            if (!IsEndOfLine())
                ReplaceText(_cursorPos, 1, string.Empty);
        }

        private void TransposeChars()
        {
            // local helper functions
            bool almostEndOfLine() => (_text.Length - _cursorPos) == 1;
            int incrementIf(Func<bool> expression, int index) => expression() ? index + 1 : index;
            int decrementIf(Func<bool> expression, int index) => expression() ? index - 1 : index;

            if (IsStartOfLine()) { return; }

            var firstIdx = decrementIf(IsEndOfLine, _cursorPos - 1);
            var secondIdx = decrementIf(IsEndOfLine, _cursorPos);

            var secondChar = _text[secondIdx];
            _text[secondIdx] = _text[firstIdx];
            _text[firstIdx] = secondChar;

            var left = incrementIf(almostEndOfLine, Console2.CursorLeft);
            var cursorPosition = incrementIf(almostEndOfLine, _cursorPos);

            WriteNewString(_text.ToString());

            Console2.SetCursorPosition(left, Console2.CursorTop);
            _cursorPos = cursorPosition;

            MoveCursorRight();
        }

        private void StartAutoComplete()
        {
            _completionsIndex = 0;
            ReplaceText(_completionStart, _cursorPos - _completionStart, _completions[_completionsIndex]);
        }

        private void NextAutoComplete()
        {
            _completionsIndex++;

            if (_completionsIndex == _completions.Length)
                _completionsIndex = 0;

            ReplaceText(_completionStart, _cursorPos - _completionStart, _completions[_completionsIndex]);
        }

        private void PreviousAutoComplete()
        {
            _completionsIndex--;

            if (_completionsIndex == -1)
                _completionsIndex = _completions.Length - 1;

            ReplaceText(_completionStart, _cursorPos - _completionStart, _completions[_completionsIndex]);
        }

        private void PrevHistory()
        {
            if (_historyIndex > 0)
            {
                _historyIndex--;
                WriteNewString(_history[_historyIndex]);
            }
        }

        private void NextHistory()
        {
            if (_historyIndex < _history.Count)
            {
                _historyIndex++;
                if (_historyIndex == _history.Count)
                    ClearLine();
                else
                    WriteNewString(_history[_historyIndex]);
            }
        }

        private void ResetAutoComplete()
        {
            _completions = null;
            _completionsIndex = 0;
        }

        public string Text
        {
            get
            {
                return _text.ToString();
            }
        }

        /// <summary>
        /// Get the alias commands from alias file.
        /// </summary>
        /// <param name="aliasFile"></param>
        /// <returns></returns>
        private static List<string> AliasCommands(string aliasFile)
        {
            var listCommands = new List<string>();
            if (!File.Exists(aliasFile))
                return listCommands;

            var data = Json.ReadJsonFromFile<AliasC[]>(aliasFile);
            foreach (var line in data)
                listCommands.Add(line.CommandName.Trim());
            return listCommands;
        }


        public KeyHandler(IConsole console, List<string> history, IAutoCompleteHandler autoCompleteHandler)
        {
            Console2 = console;
            _inputStartColumn = console.CursorLeft;

            _history = history ?? new List<string>();
            _historyIndex = _history.Count;
            _text = new StringBuilder();
            _keyActions = new Dictionary<string, Action>();

            _keyActions["LeftArrow"] = MoveCursorLeft;
            _keyActions["Home"] = MoveCursorHome;
            _keyActions["End"] = MoveCursorEnd;
            _keyActions["RightArrow"] = MoveCursorRight;
            _keyActions["ControlX"] = MoveCursorEnd;
            _keyActions["Backspace"] = Backspace;
            _keyActions["Delete"] = Delete;
            _keyActions["UpArrow"] = PrevHistory;
            _keyActions["DownArrow"] = NextHistory;
            _keyActions["Escape"] = NullVoid;
            _keyActions["Insert"] = NullVoid;
            _keyActions["Tab"] = () =>
            {
                if (IsInAutoCompleteMode())
                {
                    NextAutoComplete();
                    return;
                }

                // Keep the original matches while Tab cycles, replacing only the last argument.
                var input = _text.ToString();
                var lastParam = input.Substring(input.LastIndexOf(' ') + 1);
                var parameters = AutoSuggestionCommands.CommandSuggestion(input, lastParam);
                if (parameters.Length > 0)
                {
                    GlobalVariables.tabPressCount = 0;
                    MoveCursorEnd();
                    _completionStart = input.Length - lastParam.Length;
                    _completions = parameters;
                    StartAutoComplete();
                    return;
                }

                if (lastParam.StartsWith("-", StringComparison.Ordinal))
                {
                    GlobalVariables.tabPressCount = 0;
                    return;
                }

                // Autosuggestion for directories and files.
                GlobalVariables.tabPressCount++;
                if (GlobalVariables.tabPressCount == 2)
                {
                    MoveCursorEnd();
                    var outCompletion = "";
                    var currentDirectory = File.ReadAllText(GlobalVariables.currentDirectory);
                    var candidate = _text.ToString();
                    candidate = candidate.Trim('\t');
                    candidate = candidate.Trim('\b');
                    candidate = candidate.Trim('\0');
                    candidate = candidate.Trim('\r');
                    candidate = candidate.Trim('\n');
                    candidate = candidate.Trim('\u0018');
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "cd", currentDirectory, GlobalVariables.TypeSuggestions.Directory, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "odir", currentDirectory, GlobalVariables.TypeSuggestions.Directory, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "ls", currentDirectory, GlobalVariables.TypeSuggestions.All, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "hex", currentDirectory, GlobalVariables.TypeSuggestions.File, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "./", currentDirectory, GlobalVariables.TypeSuggestions.File, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "ccs", currentDirectory, GlobalVariables.TypeSuggestions.File, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "fcopy", currentDirectory, GlobalVariables.TypeSuggestions.File, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "mv", currentDirectory, GlobalVariables.TypeSuggestions.All, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "fmove", currentDirectory, GlobalVariables.TypeSuggestions.File, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "del", currentDirectory, GlobalVariables.TypeSuggestions.All, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "edit", currentDirectory, GlobalVariables.TypeSuggestions.File, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "cp", currentDirectory, GlobalVariables.TypeSuggestions.All, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "md5", currentDirectory, GlobalVariables.TypeSuggestions.File, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "sort", currentDirectory, GlobalVariables.TypeSuggestions.File, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "cat", currentDirectory, GlobalVariables.TypeSuggestions.File, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "grep", currentDirectory, GlobalVariables.TypeSuggestions.All, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "xcel", currentDirectory, GlobalVariables.TypeSuggestions.File, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "ln", currentDirectory, GlobalVariables.TypeSuggestions.All, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "exif", currentDirectory, GlobalVariables.TypeSuggestions.File, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "zip", currentDirectory, GlobalVariables.TypeSuggestions.All, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "file", currentDirectory, GlobalVariables.TypeSuggestions.File, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "hash", currentDirectory, GlobalVariables.TypeSuggestions.File, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "fsmon", currentDirectory, GlobalVariables.TypeSuggestions.Directory, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "xt", currentDirectory, GlobalVariables.TypeSuggestions.File, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "xte", currentDirectory, GlobalVariables.TypeSuggestions.File, ref outCompletion);
                    AutoSuggestionCommands.FileDirSuggestion(candidate, "snap", currentDirectory, GlobalVariables.TypeSuggestions.Directory, ref outCompletion);
                    var aliasCommands = AliasCommands(GlobalVariables.aliasFile);

                    // Aliases use the same path parsing as built-in commands.
                    foreach (var aliasCommand in aliasCommands)
                    {
                        AutoSuggestionCommands.FileDirSuggestion(candidate, aliasCommand, currentDirectory,
                            GlobalVariables.TypeSuggestions.All, ref outCompletion);
                    }

                    if (!string.IsNullOrEmpty(outCompletion))
                        WriteNewString(outCompletion);

                    GlobalVariables.tabPressCount = 0;
                }

                //_keyActions["ControlA"] = MoveCursorHome;
                //_keyActions["ControlB"] = MoveCursorLeft;
                //_keyActions["Escape"] = ClearLine;
                //_keyActions["ControlP"] = PrevHistory;
                //_keyActions["ControlD"] = Delete;
                //_keyActions["ControlH"] = Backspace;
                //_keyActions["ControlL"] = ClearLine;
                //_keyActions["ControlF"] = MoveCursorRight;
                //_keyActions["ControlE"] = MoveCursorEnd;
                //_keyActions["ControlN"] = NextHistory;
                //_keyActions["ControlU"] = () =>
                //{
                //    while (!IsStartOfLine())
                //        Backspace();
                //};
                //_keyActions["ControlK"] = () =>
                //{
                //    int pos = _cursorPos;
                //    MoveCursorEnd();
                //    while (_cursorPos > pos)
                //        Backspace();
                //};
                //_keyActions["ControlW"] = () =>
                //{
                //    while (!IsStartOfLine() && _text[_cursorPos - 1] != ' ')
                //        Backspace();
                //};
                //_keyActions["ControlT"] = TransposeChars;

                //if (IsInAutoCompleteMode())
                //{
                //    NextAutoComplete();
                //}
                //else
                //{
                //    if (autoCompleteHandler == null || !IsEndOfLine())
                //        return;

                //    string text = _text.ToString();

                //    _completionStart = text.LastIndexOfAny(autoCompleteHandler.Separators);
                //    _completionStart = _completionStart == -1 ? 0 : _completionStart + 1;

                //    _completions = autoCompleteHandler.GetSuggestions(text, _completionStart);
                //    _completions = _completions?.Length == 0 ? null : _completions;

                //    if (_completions == null)
                //        return;

                //    StartAutoComplete();
                //}
            };

            //_keyActions["ShiftTab"] = () =>
            //{
            //    if (IsInAutoCompleteMode())
            //    {
            //        PreviousAutoComplete();
            //    }
            //};
        }

        public void Handle(ConsoleKeyInfo keyInfo)
        {
            _keyInfo = keyInfo;

            // If in auto complete mode and Tab wasn't pressed
            if (IsInAutoCompleteMode() && _keyInfo.Key != ConsoleKey.Tab)
                ResetAutoComplete();

            Action action;
            _keyActions.TryGetValue(BuildKeyInput(), out action);
            if (action != null)
            {
                action.Invoke();
            }
            else
            {
                // Only write printable characters — ignore control chars that
                // would corrupt the text buffer and move the console cursor
                // into the prompt area.
                if (!char.IsControl(_keyInfo.KeyChar))
                {
                    int editIndex = _cursorPos;
                    string changedText = ReplaceText(editIndex, 0, _keyInfo.KeyChar.ToString());
                    if (changedText.Contains('"'))
                        TrimDroppedPathQuotes(editIndex);
                }
            }
        }
    }
}
