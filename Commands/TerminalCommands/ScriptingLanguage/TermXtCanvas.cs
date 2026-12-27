using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.Versioning;
using System.Threading;
using Core;

namespace Commands.TerminalCommands.ScriptingLanguage;

/// <summary>One offscreen drawing surface per script. Only gfx show needs a desktop.</summary>
[SupportedOSPlatform("Windows")]
internal sealed class TermXtCanvas : IDisposable
{
    private Bitmap _image;
    private string _title;
    private readonly Dictionary<string, Widget> _widgets = new(StringComparer.OrdinalIgnoreCase);
    private TermXtWindow _window;
    private string _keyHandler;
    private string _timerHandler;
    private int _interval;

    internal sealed record Widget(string Kind, string Id, Rectangle Bounds, Color Color, int Size, string Handler)
    {
        public string Text { get; set; }
    }

    public void Dispose() => _image?.Dispose();

    public string Execute(string[] args, Func<string, string, bool> onEvent)
    {
        int Number(int index, int min = -65535, int max = 65535)
        {
            if (!int.TryParse(args[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                || value < min || value > max)
                throw new FormatException($"gfx {args[0]} argument {index} must be an integer from {min} to {max}.");
            return value;
        }

        if (_window != null && args[0] is "window" or "show" or "label" or "button" or "textbox" or "key" or "timer")
            throw new InvalidOperationException($"Use 'gfx {args[0]}' before opening the window.");

        if (args[0] == "window")
        {
            var next = new Bitmap(Number(1, 1, 4096), Number(2, 1, 4096), PixelFormat.Format32bppPArgb);
            _image?.Dispose();
            _image = next;
            _title = args[3];
            _widgets.Clear();
            _keyHandler = _timerHandler = null;
            using var background = Graphics.FromImage(_image);
            background.Clear(Color.Black);
            return null;
        }

        if (_image == null)
            throw new InvalidOperationException("Use 'gfx window' before 'gfx " + args[0] + "'.");

        switch (args[0])
        {
            case "key":
                _keyHandler = args[1];
                return null;
            case "timer":
                _interval = Number(1, 1, int.MaxValue);
                _timerHandler = args[2];
                return null;
            case "label":
            case "button":
            case "textbox":
            {
                if (string.IsNullOrWhiteSpace(args[1]))
                    throw new FormatException("A control ID cannot be empty.");
                var bounds = new Rectangle(Number(2), Number(3), Number(4, 1, 4096), Number(5, 1, 4096));
                bool button = args[0] == "button";
                int colorIndex = button ? 8 : 7;
                Color color = args.Length > colorIndex ? ParseColor(args[colorIndex])
                    : button ? Color.FromArgb(36, 86, 190) : Color.White;
                if (button && color.A != 255)
                    throw new FormatException("A button background must be opaque.");
                int size = args[0] == "label" && args.Length == 9 ? Number(8, 1, 512) : 16;
                var widget = new Widget(args[0], args[1], bounds, color, size, button ? args[7] : null)
                    { Text = args.Length > 6 ? args[6] : "" };
                if (!_widgets.TryAdd(widget.Id, widget))
                    throw new FormatException($"Control '{widget.Id}' already exists.");
                return null;
            }
            case "get":
            case "set":
            case "focus":
                if (!_widgets.TryGetValue(args[1], out Widget target))
                    throw new InvalidOperationException($"Control '{args[1]}' not found.");
                if (args[0] == "get") return target.Text;
                if (args[0] == "set")
                {
                    target.Text = args[2];
                    if (_window != null) _window.Controls[target.Id].Text = target.Text;
                }
                else
                {
                    if (_window == null || target.Kind == "label")
                        throw new InvalidOperationException("gfx focus requires a visible text box or button.");
                    _window.Controls[target.Id].Focus();
                }
                return null;
            case "close":
                if (_window == null) throw new InvalidOperationException("No graphics window is open.");
                _window.Close();
                return null;
            case "show":
                ShowWindow(onEvent);
                return null;
            case "save":
                if (!string.Equals(Path.GetExtension(args[1]), ".png", StringComparison.OrdinalIgnoreCase))
                    throw new FormatException("gfx save requires a .png filename.");
                string directory = File.ReadAllText(GlobalVariables.currentDirectory).Trim();
                _image.Save(FileSystem.SanitizePath(args[1], directory), ImageFormat.Png);
                return null;
        }

        using var graphics = Graphics.FromImage(_image);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        switch (args[0])
        {
            case "clear":
                graphics.Clear(ParseColor(args[1]));
                break;
            case "rect":
            {
                var bounds = new Rectangle(Number(1), Number(2), Number(3, 1), Number(4, 1));
                Color start = ParseColor(args[5]);
                using Brush fill = args.Length == 7
                    ? new LinearGradientBrush(bounds, start, ParseColor(args[6]), LinearGradientMode.Vertical)
                        { WrapMode = WrapMode.TileFlipY }
                    : new SolidBrush(start);
                graphics.FillRectangle(fill, bounds);
                break;
            }
            case "circle":
            {
                int radius = Number(3, 1);
                using var fill = new SolidBrush(ParseColor(args[4]));
                graphics.FillEllipse(fill, Number(1) - radius, Number(2) - radius, 2 * radius, 2 * radius);
                break;
            }
            case "line":
            {
                using var stroke = new Pen(ParseColor(args[5]), args.Length == 7 ? Number(6, 1, 1024) : 1);
                graphics.DrawLine(stroke, Number(1), Number(2), Number(3), Number(4));
                break;
            }
            case "polygon":
            {
                var points = new Point[(args.Length - 2) / 2];
                for (int i = 0; i < points.Length; i++)
                    points[i] = new Point(Number(2 * i + 2), Number(2 * i + 3));
                using var fill = new SolidBrush(ParseColor(args[1]));
                graphics.FillPolygon(fill, points);
                break;
            }
            case "text":
            {
                using var font = new Font("Segoe UI", Number(3, 1, 512), GraphicsUnit.Pixel);
                using var fill = new SolidBrush(ParseColor(args[4]));
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                graphics.DrawString(args[5], font, fill, Number(1), Number(2));
                break;
            }
        }
        _window?.RequestRedraw();
        return null;
    }

    private static Color ParseColor(string token)
    {
        if (!token.StartsWith('#') && TermXtSyntax.GraphicsColors.TryGetValue(token, out string hex))
            token = hex;
        if ((token.Length != 7 && token.Length != 9) || token[0] != '#' ||
            !int.TryParse(token.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int value))
            throw new FormatException("Use a graphics color name (xt -colors), #RRGGBB or #AARRGGBB.");
        return Color.FromArgb(token.Length == 7 ? value | unchecked((int)0xff000000) : value);
    }

    private void ShowWindow(Func<string, string, bool> onEvent)
    {
        // The shell waits here while the STA thread owns both the controls and the script callbacks.
        ExceptionDispatchInfo failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var window = new TermXtWindow(_title, _image, onEvent, _keyHandler);
                _window = window;
                foreach (Widget widget in _widgets.Values) window.AddWidget(widget);
                if (_timerHandler != null) window.SetTimer(_interval, _timerHandler);
                window.ShowDialog();
                failure = window.CallbackFailure;
            }
            catch (Exception ex) { failure = ExceptionDispatchInfo.Capture(ex); }
            finally { _window = null; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }
}
