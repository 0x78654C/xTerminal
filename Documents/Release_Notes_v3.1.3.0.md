# xTerminal v3.1.3.0

xTerminal 3.1.3.0 reduces typing lag, improves alias validation, and makes the Windows installer easier to read on high-DPI displays.

## Command-line editing

- The prompt updates in one pass when you recall a command or cycle through **Tab** suggestions. **Home** and **End** jump directly to the start or end of the command.
- The cursor stays where you're editing when a long command wraps, the terminal scrolls, or xTerminal removes quotes around a valid file path.
- Press **Enter** anywhere in a wrapped command and the output starts below its last line.

## Aliases

- xTerminal creates `alias.json` automatically if it's missing. After `alias -clear`, you can add an alias at the next prompt.
- `alias -list` skips blank entries and tells you when no aliases are defined.
- `alias -add` and `alias -update` reject commands that contain an existing alias name as a separate word, even if the capitalization differs. A rejected update leaves the original alias unchanged.
- Duplicate names, invalid name lengths, and missing `*` separators now appear as warnings.

If `lz` already runs `ls -s`, use `ls -s` directly when creating a second alias.

```text
alias -add sizes * ls -s
alias -update sizes * ls -ct
```

## Windows installer

The installer now follows Windows display scaling. Long installation and profile paths wrap across two lines or use `%LOCALAPPDATA%` to fit. Setup also explains when you can choose desktop and Start menu shortcuts.

[Full changelog since v3.1.2.0](https://github.com/0x78654C/xTerminal/compare/v3.1.2.0...96aa63dce8e5fe2190ae53f8890fce06622bec06)
