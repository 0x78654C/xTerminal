# TermXT scripting language user manual

Current version: **1.0.4**.

TermXT runs `.xt` scripts inside xTerminal. A script can use variables,
conditions, loops, functions, file operations and xTerminal commands.
This edition also shows how to draw a scene, build an interactive Windows
form and make 2D and 3D games with keyboard controls.

## Running and checking scripts

```text
xt script.xt
xt "scripts with spaces\report.xt" -p production 8080
xt -new script.xt
xt -edit script.xt
xt -check script.xt
xt -ver
xt -h
```

`-new` writes a template to the specified file, overwriting an existing file.
`-edit` opens the built-in editor; `xte script.xt` also opens it.
On each run, TermXT reads the script once, checks its structure and runs the
same copy. Use `-check` to validate the file without executing commands. It
reports failure through xTerminal's command error state. Structural checks
include unmatched blocks, invalid branch ordering, missing assignments, empty
variable names, duplicate functions and misplaced `break`, `continue` or
`return`. Each diagnostic uses `Line N: message`.
Any structural error prevents execution and produces a `Script not executed`
summary. These checks happen before the script runs, so a `try/catch` inside
the script cannot handle them.

Run only scripts you trust. A script can run xTerminal commands and write files
with your account's permissions. A successful check does not guarantee that
expressions, commands or file paths will succeed at runtime. The editor adds
live errors and warnings beyond the structural checks performed by `xt -check`.

### Editor suggestions

In `xte script.xt`, enter insert mode with `i` or `Insert`. IntelliSense suggests
TermXT keywords after two characters, built-in functions at the start of a `set`
value, condition operators, and declared functions after `call `. Terminal command
suggestions are available after `run`, in `capture` assignments and after pipes.
Typing `{` opens variable suggestions,
including inside quoted text. These include built-in variables and names declared
by `set`, `input`, `read`, `capture` and `each`. Variables are also suggested after
`lines:` in an `each` loop. Suggestions ignore case and comments.

Use **Ctrl+Space** to open suggestions manually, **Up/Down** to select an item,
and **Enter** or **Tab** to accept it. Variable completion supplies the closing
`}` or reuses an existing one. **Esc** closes the popup; press it again to return
to normal mode. The popup shows usage hints beside each suggestion.

## Editor diagnostics and line display

Open a script with `xte script.xt` or `xt -edit script.xt`. Errors and warnings
update as you edit, including unsaved changes. Save with `:w` before running
`xt -check script.xt` or `xt script.xt`, which read the file on disk.

The left gutter displays source line numbers. A red `!` marks a line with an
error; a yellow `?` marks a warning. If a line has both, the error marker takes
priority. Wrapped continuation rows show `+` rather than a new source line
number. Wrapping therefore does not change the line numbers in diagnostics.
The header shows counts such as `[E:1] [W:1]`.

Press **F2** for the complete diagnostic list. Entries identify severity,
source line and column, a diagnostic code when available, and a description.
For example, `L3:C8 XT1003` means line 3, column 8, diagnostic XT1003.
Both positions are 1-based. Use **Up/Down** to select, **PgUp/PgDn** or the
mouse wheel to scroll, and **Enter** to jump to the selected location.
**F2** or **Esc** closes the list. Fixed issues disappear from the markers,
counts and open list as the buffer updates.

In normal mode, type `:` followed by a command and press **Enter**:

| Command | Action |
| --- | --- |
| `:errors` | Show a summary of errors. |
| `:warnings` | Show a summary of warnings. |
| `:next-error` | Jump to the next error. |
| `:next-warning` | Jump to the next warning. |

### Errors and warnings

Structural errors use the shared block and statement checks. The editor also
reports these additional diagnostics:

| Code | Meaning |
| --- | --- |
| `XT1001` | Invalid condition syntax, such as an unclosed quote or parenthesis, or a missing operand. |
| `XT1002` | Invalid `each` syntax or a numeric range endpoint outside the 32-bit integer range. |
| `XT1003` | Missing function, unknown graphics handler or malformed arguments to `call`. |
| `XT1004` | A constant `loop` count is not a positive 32-bit integer. |
| `XT1005` | An invalid constant `eval`, `substr` or `replace` expression. |
| `XT1006` | Missing or malformed arguments to `write` or `append`. |
| `XT2001` | A referenced variable has no declaration in the script. |
| `XT2002` | Assignment to `DATE`, `TIME` or `CWD`; interpolation computes these values dynamically. |
| `XT2003` | Trailing arguments ignored by a keyword such as `end`, `try`, `catch` or `exit`. |
| `XT2004` | A constant `wait` value has no effect; use a positive integer number of milliseconds. |
| `XT2005` | A likely misspelled TermXT keyword. |

