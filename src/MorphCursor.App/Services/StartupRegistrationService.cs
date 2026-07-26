using Microsoft.Win32;
using System.IO;

namespace MorphCursor.App.Services;

internal sealed class StartupRegistrationService
{
    private const string RunKeyPath =
        @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "MorphCursor";

    internal bool TrySetEnabled(bool enabled, out string? error)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(
                RunKeyPath,
                writable: true);
            if (key is null)
            {
                error = "无法打开当前用户的开机启动设置。";
                return false;
            }

            if (enabled)
            {
                key.SetValue(
                    ValueName,
                    BuildCommandLine(GetExecutablePath()),
                    RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            error = null;
            return true;
        }
        catch (Exception exception) when (
            exception is UnauthorizedAccessException
            or System.Security.SecurityException
            or IOException)
        {
            error = exception.Message;
            return false;
        }
    }

    internal static string BuildCommandLine(string executablePath) =>
        $"\"{Path.GetFullPath(executablePath)}\" --start-minimized";

    private static string GetExecutablePath() =>
        Environment.ProcessPath
        ?? Path.Combine(AppContext.BaseDirectory, "MorphCursor.exe");
}
