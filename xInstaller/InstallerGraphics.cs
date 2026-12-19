using System.Numerics;
using Raylib_cs;

namespace xInstaller
{
    internal partial class Program
    {
        private const int WindowWidth = 960;
        private const int WindowHeight = 600;
        private const int TitleBarHeight = 44;
        private const int HeroHeight = 480;
        private const int MetadataFontSize = 23;
        private const int PathFontSize = 21;
        private const int PathTextWidth = 488;
        private const string ProductName = "xTerminal";
        private static readonly Rectangle s_installButtonBounds = new(724, 512, 196, 56);
        private static readonly Color s_background = new(7, 12, 22, 255);
        private static readonly Color s_panel = new(14, 26, 42, 255);
        private static readonly Color s_panelLine = new(45, 70, 92, 255);
        private static readonly Color s_textPrimary = new(240, 248, 255, 255);
        private static readonly Color s_textSecondary = new(173, 194, 214, 255);
        private static readonly Color s_accent = new(80, 222, 255, 255);
        private static readonly Color s_accentHover = new(157, 246, 255, 255);
        private static readonly Color s_magenta = new(255, 71, 183, 255);
        private static readonly Color s_warning = new(255, 178, 107, 255);
        private static readonly Color s_success = new(119, 232, 183, 255);
        private static Font s_interfaceFont;
        private static Font s_emphasisFont;
        private static Font s_titleFont;
        private static Font s_monoFont;
        private static string s_displayVersion;
        private static string[] s_installPathLines;
        private static string[] s_profilePathLines;

        private static void LoadInstallerFonts()
        {
            // Raylib's default character set is ASCII. Include the actual Windows paths.
            var codepoints = Enumerable.Range(32, 95)
                .Concat((s_destDirectory + s_profilePath + s_xTerminalVersion).EnumerateRunes().Select(r => r.Value))
                .Distinct().ToArray();

            // Keep body text close to 2x its display size so filtering preserves fine strokes.
            s_interfaceFont = LoadInstallerFont("segoeui.ttf", 42, codepoints);
            s_emphasisFont = LoadInstallerFont("seguisb.ttf", 48, codepoints);
            s_titleFont = LoadInstallerFont("seguisb.ttf", 128, ProductName.Select(c => (int)c).ToArray());
            s_monoFont = LoadInstallerFont("consolab.ttf", 36, codepoints);
            s_displayVersion = LayoutVersion(s_xTerminalVersion);
            s_installPathLines = LayoutPath(s_destDirectory);
            s_profilePathLines = LayoutPath(s_profilePath);
        }

        private static Font LoadInstallerFont(string file, int size, int[] codepoints)
        {
            var directory = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            var path = Path.Combine(directory, file);
            if (!File.Exists(path))
                path = Path.Combine(directory, "segoeui.ttf");
            if (!File.Exists(path))
                path = Path.Combine(directory, "arial.ttf");

            var font = File.Exists(path) ? Raylib.LoadFontEx(path, size, codepoints, codepoints.Length) : default;
            if (font.Texture.Id == 0 || font.Texture.Id == Raylib.GetFontDefault().Texture.Id)
                return Raylib.GetFontDefault();

            Raylib.SetTextureFilter(font.Texture, TextureFilter.Bilinear);
            return font;
        }

        private static void UnloadInstallerFonts()
        {
            var defaultId = Raylib.GetFontDefault().Texture.Id;
            foreach (var font in new[] { s_interfaceFont, s_emphasisFont, s_titleFont, s_monoFont })
                if (font.Texture.Id != 0 && font.Texture.Id != defaultId)
                    Raylib.UnloadFont(font);
        }

        private static Color WithAlpha(Color color, int alpha) => new(color.R, color.G, color.B, (byte)Math.Clamp(alpha, 0, 255));

        private static (float Size, float Spacing) TextMetrics(Font font, float size)
        {
            // Raylib's bitmap fallback needs one empty pixel between glyphs at its native size.
            if (font.Texture.Id == Raylib.GetFontDefault().Texture.Id)
            {
                var bitmapSize = MathF.Round(size * 0.85f);
                return (bitmapSize, bitmapSize / font.BaseSize);
            }
            return (size, 0);
        }