`XT1001` through `XT1006` are errors; `XT2001` through `XT2005` are advisory
warnings. The editor does not execute commands or resolve every runtime value.
Checks that need a constant value are deferred when that value contains a
variable placeholder. An undeclared-variable warning does not change the
runtime rule that unknown placeholders remain literal text. A likely keyword
typo is a warning because an ordinary line can be an external command.

### Reading a diagnostic

This intentionally incorrect script produces one warning and one error:

```text
set name = Ada
  print "{nmae}"
  call missing
```

The header shows `[E:1] [W:1]`. The F2 list includes:

```text
[WARNING] 1/2  L2:C10 XT2001: Variable 'nmae' has no declaration in this script.
[ERROR] 2/2  L3:C8 XT1003: Function 'missing' not found.
```

Change `{nmae}` to `{name}` and define the requested function or call an existing
one. Select an entry and press **Enter** to move directly to the affected text.

## Arguments and variables

Arguments after `-p` become `{1}`, `{2}`, and so on. Double quotes keep an argument
containing spaces together. `""` passes an empty argument, which still counts
toward `{argc}`. A quoted `-p` inside a path or argument is literal text. Spaces
and tabs can separate arguments and language keywords.

```text
# xt greet.xt -p "Ada Lovelace"
set name = reader
if {argc} >= 1
    set name = {1}
end
print "Hello {name}"
```

Use `{argc}` to test whether an argument was supplied. Missing variables stay
literal: an undefined `{1}` produces the text `{1}`. Comparing `{1}` with itself,
or with `null`, does not detect a missing argument. `null` is ordinary text.

```text
set name = Ada
set message = "Hello {name}"
print "{message}"
```

Variable names and language keywords are case-insensitive. Names consist of
word characters (letters, digits and underscores). Values are text; `set` creates
or replaces a variable. Variables other than positional arguments are shared
across function calls. Lines beginning with `#`, after optional indentation, are
comments. Blank lines are ignored. Comments occupy their own lines.

| Variable | Value |
| --- | --- |
| `{1}`, `{2}`, ... | Arguments of the current script or function call. |
| `{argc}` | Number of arguments in the current script or function call. |
| `{DATE}` | Current date, `yyyy-MM-dd`. |
| `{TIME}` | Current time, `HH:mm:ss`. |
| `{USER}` | Current account name. |
| `{PC}` | Computer name. |
| `{CWD}` | Current xTerminal working directory. |
| `{i}` | Current loop iteration, starting at 1. Nested loops restore the outer counter. |
| `{result}` | Most recent return value; cleared when entering a function call. |
| `{error}` | `true` following a failed operation and on entry to `catch`; `false` after a successful command or file operation, or a successfully handled `try/catch`. |
| `{error_message}` | Most recent runtime error, including `[line N]`; available inside `catch` and after a reported error that allows execution to continue. |

`DATE`, `TIME` and `CWD` are evaluated when used. Interpolation is a single pass:
placeholder-shaped text inside a substituted value is not expanded again.

## Text and arithmetic

```text
set total = eval (10 + 2) * 3
set remainder = eval 10 % 3
set loud = upper hello world
set quiet = lower HELLO WORLD
set size = len "hello world"
set clean = trim "  hello  "
set part = substr "hello world" 6 5
set changed = replace "hello world" "world" "TermXT"
print "{total}: {changed}"
```

`eval` supports numbers, decimal points, `+`, `-`, `*`, `/`, `%` and parentheses.
Results use a decimal point regardless of the Windows number format. Invalid
expressions and non-finite results, including division by zero, report an error
and enter an enclosing `catch`. Outside a `try`, failed arithmetic reports the
error and supplies `0`; inspect `{error}` before using that value.

`substr` uses a zero-based start and a nonnegative length. Negative starts are
clamped to zero, lengths are clamped to the remaining text, and a start beyond
the text returns an empty string. Negative lengths report an error.
`replace` matches text without regard to case. Quote text arguments that contain
spaces; use `""` for an empty replacement.

`print` adds a newline. It recognizes `\n`, `\t` and `\\` escape sequences, including
those stored in variables. Absolute Windows drive paths and UNC paths are
preserved by its path handling.

