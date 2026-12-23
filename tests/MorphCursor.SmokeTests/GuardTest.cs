using System.Diagnostics;
using System.Runtime.Versioning;
using MorphCursor.App.Services;

// Real processes and kernel events, without touching user cursors or the registry.
[SupportedOSPlatform("windows")]
internal static class GuardTest
{
    private const string OwnerCommand = "--test-guard-owner";
    private static string Completion(Guid session) => $@"Local\MorphCursor.TestCompleted.{session:N}";

    internal static bool TryRunChild(string[] args)
    {
        if (args is [OwnerCommand, var id])
        {
            using var guard = CursorRecoveryGuard.Start(Guid.Parse(id));
            if (guard.WaitForExit(100))
                throw new InvalidOperationException("Guard exited while the owner was alive.");
            return true;
        }
        if (args.FirstOrDefault() != CursorRecoveryGuard.Command)
            return false;

        var attempts = 0;
        Environment.ExitCode = CursorRecoveryGuard.Run(args, session =>
        {
            if (++attempts == 1)
                throw new IOException("Simulated sharing violation.");
            using var done = EventWaitHandle.OpenExisting(Completion(session));
            done.Set();
        });
        return true;
    }

    internal static void OwnerExit()
    {
        var session = Guid.NewGuid();
        using var done = new EventWaitHandle(false, EventResetMode.ManualReset, Completion(session));
        var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true };
        if (Path.GetFileNameWithoutExtension(start.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
        start.ArgumentList.Add(OwnerCommand);
        start.ArgumentList.Add(session.ToString("N"));
        using var owner = Process.Start(start)!;
        if (!owner.WaitForExit(15000) || owner.ExitCode != 0 || !done.WaitOne(5000))
            throw new InvalidOperationException("Recovery did not complete after owner exit.");
    }
}