        private static void Text(string text, float x, float y, float size, Color color, Font font)
        {
            var metrics = TextMetrics(font, size);
            var position = new Vector2(MathF.Round(x), MathF.Round(y + (size - metrics.Size) / 2));
            Raylib.DrawTextEx(font, text, position, metrics.Size, metrics.Spacing, color);
        }

        private static float TextWidth(string text, float size, Font font)
        {
            var metrics = TextMetrics(font, size);
            return Raylib.MeasureTextEx(font, text, metrics.Size, metrics.Spacing).X;
        }

        private static string LayoutVersion(string version)
        {
            bool Fits(string line) => TextWidth(line, MetadataFontSize, s_emphasisFont) <= 144;
            if (Fits(version))
                return version;

            for (var i = 1; i < version.Length; i++)
            {
                if (version[i - 1] is '.' or '-' or '+' && Fits(version[..i]) && Fits(version[i..]))
                    return version[..i] + "\n" + version[i..];
            }

            var prefix = "";
            foreach (var rune in version.EnumerateRunes())
            {
                if (!Fits(prefix + rune + "..."))
                    break;
                prefix += rune;
            }
            return prefix.TrimEnd('.') + "...";
        }

        private static void DrawInstallerHero(Texture2D appLogo, float timer)
        {
            DrawBackdrop(timer);
            DrawTitleBar(appLogo);

            Text(ProductName, 38, 67, 64, s_textPrimary, s_titleFont);
            Text("A Linux-style shell for Windows", 40, 133, 24, s_textSecondary, s_interfaceFont);

            DrawMetadata(40, "VERSION", s_displayVersion);
            DrawMetadata(222, "PLATFORM", Environment.Is64BitOperatingSystem ? "Windows x64" : "Windows x86");
            DrawMetadata(404, "SESSION", s_isAdmin ? "Administrator" : "Current user");
            Raylib.DrawLine(200, 190, 200, 232, s_panelLine);
            Raylib.DrawLine(382, 190, 382, 232, s_panelLine);

            DrawDestinationPanel();
            DrawTerminalCore(timer);
        }

        private static void DrawBackdrop(float timer)
        {
            Raylib.DrawCircleGradient(760, 260, 310, new Color(16, 95, 137, 95), Color.Blank);
            Raylib.DrawCircleGradient(675, 195, 190, new Color(138, 30, 119, 60), Color.Blank);

            for (var x = 520; x < WindowWidth; x += 24)
                Raylib.DrawLine(x, TitleBarHeight, x, HeroHeight, WithAlpha(s_accent, 9));
            for (var y = 58; y < HeroHeight; y += 24)
                Raylib.DrawLine(520, y, WindowWidth, y, WithAlpha(s_accent, 9));

            for (var i = 0; i < 48; i++)
            {
                var x = 595 + (i * 71 % 355);
                var y = 58 + (i * 113 % 390);
                var alpha = (int)(35 + 25 * MathF.Sin(timer * 0.6f + i));
                Raylib.DrawPixel(x, y, WithAlpha(s_accent, alpha));
            }

            Raylib.DrawRectangleGradientH(510, TitleBarHeight, 160, HeroHeight - TitleBarHeight,
                s_background, WithAlpha(s_background, 0));
            Raylib.DrawRectangleLinesEx(new Rectangle(0.5f, 0.5f, WindowWidth - 1, WindowHeight - 1), 1, s_panelLine);
        }

        private static void DrawTitleBar(Texture2D appLogo)
        {
            Raylib.DrawRectangle(1, 1, WindowWidth - 2, TitleBarHeight - 1, new Color(8, 14, 23, 255));
            Raylib.DrawLine(1, TitleBarHeight, WindowWidth - 1, TitleBarHeight, s_panelLine);
            if (IsTextureReady(appLogo))
            {
                Raylib.DrawTexturePro(appLogo, new Rectangle(0, 0, appLogo.Width, appLogo.Height),
                    new Rectangle(16, 8, 28, 28), Vector2.Zero, 0, Color.White);
            }
            else
            {
                Text(">_", 20, 12, 20, s_accent, s_monoFont);
            }
            Text(WindowTitle, 52, 11, 21, s_textPrimary, s_emphasisFont);
        }

        private static void DrawMetadata(int x, string label, string value)
        {
            Text(label, x, 183, 18, s_textSecondary, s_monoFont);
            Text(value, x, 207, MetadataFontSize, s_textPrimary, s_emphasisFont);
        }

