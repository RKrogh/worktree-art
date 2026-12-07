using System.ComponentModel;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using WorktreeArt;

const string usage = """
    worktree-art [--icon NAME] [--no-hints] [--once] [DIRECTORY]

    Show a visual marker for the Git worktree in DIRECTORY (default: here).
    Click or press Space to spin, H to toggle hints, or Q to leave.
    --no-hints starts with the keyboard hints hidden.
    --once prints the picture as plain text. Use list or --list to show available icons.
    """;

string? directory = null;
string? iconName = null;
bool once = false;
bool showHints = true;
for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--help" or "-h":
            Console.WriteLine(usage);
            return 0;
        case "list" when args.Length == 1:
        case "--list":
            Console.WriteLine(string.Join(", ", Icons.All.Select(icon => icon.Name)));
            return 0;
        case "--once":
            once = true;
            break;
        case "--no-hints":
            showHints = false;
            break;
        case "--icon" when i + 1 < args.Length:
            iconName = args[++i];
            break;
        case var path when !path.StartsWith('-') && directory is null:
            directory = path;
            break;
        default:
            Console.Error.WriteLine(usage);
            return 2;
    }
}

if (iconName is not null && !Icons.All.Any(icon => icon.Name == iconName))
{
    Console.Error.WriteLine($"Unknown icon '{iconName}'. Run worktree-art --list for names.");
    return 2;
}

try
{
    directory = Path.GetFullPath(directory ?? ".");
    directory = Git("rev-parse", "--show-toplevel");
    var admin = Git("rev-parse", "--absolute-git-dir");
    var common = Git("rev-parse", "--path-format=absolute", "--git-common-dir");
    var repo = Path.GetFileName(common) == ".git"
        ? Directory.GetParent(common)!.Name
        : Path.GetFileName(common);
    var worktree = admin == common ? "." : Path.GetFileName(admin);
    var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{repo}\n{worktree}"));
    var icon = iconName is null ? Icons.All[hash[0] % Icons.All.Length] : Icons.All.First(i => i.Name == iconName);
    var branch = Git("rev-parse", "--abbrev-ref", "HEAD", allowFailure: true);
    branch = branch switch
    {
        "HEAD" => $"detached @ {Git("rev-parse", "--short", "HEAD")}",
        "" => Git("symbolic-ref", "--short", "HEAD"),
        _ => branch
    };
    var label = string.Concat($"{repo} / {branch}".Where(c => !char.IsControl(c)));
    if (once || Console.IsOutputRedirected || Console.IsInputRedirected)
    {
        foreach (var row in icon.Rows)
            Console.WriteLine(string.Concat(row.Select(c => new string(c, 2))).TrimEnd());
        Console.WriteLine(label);
        return 0;
    }

    Display.Run(icon, hash[1], label, showHints);
    return 0;
}
catch (Exception error) when (error is IOException or Win32Exception or UnauthorizedAccessException or ArgumentException)
{
    Console.Error.WriteLine($"worktree-art: {error.Message}");
    return 1;
}

string Git(string command, string arg, string? arg2 = null, bool allowFailure = false)
{
    var start = new ProcessStartInfo("git")
    {
        WorkingDirectory = directory,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
        ArgumentList = { command, arg }
    };
    if (arg2 is not null) start.ArgumentList.Add(arg2);
    using var process = Process.Start(start)!;
    var error = process.StandardError.ReadToEndAsync();
    var result = process.StandardOutput.ReadToEnd().TrimEnd('\r', '\n');
    process.WaitForExit();
    if (process.ExitCode == 0) return result;
    if (allowFailure) return "";
    throw new IOException(error.GetAwaiter().GetResult().Trim());
}
