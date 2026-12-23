using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace MorphCursor.App.Services;

// The helper never renders or opens settings. It waits on the original process
// handle, so PID reuse cannot extend the lifetime of a crashed session.
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
internal static class CursorRecoveryGuard
{
    internal const string Command = "--cursor-recovery";
    private static string ReadyName(Guid session) => $@"Local\MorphCursor.Ready.{session:N}";

    internal static Process Start(Guid session)
    {
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, ReadyName(session));
        var executable = Environment.ProcessPath ?? throw new InvalidOperationException("Missing process path.");
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        if (Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
        start.ArgumentList.Add(Command);
        start.ArgumentList.Add(Environment.ProcessId.ToString());
        start.ArgumentList.Add(session.ToString("N"));
        var guard = Process.Start(start) ?? throw new InvalidOperationException("Unable to start cursor recovery.");
        if (ready.WaitOne(TimeSpan.FromSeconds(10)) && !guard.HasExited)
            return guard;

        guard.Dispose();
        throw new InvalidOperationException("Cursor recovery did not start.");
    }

    internal static int Run(string[] args, Action<Guid> recover)
    {
        if (args.Length != 3 || !int.TryParse(args[1], out var pid) ||
            !Guid.TryParseExact(args[2], "N", out var session))
            return 2;

        try
        {
            using var ready = EventWaitHandle.OpenExisting(ReadyName(session));
            using var owner = Process.GetProcessById(pid);
            _ = owner.SafeHandle;
            ready.Set();
            owner.WaitForExit();
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    recover(session);
                    return 0;
                }
                catch (Exception ex) when (attempt < 3 && IsRecoveryError(ex))
                {
                    Thread.Sleep(100 << attempt);
                }
            }
        }
        catch (Exception ex) when (IsRecoveryError(ex) || ex is ArgumentException or WaitHandleCannotBeOpenedException)
        {
            // Leave the backup in place for the next startup.
            Debug.WriteLine(ex);
            return 1;
        }
    }

    internal static bool IsRecoveryError(Exception ex) =>
        ex is Win32Exception or IOException or UnauthorizedAccessException or
            InvalidOperationException or System.Text.Json.JsonException;
}