        private static void DrawDestinationPanel()
        {
            var panel = new Rectangle(40, 260, 532, 188);
            DrawAngledPanel(panel, 14, s_panel, s_panelLine, 1);
            DrawPath("INSTALLATION FOLDER", s_installPathLines, 307);
            Raylib.DrawLine(62, 354, 550, 354, s_panelLine);
            DrawPath("USER PROFILE", s_profilePathLines, 401);
        }

        private static string[] LayoutPath(string path)
        {
            bool Fits(string line) => TextWidth(line, PathFontSize, s_interfaceFont) <= PathTextWidth;

            // Use the Windows variable if a glyph is missing or the path exceeds both lines.
            var compactPath = "%LOCALAPPDATA%" + path[s_localAppData.Length..];
            foreach (var rune in path.EnumerateRunes())
            {
                var glyph = Raylib.GetGlyphInfo(s_interfaceFont, rune.Value);
                if (glyph.Value != rune.Value || (glyph.AdvanceX == 0 && glyph.Image.Width == 0))
                    return [compactPath];
            }

            if (Fits(path))
                return [path];

            for (var i = path.Length - 1; i > 0; i--)
                if (path[i - 1] == '\\' && Fits(path[..i]) && Fits(path[i..]))
                    return [path[..i], path[i..]];

            return [compactPath];
        }

        private static void DrawPath(string label, string[] lines, int centerY)
        {
            var y = centerY - (lines.Length == 1 ? 24 : 35);
            Text(label, 62, y, 18, s_accent, s_monoFont);
            for (var i = 0; i < lines.Length; i++)
                Text(lines[i], 62, y + 26 + 22 * i, PathFontSize, s_textPrimary, s_interfaceFont);
        }

        private static void DrawTerminalCore(float timer)
        {
            var center = new Vector2(760, 262);
            DrawCornerBrackets(new Rectangle(600, 102, 320, 320), 16, WithAlpha(s_accent, 105));

            Raylib.DrawCircleGradient((int)center.X, (int)center.Y, 128, WithAlpha(s_accent, 17), Color.Blank);
            DrawOrbit(center, 123, 0, 360, 1, WithAlpha(s_accent, 35));
            DrawOrbit(center, 112, timer * 8, 108, 2, WithAlpha(s_accent, 190));
            DrawOrbit(center, 112, timer * 8 + 128, 48, 2, WithAlpha(s_accent, 70));
            DrawOrbit(center, 112, timer * 8 + 196, 102, 2, WithAlpha(s_accent, 160));
            DrawOrbit(center, 100, -timer * 5 + 35, 76, 1, WithAlpha(s_magenta, 170));
            DrawOrbit(center, 100, -timer * 5 + 145, 158, 1, WithAlpha(s_accent, 65));

            for (var i = 0; i < 60; i++)
            {
                var angle = i * MathF.Tau / 60;
                var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                var major = i % 5 == 0;
                Raylib.DrawLineEx(center + direction * (major ? 128 : 132), center + direction * 136,
                    1, WithAlpha(s_accent, major ? 130 : 45));
            }

            var orbitAngle = timer * 0.14f;
            var node = center + new Vector2(MathF.Cos(orbitAngle), MathF.Sin(orbitAngle)) * 123;
            Raylib.DrawCircleGradient((int)node.X, (int)node.Y, 9, WithAlpha(s_accent, 90), Color.Blank);
            Raylib.DrawCircleV(node, 2.5f, s_accent);

            var terminal = new Rectangle(688, 210, 144, 104);
            DrawAngledPanel(terminal, 12, new Color(8, 19, 34, 255), WithAlpha(s_accent, 190), 1.5f);
            Raylib.DrawLine(701, 232, 819, 232, WithAlpha(s_accent, 65));
            for (var i = 0; i < 3; i++)
                Raylib.DrawCircle(704 + i * 9, 221, 2, WithAlpha(s_accent, 120 + i * 60));
            DrawGlowLine(new Vector2(720, 251), new Vector2(745, 272), s_magenta);
            DrawGlowLine(new Vector2(745, 272), new Vector2(720, 293), s_magenta);
            DrawGlowLine(new Vector2(762, 293), new Vector2(801, 293), s_accent);
        }

