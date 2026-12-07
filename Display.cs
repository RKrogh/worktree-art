using System.Diagnostics;
using System.Text;

namespace WorktreeArt;

internal static class Display
{
    // Highlight, body, shadow. Shapes and texture stay readable in monochrome.
    private static readonly int[][] Palettes =
    [
        [229, 214, 166], [195, 45, 32], [225, 213, 134], [194, 84, 36],
        [224, 203, 160], [189, 141, 98], [230, 154, 64], [159, 75, 62],
    ];

    public static void Run(Icon icon, byte color, string label, bool showHints)
    {
        using var terminal = new Terminal();
        int width = 0, height = 0;
        var spin = new Stopwatch();
        (int left, int top, int right, int bottom) bounds = default;
        bool redraw = true;

        while (true)
        {
            var size = (Console.WindowWidth, Console.WindowHeight);
            if (redraw || spin.IsRunning || size != (width, height))
            {
                (width, height) = size;
                double progress = Math.Min(1, spin.Elapsed.TotalSeconds / 0.8);
                if (progress >= 1) spin.Reset();
                bounds = Draw(icon, Palettes[color % Palettes.Length], label, width, height, progress, showHints);
                redraw = false;
            }

            if (!terminal.Input.TryTake(out var action, spin.IsRunning ? 35 : 350)) continue;
            if (action.Kind == InputKind.Quit) return;
            if (action.Kind == InputKind.ToggleHints)
            {
                showHints = !showHints;
                redraw = true;
                continue;
            }
            if (action.Kind == InputKind.Spin || (action.X >= bounds.left && action.X <= bounds.right &&
                action.Y >= bounds.top && action.Y <= bounds.bottom))
            {
                spin.Restart();
            }
        }
    }

    private static (int, int, int, int) Draw(Icon icon, int[] colors, string label, int width, int height, double progress, bool showHints)
    {
        if (width < 2 || height < 1) return default;
        // Synchronized output (mode 2026) asks the terminal to show the frame in one go.
        // Each row is erased just before it is redrawn instead of clearing the whole
        // screen first, so terminals without mode 2026 never show a blank frame.
        var buffer = new StringBuilder("\x1b[?2026h");
        var drawn = new bool[height + 1];
        int columns = icon.Rows.Max(line => line.Length);
        int usableWidth = width - 1;
        var lines = WrapCaption(label, usableWidth);
        double widthScale = (double)usableWidth / (columns * 2);
        int baseHeight = Math.Clamp((int)Math.Round(icon.Rows.Length * Math.Min(1, widthScale)), 1, height);
        int captionRows = Math.Min(lines.Count, height - baseHeight);
        double scale = Math.Min(widthScale, (double)(height - captionRows) / icon.Rows.Length);
        if (scale >= 1) scale = Math.Floor(scale);
        int artHeight = Math.Clamp((int)Math.Round(icon.Rows.Length * scale), 1, height - captionRows);
        int spareRows = height - artHeight - captionRows;
        const string fullHint = "click / space to spin    h hints    q quit";
        const string shortHint = "space spin  h hints  q quit";
        string hint = usableWidth >= fullHint.Length ? fullHint : shortHint;
        bool drawHint = showHints && spareRows > 0 && hint.Length <= usableWidth;
        int gap = captionRows > 0 && spareRows > (drawHint ? 1 : 0) ? 1 : 0;
        int contentHeight = artHeight + gap + captionRows;
        int top = (height - (drawHint ? 1 : 0) - contentHeight) / 2 + 1;
        double turn = Math.Cos(2 * Math.PI * progress);
        int artWidth = Math.Max(1, (int)Math.Round(columns * scale * 2 * Math.Abs(turn)));
        int left = (width - artWidth) / 2 + 1;
        bool color = Environment.GetEnvironmentVariable("NO_COLOR") is null;

        for (int y = 0; y < artHeight; y++)
        {
            string row = icon.Rows[(int)((y + 0.5) * icon.Rows.Length / artHeight)];
            int previous = -1;
            Erase(top + y);
            Move(Math.Max(1, left), top + y);
            for (int x = Math.Max(0, 1 - left); x < artWidth && left + x <= width; x++)
            {
                int source = (int)((x + 0.5) * columns / artWidth);
                if (turn < 0) source = columns - 1 - source;
                char pixel = source < row.Length ? row[source] : ' ';
                int ink = pixel switch { '+' => colors[0], '#' => colors[1], _ => colors[2] };
                if (color && pixel != ' ' && ink != previous)
                {
                    buffer.Append($"\x1b[38;5;{ink}m");
                    previous = ink;
                }
                buffer.Append(pixel);
            }
        }

        buffer.Append("\x1b[0m");
        for (int i = 0; i < captionRows; i++)
            Caption(lines[i], top + artHeight + gap + i);
        if (drawHint) Caption(hint, height);
        for (int y = 1; y <= height; y++)
            if (!drawn[y]) Erase(y);
        buffer.Append("\x1b[?2026l");
        Console.Write(buffer);
        return (left, top, left + artWidth - 1, top + artHeight - 1);

        void Move(int x, int y) => buffer.Append($"\x1b[{y};{x}H");
        void Erase(int y)
        {
            if (y < 1 || y > height) return;
            drawn[y] = true;
            Move(1, y);
            buffer.Append("\x1b[2K");
        }
        void Caption(string text, int y)
        {
            Erase(y);
            Move(Math.Max(1, (width - TextWidth.Of(text)) / 2 + 1), y);
            buffer.Append(text);
        }
    }

    private static List<string> WrapCaption(string label, int width)
    {
        if (TextWidth.Of(label) <= width) return [label];
        List<string> lines = [];
        foreach (var part in label.Split(" / ", 2, StringSplitOptions.None))
        {
            string rest = part;
            while (TextWidth.Fit(rest, width) is int fit && fit < rest.Length)
            {
                int boundary = rest[..fit].LastIndexOfAny(['/', '-', '_', ' ']);
                int count = boundary >= 0 ? boundary + 1 : fit;
                // A wide character in a one-cell pane still has to go somewhere.
                if (count == 0) count = char.IsSurrogatePair(rest, 0) ? 2 : 1;
                lines.Add(rest[..count].TrimEnd());
                rest = rest[count..];
            }
            if (rest.Length > 0) lines.Add(rest);
        }
        return lines;
    }
}