## Conditions

```text
if {count}>=2&&{count}<5
    print "Between two and four"
elif {count} == 5
    print "Exactly five"
else
    print "Outside the range"
end

if not {error} && ({mode} == quick || {mode} == full)
    print "Ready"
end

if "ready||waiting" contains "||"
    print "The operator is part of the text"
end
```

| Operator | Meaning |
| --- | --- |
| `==`, `!=` | Case-insensitive text equality or inequality. |
| `>`, `<`, `>=`, `<=` | Numeric comparison when both values parse as numbers; otherwise case-insensitive text ordering. |
| `contains` | Left text includes right text. |
| `startswith`, `endswith` | Left text has the specified prefix or suffix. |
| `not` | Negates the following comparison or grouped condition. |
| `&&`, `||` | Logical AND and OR, with short-circuit evaluation. |

Precedence is parentheses, comparisons/`not`, `&&`, then `||`. For example,
`not false && false` is false; use `not (false && false)` to negate the whole
expression. Symbolic operators can touch their operands; word operators such as
`contains` require whitespace around them. Conditions can be nested up to the
interpreter's evaluation depth limit of 128.

Operators and parentheses inside double-quoted text are literal. Substituted
variable values are treated as data, even if they contain operators, quotes or
newlines. Undefined placeholders retain their literal value. For a truthy test,
empty text, `0` and `false` are false; other text is true. Equality is textual,
so `1` and `1.0` are different for `==`. Write an empty comparison operand as `""`.

Each `if` allows multiple `elif` branches, followed by at most one `else`.
Neither `elif` nor another `else` can follow `else`.

## Loops

```text
loop 3
    print "Iteration {i}"
end

set remaining = 3
while {remaining} > 0
    print "{remaining}"
    set remaining = eval {remaining} - 1
end

set colors = red,green,blue
each color in {colors}
    print "{i}: {color}"
end

each n in 3..1
    print "{n}"
end

read report = "report.txt"
each line in lines:report
    print "{line}"
end
```

TermXT has no indexed arrays. Here, `each` splits the string `colors` at every
comma, even inside quotes. It trims whitespace, skips empty items and puts each
value in `{color}`. For items containing commas, use `lines:report` or
`lines:{report}` to read one trimmed, nonempty line at a time.

`loop` takes a positive integer. Numeric ranges include both endpoints and run
in either direction without wrapping at the signed 32-bit limits. The counter
`{i}` starts at 1. Nested loops restore the outer counter even after an error.

`break` exits the innermost loop. `continue` skips to its next iteration.
Neither can affect a caller's loop. `return` exits the function, even inside
a loop. `wait 1000` pauses for a second. `exit` stops the entire script.

## Functions

```text
func greet
    return Hello {1}
end

set person = "Ada Lovelace"
call greet {person}
print "{result}"
```

You can call a function before its definition. Names are case-insensitive
and must be unique. `call` parses arguments before substitution, so `{person}`
stays one argument even with spaces or quotes. Quote literal multiword arguments.

Each call has its own arguments and `{argc}`. TermXT restores all caller arguments
on return or failure. Other variables are shared. `return value` ends the call
and stores text in `{result}`. Bare `return` stores empty text. Calls can nest
128 levels deep.

## Commands, pipes and errors

```text
run time
capture files = ls
capture selected = ls | cat -s exe
print "{selected}"

try
    read settings = "settings.txt"
    print "Loaded settings"
catch
    print "Could not load settings: {error_message}"
end
print "Continuing"
```

Ordinary xTerminal commands can also be written without `run`. `capture` stores
standard output, trimming its surrounding whitespace. TermXT splits the command
at single `|` characters outside quotes before substituting variables. Quoted
pipes, `||` and pipes inside variable values stay in the same stage. Write each
pipeline separator directly in the script. If any stage is empty after
substitution, TermXT rejects the pipeline before running the first command.
Commands still parse their own arguments, so use trusted values for command
names and shell input.

### Handling failures

Inside `try`, the first failed script operation, command failure flag or thrown
exception stops that block and enters `catch`. Later pipeline stages also stop
after a failure. `{error}` is `true` on entry to the handler and
`{error_message}` describes the failure, including its source line in the form
`[line 7] message`.
If the handler succeeds, execution continues after `end` with `{error}` set to
`false`. A handler failure propagates to an enclosing handler and identifies
the new failing line inside `catch`. A `try` without a `catch` propagates a
failure to an enclosing handler. If no handler exists, it reports the error
once, skips the remaining try body and continues after `end` with the error
state set.