        private static void DrawOrbit(Vector2 center, float radius, float startDegrees, float sweepDegrees, float thickness, Color color)
        {
            var segments = Math.Max(8, (int)(sweepDegrees / 4));
            var previous = center + new Vector2(MathF.Cos(startDegrees * MathF.PI / 180), MathF.Sin(startDegrees * MathF.PI / 180)) * radius;
            for (var i = 1; i <= segments; i++)
            {
                var angle = (startDegrees + sweepDegrees * i / segments) * MathF.PI / 180;
                var point = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
                Raylib.DrawLineEx(previous, point, thickness, color);
                previous = point;
            }
        }

        private static void DrawGlowLine(Vector2 start, Vector2 end, Color color)
        {
            Raylib.DrawLineEx(start, end, 18, WithAlpha(color, 12));
            Raylib.DrawLineEx(start, end, 10, WithAlpha(color, 35));
            Raylib.DrawLineEx(start, end, 5, color);
            Raylib.DrawCircleV(start, 2.5f, color);
            Raylib.DrawCircleV(end, 2.5f, color);
        }

        private static void DrawCornerBrackets(Rectangle bounds, int length, Color color)
        {
            var left = (int)bounds.X;
            var top = (int)bounds.Y;
            var right = (int)(bounds.X + bounds.Width);
            var bottom = (int)(bounds.Y + bounds.Height);
            Raylib.DrawLine(left, top, left + length, top, color);
            Raylib.DrawLine(left, top, left, top + length, color);
            Raylib.DrawLine(right - length, top, right, top, color);
            Raylib.DrawLine(right, top, right, top + length, color);
            Raylib.DrawLine(left, bottom, left + length, bottom, color);
            Raylib.DrawLine(left, bottom - length, left, bottom, color);
            Raylib.DrawLine(right - length, bottom, right, bottom, color);
            Raylib.DrawLine(right, bottom - length, right, bottom, color);
        }

        private static WindowAction DrawWindowControls()
        {
            if (DrawChromeButton(new Rectangle(WindowWidth - 100, 8, 36, 28), WindowAction.Minimize))
                return WindowAction.Minimize;
            if (DrawChromeButton(new Rectangle(WindowWidth - 60, 8, 36, 28), WindowAction.Close))
                return WindowAction.Close;
            return WindowAction.None;
        }

        private static bool DrawChromeButton(Rectangle bounds, WindowAction action)
        {
            var hover = Raylib.CheckCollisionPointRec(Raylib.GetMousePosition(), bounds);
            var color = hover ? action == WindowAction.Close ? s_warning : s_accent : s_textSecondary;
            if (hover)
                Raylib.DrawRectangleRec(bounds, WithAlpha(color, 20));
            var center = new Vector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            if (action == WindowAction.Minimize)
                Raylib.DrawLineEx(center + new Vector2(-5, 3), center + new Vector2(5, 3), 1.5f, color);
            else
            {
                Raylib.DrawLineEx(center + new Vector2(-4, -4), center + new Vector2(4, 4), 1.5f, color);
                Raylib.DrawLineEx(center + new Vector2(4, -4), center + new Vector2(-4, 4), 1.5f, color);
            }
            return hover && Raylib.IsMouseButtonPressed(MouseButton.Left);
        }

        private static bool InstallButton(Rectangle bounds, string text, bool enabled)
        {
            var hover = enabled && Raylib.CheckCollisionPointRec(Raylib.GetMousePosition(), bounds);
            var pressed = hover && Raylib.IsMouseButtonDown(MouseButton.Left);
            var fill = !enabled ? s_panel : pressed ? new Color(43, 182, 219, 255) : hover ? s_accentHover : s_accent;
            DrawAngledPanel(bounds, 10, fill, enabled ? fill : s_panelLine, 1);

            const float fontSize = 25;
            var textWidth = TextWidth(text, fontSize, s_emphasisFont);
            var textX = bounds.X + (bounds.Width - textWidth - (enabled ? 32 : 0)) / 2;
            var centerY = bounds.Y + bounds.Height / 2;
            Text(text, textX, centerY - fontSize / 2, fontSize, enabled ? s_background : s_textSecondary, s_emphasisFont);
            if (enabled)
            {
                var arrow = new Vector2(textX + textWidth + 32, centerY);
                Raylib.DrawLineEx(arrow + new Vector2(-17, 0), arrow, 2, s_background);
                Raylib.DrawLineEx(arrow + new Vector2(-7, -7), arrow, 2, s_background);
                Raylib.DrawLineEx(arrow, arrow + new Vector2(-7, 7), 2, s_background);
            }
            return hover && Raylib.IsMouseButtonPressed(MouseButton.Left);
        }

