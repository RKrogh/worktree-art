using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace WorktreeArt;

internal enum InputKind { Spin, Click, ToggleHints, Quit }
internal record struct InputEvent(InputKind Kind, int X = 0, int Y = 0);

internal sealed class Terminal : IDisposable
{
    private readonly Action restore;
    private readonly List<PosixSignalRegistration> signals = [];
    private int disposed;
    public BlockingCollection<InputEvent> Input { get; } = new();

    public Terminal()
    {
        restore = OperatingSystem.IsWindows() ? ConfigureWindows() : ConfigureUnix();
        try
        {
            // Put the terminal back if the process is stopped from outside, such as
            // `kill`, a closed SSH session or a closed console window. Q and Ctrl+C
            // arrive as input and leave through the normal path.
            foreach (var signal in new[] { PosixSignal.SIGTERM, PosixSignal.SIGHUP, PosixSignal.SIGQUIT })
                signals.Add(PosixSignalRegistration.Create(signal, _ => DisposeOnShutdown()));
            AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
            Console.Write("\x1b[?1049h\x1b[?25l\x1b[?1000h\x1b[?1006h");
            new Thread(ReadInput) { IsBackground = true }.Start();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    // Safe to call more than once and from a signal handler thread.
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
        foreach (var signal in signals) signal.Dispose();
        try { Console.Write("\x1b[0m\x1b[?1006l\x1b[?1000l\x1b[?25h\x1b[?1049l"); }
        catch (IOException) { /* The terminal may already be gone. */ }
        finally { restore(); }
    }

    private void OnProcessExit(object? sender, EventArgs e) => DisposeOnShutdown();

    // The process is ending anyway: a failed restore must not crash the signal thread.
    private void DisposeOnShutdown()
    {
        try { Dispose(); }
        catch (Exception error) when (error is IOException or Win32Exception) { }
    }

    private void ReadInput()
    {
        var sequence = new StringBuilder();
        using var stream = Console.OpenStandardInput();
        try
        {
            while (stream.ReadByte() is int key && key >= 0)
            {
                if (key == 27)
                {
                    sequence.Clear().Append((char)key);
                    continue;
                }
                if (sequence.Length > 0)
                {
                    sequence.Append((char)key);
                    if (sequence.Length == 2 && key == '[') continue;
                    if (sequence.Length > 2 && key is >= 32 and <= 63 && sequence.Length < 40) continue;
                    if (key == 'M' && sequence.ToString().StartsWith("\x1b[<", StringComparison.Ordinal))
                    {
                        var fields = sequence.ToString(3, sequence.Length - 4).Split(';');
                        if (fields.Length == 3 && fields[0] == "0" && int.TryParse(fields[1], out int x)
                            && int.TryParse(fields[2], out int y))
                            Input.Add(new(InputKind.Click, x, y));
                    }
                    sequence.Clear();
                    // A standalone Escape can also precede an ordinary command.
                    if (key is not ('q' or 'Q' or 'h' or 'H' or 3 or ' ')) continue;
                }
                if (key is 'q' or 'Q' or 3) break;
                if (key == ' ') Input.Add(new(InputKind.Spin));
                if (key is 'h' or 'H') Input.Add(new(InputKind.ToggleHints));
            }
        }
        catch (IOException) { /* Terminal closed. */ }
        finally { Input.Add(new(InputKind.Quit)); }
    }

    private static Action ConfigureUnix()
    {
        string original = Stty("-g");
        Stty("-icanon", "-echo", "-isig", "min", "1", "time", "0");
        return () => Stty(original);
    }

    private static string Stty(params string[] args)
    {
        var start = new ProcessStartInfo("stty") { UseShellExecute = false, RedirectStandardOutput = true };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start)!;
        var result = process.StandardOutput.ReadToEnd().Trim();
        process.WaitForExit();
        if (process.ExitCode != 0) throw new IOException("stty could not configure this terminal.");
        return result;
    }

    private static Action ConfigureWindows()
    {
        var input = GetStdHandle(-10);
        var output = GetStdHandle(-11);
        if (!GetConsoleMode(input, out uint inputMode) || !GetConsoleMode(output, out uint outputMode))
            throw new Win32Exception(Marshal.GetLastWin32Error());

        const uint virtualTerminalOutput = 0x4, virtualTerminalInput = 0x200;
        const uint processed = 1, line = 2, echo = 4, quickEdit = 0x40, extended = 0x80;
        if (!SetConsoleMode(output, outputMode | virtualTerminalOutput))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        if (!SetConsoleMode(input, (inputMode | virtualTerminalInput | extended) & ~(processed | line | echo | quickEdit)))
        {
            var error = new Win32Exception(Marshal.GetLastWin32Error());
            SetConsoleMode(output, outputMode);
            throw error;
        }
        return () =>
        {
            SetConsoleMode(input, inputMode);
            SetConsoleMode(output, outputMode);
        };
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetStdHandle(int handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetConsoleMode(IntPtr handle, out uint mode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetConsoleMode(IntPtr handle, uint mode);
}