Starting a `try` clears the previous error state. Successful commands and file
operations clear it as well. Simple statements such as `print` do not clear a
previous failure. A successful handler resets `{error}` at its end, but does
not necessarily clear `{error_message}`: a handler that only prints the message
leaves it available. A successful command or file operation, or a new `try`,
clears the message. Save it to another variable before those operations if needed.

Outside `try`, reported script errors set `{error}` and the xTerminal command
error flag and may allow the next statement to run. For example, failed `eval`
reports an error and supplies `0`. Unhandled exceptions, such as a failed file
write or malformed runtime condition, stop execution. Use `try/catch` when
later statements must be skipped after either kind of failure.

### Runtime line numbers

Runtime errors include `[line N]` in the console message and in
`{error_message}`. Numbers refer to the 1-based source line in the `.xt` file,
including blank lines and comments. They identify the failing statement inside
a function or nested block, even after control returns to a caller. A failing
`elif` or a repeated `while` condition points to that condition's own line.
The runtime prefix is `[line N]`; structural checks use `Line N:` and the editor
uses locations such as `L3:C8`.

When a command signals failure, `run`, bare commands and `capture` report
`[line N] Command failed: command text` with placeholders intact. The command's
own output or exceptions can still show values. A failed pipeline reports its
source line and skips later stages.

### Tracing a failure through a handler

Save this example exactly as shown. The blank second line counts.

```text
# Error location demo

try
    call missing
    print "This line is skipped"
catch
    print "Caught: {error_message}"
end
print "After catch: {error}"
```

With no function named `missing`, the script prints three lines.

```text
  [line 4] Function 'missing' not found.
Caught: [line 4] Function 'missing' not found.
After catch: false
```

The first line is the interpreter's report. The second is explicitly printed
by the handler, so seeing the same location there is expected. Propagating an
already reported failure through a `try` without `catch` does not add another
automatic report. The editor also flags this deliberate missing call as XT1003.

## Input and files

```text
input name = "Your name"
write "output report.txt" "Hello {name}"
append "output report.txt" "Generated on {DATE} at {TIME}"
read report = "output report.txt"
print "{report}"
```

Paths are relative to xTerminal's current working directory, unless absolute.
Use double quotes for paths with spaces. `read` loads the whole file. `write`
overwrites or creates a file; `append` adds to it or creates it. Both add a newline
after the supplied text. `write "empty line.txt" ""` writes one empty line. Parent
directories must already exist. File-write text supports interpolation and
escape sequences in the script literal; substituted file contents are preserved.

## Native graphics

Use `gfx window` to prepare a canvas. Draw on it and use `gfx show` to open a
resizable window. The script resumes when you close the window or press **Esc**.

```text
gfx window 880 480 "Color choices"
gfx rect 0 0 880 480 midnightblue #323B62
gfx circle 252 242 86 #26FFE3A5
gfx circle 628 242 86 green
gfx show
```

Run `xt -colors` or pick a name in the editor with **Tab**. Mix case-insensitive
names like `green` (`#008000`) with `#RRGGBB` or `#AARRGGBB`. Alpha ranges
from `00` (transparent) to `FF` (opaque). Count whole pixels right and down from
the top left. Brackets mark optional arguments.

| Command | Arguments and effect |
| --- | --- |
| `gfx window` | `width height "title"` creates a black canvas, replacing the previous drawing and controls. Each dimension can be 1 to 4096 pixels. |
| `gfx clear` | `color` fills the canvas and keeps its controls. |
| `gfx rect` | `x y width height color [bottomColor]` fills a rectangle. A second color adds a vertical gradient. |
| `gfx circle` | `x y radius color` draws a filled circle centered at `x y`. |
| `gfx line` | `x1 y1 x2 y2 color [thickness]` draws a line. Default width is 1. |
| `gfx polygon` | `color x1 y1 x2 y2 x3 y3 ...` fills a shape with three or more points. |
| `gfx text` | `x y size color "text"` draws text with the given font size in pixels. |
| `gfx save` | `"scene.png"` saves the drawing without the window or controls. It replaces an existing PNG. Relative paths use the current directory. |

Run [sunset.xt](TermXT_Examples/sunset.xt) with `xt Documents\TermXT_Examples\sunset.xt`. Add `-p sunset.png` to save it without a window.