        private static void DrawInstallerFooter(string statusText, float progress, bool isInstalling, bool isDone, bool isAlreadyInstalled, float timer)
        {
            Raylib.DrawRectangle(1, HeroHeight, WindowWidth - 2, WindowHeight - HeroHeight - 1, new Color(11, 21, 35, 255));
            Raylib.DrawLine(1, HeroHeight, WindowWidth - 1, HeroHeight, s_panelLine);
            var color = isAlreadyInstalled ? s_warning : isDone ? s_success : s_accent;
            bool showProgress = isInstalling || (isDone && !isAlreadyInstalled);
            var y = showProgress ? 498 : 510;
            Raylib.DrawCircle(46, y + 15, 5, color);
            Text(statusText, 62, y, 27, s_textPrimary, s_emphasisFont);
            if (showProgress)
            {
                var percentage = isDone ? 100 : (int)(Math.Clamp(progress, 0, 1) * 100);
                var label = $"{percentage:0}%";
                Text(label, 680 - TextWidth(label, 22, s_monoFont), y + 4, 22, color, s_monoFont);
                DrawProgressBar(new Rectangle(40, 571, 640, 7), progress, isInstalling, isDone, timer);
            }
            var detail = isAlreadyInstalled ? "Select Install to check repair options."
                : isDone ? "xTerminal is ready to use. You can close this window."
                : isInstalling ? "Copying files to the installation folder."
                : "Choose desktop and Start menu shortcuts after setup.";
            Text(detail, 40, y + 36, 21, s_textSecondary, s_interfaceFont);
        }

        private static void DrawProgressBar(Rectangle bounds, float progress, bool isInstalling, bool isDone, float timer)
        {
            var value = isDone ? 1 : Math.Clamp(progress, 0, 1);
            var color = isDone ? s_success : s_accent;
            const int segments = 48;
            const float gap = 3;
            var width = (bounds.Width - (segments - 1) * gap) / segments;
            for (var i = 0; i < segments; i++)
            {
                var x = bounds.X + i * (width + gap);
                Raylib.DrawRectangleRec(new Rectangle(x, bounds.Y, width, bounds.Height), new Color(29, 46, 60, 255));
                var fill = Math.Clamp(value * segments - i, 0, 1);
                if (fill > 0)
                    Raylib.DrawRectangleRec(new Rectangle(x, bounds.Y, width * fill, bounds.Height), color);
            }
            if (isInstalling && value > 0 && value < 1)
            {
                var x = bounds.X + timer * 0.35f % 1 * bounds.Width * value;
                Raylib.DrawRectangle((int)x, (int)bounds.Y, 2, (int)bounds.Height, s_textPrimary);
            }
        }

        private static string GetStatusText(bool wasInstallClicked, bool isInstalling, bool isDone, bool isAlreadyInstalled, float timer)
        {
            if (isAlreadyInstalled && wasInstallClicked)
                return "xTerminal is already installed";
            if (isDone)
                return "Installation complete";
            if (isInstalling)
                return "Installing xTerminal" + new string('.', (int)(timer * 2) % 4);
            return "Ready to install for your account";
        }

        private static void DrawAngledPanel(Rectangle bounds, float cut, Color fill, Color border, float borderWidth)
        {
            // Clockwise screen coordinates; reverse each triangle for Raylib's face winding.
            ReadOnlySpan<Vector2> points =
            [
                new(bounds.X + cut, bounds.Y),
                new(bounds.X + bounds.Width, bounds.Y),
                new(bounds.X + bounds.Width, bounds.Y + bounds.Height - cut),
                new(bounds.X + bounds.Width - cut, bounds.Y + bounds.Height),
                new(bounds.X, bounds.Y + bounds.Height),
                new(bounds.X, bounds.Y + cut)
            ];
            for (var i = 1; i < points.Length - 1; i++)
                Raylib.DrawTriangle(points[0], points[i + 1], points[i], fill);
            if (borderWidth > 0)
                for (var i = 0; i < points.Length; i++)
                    Raylib.DrawLineEx(points[i], points[(i + 1) % points.Length], borderWidth, border);
        }
    }
}
