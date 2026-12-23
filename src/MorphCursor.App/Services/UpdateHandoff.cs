using System.Diagnostics;
using System.IO;
using System.Threading;

namespace MorphCursor.App.Services;

// Both versions run briefly. Only the owner of the single-instance mutex may
// render, register the hotkey or change the Windows cursor scheme.
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
internal sealed class UpdateHandoff : IDisposable
{
    internal const string Command = "--update-handoff";
    private readonly EventWaitHandle _ready;
    private readonly EventWaitHandle _take;
    private readonly EventWaitHandle _running;
    internal Guid Session { get; }

    private UpdateHandoff(Guid session, bool create)
    {
        Session = session;
        EventWaitHandle Open(string part)
        {
            var name = $@"Local\MorphCursor.Update.{session:N}.{part}";
            return create ? new EventWaitHandle(false, EventResetMode.ManualReset, name)
                : EventWaitHandle.OpenExisting(name);
        }
        _ready = Open("Ready");
        _take = Open("Take");
        _running = Open("Running");
    }

    internal static UpdateHandoff? Join(string[] args)
    {
        if (args.FirstOrDefault() != Command || args.Length < 2 ||
            !Guid.TryParseExact(args[1], "N", out var session))
            return null;
        try
        {
            var handoff = new UpdateHandoff(session, false);
            handoff._ready.Set();
            if (handoff._take.WaitOne(TimeSpan.FromSeconds(30)))
                return handoff;
            handoff.Dispose();
        }
        catch (WaitHandleCannotBeOpenedException)
        {
            // The initiating process already stopped or rolled back.
        }
        return null;
    }

    internal void Confirm() => _running.Set();

    internal static async Task InstallAsync(string stage, Guid session, bool paused,
        bool minimized, Action yieldPointer, Action reclaimPointer)
    {
        string target = Environment.ProcessPath!;
        if (!Path.GetFileName(target).Equals("MorphCursor.exe", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(Path.GetDirectoryName(stage), Path.GetDirectoryName(target), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("请在完整解压的 MorphCursor.exe 中更新。");
        var backup = Path.Combine(Path.GetDirectoryName(target)!, "MorphCursor.previous.bak");
        if (File.Exists(backup) && (new FileInfo(backup).LinkTarget != null ||
            FileVersionInfo.GetVersionInfo(backup).ProductName != "MorphCursor"))
            throw new IOException("备份位置已被其他文件占用。");

        using var channel = new UpdateHandoff(session, true);
        var start = new ProcessStartInfo(target) { WorkingDirectory = Path.GetDirectoryName(target)!, UseShellExecute = false };
        start.ArgumentList.Add(Command);
        start.ArgumentList.Add(session.ToString("N"));
        if (paused) start.ArgumentList.Add("--paused");
        if (minimized) start.ArgumentList.Add("--start-minimized");

        Process? child = null;
        var yielded = false;
        File.Replace(stage, target, backup);
        try
        {
            child = Process.Start(start) ?? throw new IOException("无法启动新版。");
            await WaitAsync(channel._ready, child);
            yielded = true;
            yieldPointer();
            channel._take.Set();
            await WaitAsync(channel._running, child);
        }
        catch (Exception failure)
        {
            try
            {
                // Only the unconfirmed process started above is eligible for termination.
                if (child is { HasExited: false })
                {
                    try { child.Kill(); }
                    catch (InvalidOperationException) when (child.HasExited) { }
                    await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
                }
                // The old image and its recovery process still map the backup.
                // MoveFileEx can rename it without requesting write access.
                for (int attempt = 0; ; attempt++)
                {
                    try
                    {
                        File.Move(backup, target, overwrite: true);
                        break;
                    }
                    catch (Exception ex) when (attempt < 10 && ex is IOException or UnauthorizedAccessException)
                    {
                        await Task.Delay(100);
                    }
                }
            }
            finally
            {
                if (yielded)
                    reclaimPointer();
            }
            throw new UpdateRolledBackException(failure);
        }
        finally
        {
            child?.Dispose();
        }
    }

    private static async Task WaitAsync(EventWaitHandle signal, Process child)
    {
        var watch = Stopwatch.StartNew();
        while (!signal.WaitOne(0))
        {
            if (child.HasExited || watch.Elapsed > TimeSpan.FromSeconds(20))
                throw new IOException("新版未能正常启动。");
            await Task.Delay(20);
        }
    }

    public void Dispose()
    {
        _ready.Dispose();
        _take.Dispose();
        _running.Dispose();
    }
}

internal sealed class UpdateRolledBackException(Exception inner)
    : IOException("新版启动失败，已自动恢复旧版。", inner);