![A sailboat at sunset drawn by the TermXT example](../media/termxt-sunset.png)

## Buttons, text boxes and labels

Run [greeting_card.xt](TermXT_Examples/greeting_card.xt) from the repository root.

```text
xt Documents\TermXT_Examples\greeting_card.xt
```

Type a name and press **Enter** or click **Update card**. **Clear** resets the
greeting and returns focus to the text box. **Close** or **Esc** dismisses the window.

![The greeting card window after entering Ada and clicking Update card](../media/termxt-greeting-card.png)

### Build a small form

Save this example as `hello.xt` and run `xt hello.xt`. Each control has a unique,
case-insensitive ID followed by its position and size in pixels.

```text
gfx window 400 210 "Say hello"
gfx clear #14334A
gfx label prompt 24 16 352 26 "Your name"
gfx textbox name 24 48 352 30
gfx button greet 24 94 166 38 "Say hello" sayHello
gfx button reset 210 94 166 38 "Clear" clearForm
gfx label reply 24 148 352 38 "Ready" #FFDA93 20
gfx show

func sayHello
    gfx get name
    gfx set reply "Hello, {result}!"
end

func clearForm
    gfx set name ""
    gfx set reply "Ready"
    gfx focus name
end
```

Clicking a button calls its named function with the button ID in `{1}`.
`gfx get name` copies the current text into `{result}`. Use it before another
function call or `gfx get` replaces it. The window stays open between clicks.

## Control reference

Declare the controls after `gfx window` and before `gfx show`. The drawing and
controls resize together. A label displays text, a text box accepts a single
line of input, and a button calls a TermXT function.

```text
gfx label id x y width height "text" [color] [size]
gfx textbox id x y width height ["initial text"]
gfx button id x y width height "caption" function [color]
```

Labels default to white text at 16 pixels. A button's optional color sets its
opaque background. Give each control its own ID, even when two buttons call
the same function. The function can appear after `gfx show`.

| Statement | Effect |
| --- | --- |
| `gfx get id` | Read a label, text box or button caption into `{result}`. |
| `gfx set id "text"` | Update the control immediately. Use `""` to clear its text. |
| `gfx focus id` | Move keyboard focus to a visible text box or button. |
| `gfx show` | Display the form and handle clicks until it closes. Text values remain available after the window closes. |
| `gfx close` | Close the displayed window from a handler. The script continues after `gfx show` once the function returns. |

### Keyboard and button handlers

Use **Tab** to move through text boxes and buttons in declaration order. In a
text box, **Enter** activates the first button. **Esc** closes the form.
Keep button functions short because the window waits for each function to return.

To share one handler between buttons, compare `{1}` with the button ID. In the
previous example, replace the two button declarations with these lines.

```text
gfx button greet 24 94 166 38 "Say hello" handleClick
gfx button done 210 94 166 38 "Close" handleClick
```

Replace the two functions with this one.

```text
func handleClick
    if {1} == done
        gfx close
        return
    end
    gfx get name
    gfx set reply "Hello, {result}!"
end
```

Use `xt -check hello.xt` to check the syntax without opening the window.
Unknown control IDs and duplicate declarations produce runtime errors.
An unhandled exception in a graphics handler closes the window. A `try/catch`
around `gfx show` can report the original failing line.

## A 2D game with keys and a timer

Run [star_drift.xt](TermXT_Examples/star_drift.xt) from the repository root.

```text
xt Documents\TermXT_Examples\star_drift.xt
```

Press **Space** to start. Steer with **Left/Right** or **A/D** to collect ten gold
crystals. Each catch speeds up the next wave. Hitting a red mine costs one of
three shields. **Space** also pauses, resumes or replays the game. **Esc** exits.

![Star Drift at the start of a flight](../media/termxt-star-drift.png)

### How the game runs

The script registers two functions before `gfx show`. The window runs one
function at a time and displays the drawing when the function returns.

```text
gfx key steer
gfx timer 32 advance
```

| Statement | What happens while the window is open |
| --- | --- |
| `gfx key function` | A key press calls the function with the key name in `{1}`, such as `Left`, `D` or `Space`. Holding a key can repeat it. **Esc** always closes the window. |
| `gfx timer ms function` | A positive interval in milliseconds requests repeated calls with no arguments. The actual timing depends on the system and how long each call takes. |

