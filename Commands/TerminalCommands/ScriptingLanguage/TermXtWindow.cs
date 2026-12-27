using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.ExceptionServices;
using System.Runtime.Versioning;
using System.Windows.Forms;

namespace Commands.TerminalCommands.ScriptingLanguage;

[SupportedOSPlatform("Windows")]
internal sealed class TermXtWindow : Form
{
    private readonly Bitmap _image;
    private readonly Func<string, string, bool> _onEvent;
    private readonly string _keyHandler;
    private Timer _timer;
    private bool _inCallback;
    private bool _needsRedraw;
    public ExceptionDispatchInfo CallbackFailure { get; private set; }

    public TermXtWindow(string title, Bitmap image, Func<string, string, bool> onEvent, string keyHandler)
    {
        _image = image;
        _onEvent = onEvent;
        _keyHandler = keyHandler;
        Text = title;
        ShowIcon = false;
        DoubleBuffered = true;
        ResizeRedraw = true;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Color.Black;
        StartPosition = FormStartPosition.CenterScreen;
        Size area = Screen.FromPoint(Cursor.Position).WorkingArea.Size;
        ClientSize = Fit(new Size(Math.Min(area.Width - 48, image.Width), Math.Min(area.Height - 96, image.Height)));
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) Close();
            else if (_keyHandler != null) Dispatch(_keyHandler, e.KeyCode.ToString());
        };
        ClientSizeChanged += (_, _) =>
        {
            foreach (Control control in Controls) PositionWidget(control);
        };
    }

    // Arrow keys normally navigate between controls. A game canvas needs them as input.
    protected override bool IsInputKey(Keys keyData) =>
        (_keyHandler != null && (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down)
        || base.IsInputKey(keyData);

    public void SetTimer(int interval, string handler)
    {
        _timer = new Timer { Interval = interval };
        _timer.Tick += (_, _) => Dispatch(handler, null);
        Shown += (_, _) => _timer.Start();
    }

    public void RequestRedraw() => _needsRedraw = true;

    private void Dispatch(string handler, string argument)
    {
        if (_inCallback || !Visible) return;
        _inCallback = true;
        try
        {
            if (_onEvent(handler, argument)) Close();
            // Present the completed frame once, even when the script draws many shapes.
            if (_needsRedraw && Visible) Invalidate(true);
        }
        catch (Exception ex)
        {
            // Propagate the original TermXT source line to a try/catch around gfx show.
            CallbackFailure = ExceptionDispatchInfo.Capture(ex);
            Close();
        }
        finally
        {
            _needsRedraw = false;
            _inCallback = false;
        }
    }

    public void AddWidget(TermXtCanvas.Widget widget)
    {
        Control control;
        if (widget.Kind == "textbox")
        {
            var input = new TextBox { AutoSize = false, AccessibleName = widget.Id };
            input.TextChanged += (_, _) => widget.Text = input.Text;
            control = input;
        }
        else if (widget.Kind == "button")
        {
            var button = new Button
            {
                FlatStyle = FlatStyle.Flat, UseMnemonic = false, Cursor = Cursors.Hand,
                BackColor = widget.Color, ForeColor = widget.Color.GetBrightness() > 0.65f ? Color.Black : Color.White
            };
            button.FlatAppearance.BorderSize = 0;
            button.Click += (_, _) => Dispatch(widget.Handler, widget.Id);
            AcceptButton ??= button;
            control = button;
        }
        else
        {
            control = new Label
            {
                AutoEllipsis = true, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = widget.Color, BackColor = Color.Transparent
            };
        }
        control.Name = widget.Id;
        control.Text = widget.Text;
        control.Tag = widget;
        control.TabIndex = Controls.Count;
        Controls.Add(control);
        PositionWidget(control);
    }

    private Size Fit(Size area)
    {
        double scale = Math.Min((double)area.Width / _image.Width, (double)area.Height / _image.Height);
        return new Size(Math.Max(1, (int)Math.Round(_image.Width * scale)),
                        Math.Max(1, (int)Math.Round(_image.Height * scale)));
    }

    private Rectangle CanvasBounds()
    {
        Size size = Fit(ClientSize);
        return new Rectangle((ClientSize.Width - size.Width) / 2, (ClientSize.Height - size.Height) / 2,
            size.Width, size.Height);
    }

    private void PositionWidget(Control control)
    {
        var widget = (TermXtCanvas.Widget)control.Tag;
        Rectangle canvas = CanvasBounds();
        int ScalePixel(int n) => (int)Math.Round(n * ((double)canvas.Width / _image.Width));
        Rectangle bounds = widget.Bounds;
        control.Bounds = new Rectangle(canvas.X + ScalePixel(bounds.X), canvas.Y + ScalePixel(bounds.Y),
            Math.Max(1, ScalePixel(bounds.Width)), Math.Max(1, ScalePixel(bounds.Height)));
        int pixels = Math.Max(1, ScalePixel(widget.Size));
        Font previous = control.Font;
        if (previous != Font && previous.Size == pixels) return;
        control.Font = new Font("Segoe UI", pixels, GraphicsUnit.Pixel);
        if (previous != Font) previous.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer?.Dispose();
            foreach (Control control in Controls)
                if (control.Font != Font) control.Font.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Rectangle canvas = CanvasBounds();
        if (canvas.Size == _image.Size) e.Graphics.DrawImageUnscaled(_image, canvas.Location);
        else
        {
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.DrawImage(_image, canvas);
        }
    }
}