`steer` moves the ship by one lane. `advance` moves the objects down, checks
which lane the ship occupies and updates the score or shields. Both call `draw`
to repaint the scene. When paused, `advance` returns immediately.

Keep handlers short. A `wait` inside a handler also delays input and drawing.
The last registration of each kind wins. A new `gfx window` clears both.

## A 3D flight game

Run [sky_relay.xt](TermXT_Examples/sky_relay.xt) from the repository root.

```text
xt Documents\TermXT_Examples\sky_relay.xt
```

Press **Space** to launch. Tap the **arrow keys** or **WASD** to move left,
right, up or down. In the lower right, move the white dot into the gold ring.
The gate turns turquoise when the glider lines up. Hold that course until
you pass through. The first gate is straight ahead.

![Sky Relay approaching the first gate above the water](../media/termxt-sky-relay.png)

The course speeds up after gates three and six. Each miss costs one hull bar.
Reach the end with at least one bar left to win. **Space** pauses, resumes or
starts a new flight after the result. **Esc** closes the window.

### Change the course

In `reset`, change `set route = 569742831`. Each digit places a gate like a key
on a numeric keypad. The upper row is `789`, the middle is `456` and the lower
row is `123`. For a short practice flight, try `set route = 568`. Start in the
center, move right, then go up and left.

### Project a point onto the canvas

The camera follows the glider. The `project` function takes a horizontal
position, a height and a positive depth. It stores the screen coordinates
in `u` and `v`. The following calls use the starting camera position.

```text
call project 84 108 72
print "{u} {v}"
call project 84 108 144
print "{u} {v}"
```

The first point appears at `640 218`. Doubling the depth puts it at `560 218`,
half as far from the center line at `x = 480`. The game projects the corners
of each gate and tower, then connects them with `gfx polygon`.

## Examples and changes in 1.0.4

The [example directory](TermXT_Examples/) includes [language_features.xt](TermXT_Examples/language_features.xt),
[most_common.xt](TermXT_Examples/most_common.xt) for ranking repeated items,
[sunset.xt](TermXT_Examples/sunset.xt) for drawing and [greeting_card.xt](TermXT_Examples/greeting_card.xt)
for interactive controls.

```text
xt Documents\TermXT_Examples\language_features.xt -p "Ada Lovelace"
```

This local demo creates `TermXT demo output.txt` in the current directory and
demonstrates optional arguments, functions, compact/grouped conditions, quoted
paths and recovery from a deliberate arithmetic error.

### New in 1.0.4

The `gfx` commands create native windows, draw shapes and text, export PNGs
and connect buttons, keys and timers to functions. The editor suggests graphics
commands, named colors and handler functions as you type.

TermXT validates and runs the same in-memory copy of a script. Running a file
after `xt -check` always checks the current contents again.

Write pipeline separators directly in the script. TermXT determines the
stages before expanding variables and rejects an empty stage before any
command runs. For example, given an `app.log` file in the current directory,
this script finds lines containing `error` or `warning` and excludes debug lines.

```text
set pattern = error|warning
capture matches = grep -E {pattern} app.log | grep -v debug
print "{matches}"
```

The first `grep` receives `error|warning` as its pattern. The pipe after
`app.log` starts the second command. If a command signals failure, TermXT's
`Command failed` message keeps `{pattern}` in place of its value.

### Earlier changes in 1.0.3

Version 1.0.3 added `[line N]` to console errors and `{error_message}`. The
location follows the failure through functions, loops and nested handlers.
Save the message before a successful command or file operation clears it.

The editor added live diagnostics for unsaved changes, line markers and
suggestions for conditions and terminal commands. Press **F2** to inspect
errors and warnings. Save before using `xt -check` to check the file on disk.

### Earlier changes in 1.0.2

Version 1.0.2 added `{argc}`, grouped conditions and compact symbolic condition
operators. It fixed quoted logical text crashes, `not` precedence, repeated
condition interpolation, tab-separated keywords, quoted `-p` parsing, function
argument leakage, exception cleanup, stale return values at call entry, missed
`try/catch` failures, quoted file paths, nested iteration counters and integer
range overflow. Structural validation is shared with the editor. The countdown,
port checker and network audit examples now use `{argc}` for their defaults.

When updating older scripts, use `{argc}` for optional arguments, put empty
comparison operands in quotes, and use parentheses if `not` should negate a
compound condition. Function-call argument substitution now preserves each
variable value as one argument.
