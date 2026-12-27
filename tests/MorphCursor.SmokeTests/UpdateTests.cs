using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using MorphCursor.App.Services;

internal static class UpdateTests
{
    private static string Release(string version = "7.3.1", bool draft = false, bool prerelease = false,
        string origin = GitHubUpdates.Releases, string digest = "", long size = 150)
    {
        var file = $"MorphCursor-{version}-windows-x64.zip";
        return JsonSerializer.Serialize(new
        {
            tag_name = "v" + version, draft, prerelease,
            assets = new[] { new
            {
                name = file, state = "uploaded", size,
                digest = "sha256:" + (digest == "" ? new string('f', 64) : digest),
                browser_download_url = $"{origin}/download/v{version}/{file}"
            }}
        });
    }

    internal static void CompareVersions()
    {
        var current = GitHubUpdates.Parse(Release("7.3.7"));
        if (!current.IsNewerThan("7.3.6+commit") || !current.IsNewerThan("7.3.7-preview.9+commit") ||
            current.IsNewerThan("7.3.7+commit") || current.IsNewerThan("7.3.8-preview.1"))
            throw new Exception("Incorrect upgrade decision for the input statistics release.");

        var themeRelease = GitHubUpdates.Parse(Release("7.3.6"));
        if (!themeRelease.IsNewerThan("7.3.5+commit") || !themeRelease.IsNewerThan("7.3.6-preview.1+commit") ||
            themeRelease.IsNewerThan("7.3.6+commit") || themeRelease.IsNewerThan("7.3.7-preview.1"))
            throw new Exception("Incorrect upgrade decision for the Windows theme release.");

        var shellRelease = GitHubUpdates.Parse(Release("7.3.4"));
        if (!shellRelease.IsNewerThan("7.3.3+commit") || !shellRelease.IsNewerThan("7.3.4-preview.6+commit") ||
            shellRelease.IsNewerThan("7.3.4") || shellRelease.IsNewerThan("7.3.5-preview.1"))
            throw new Exception("Incorrect stable upgrade from an earlier release or color preview.");

        var imeRelease = GitHubUpdates.Parse(Release("7.3.3"));
        if (!imeRelease.IsNewerThan("7.3.2+commit") || !imeRelease.IsNewerThan("7.3.3-preview.1+commit") ||
            imeRelease.IsNewerThan("7.3.3") || imeRelease.IsNewerThan("7.3.4-preview.1"))
            throw new Exception("Incorrect upgrade decision for the IME release.");

        var stable = GitHubUpdates.Parse(Release("7.3.2"));
        if (!stable.IsNewerThan("7.3.1") || !stable.IsNewerThan("7.3.2-preview.5+commit") ||
            stable.IsNewerThan("7.3.2+commit") || stable.IsNewerThan("7.3.3-preview.1"))
            throw new Exception("Incorrect stable upgrade from the finder preview or previous release.");

        var release = GitHubUpdates.Parse(Release());
        if (release.IsNewerThan("7.3.1") || release.IsNewerThan("7.3.2-preview.1") ||
            release.IsNewerThan("7.3.1+commit") || !release.IsNewerThan("7.3.1-preview.2+commit") ||
            !GitHubUpdates.Parse(Release("7.10.0")).IsNewerThan("7.9.9"))
            throw new Exception("Invalid upgrade or downgrade decision.");
    }

    internal static void RejectBadReleases()
    {
        foreach (var json in new[] { Release(draft: true), Release(prerelease: true), Release("7.3.1-rc"),
            Release("7.3"), Release(size: 0), Release(size: 300_000_000), Release(digest: "aa"),
            Release(origin: "https://github.com/Another/Repo"), Release(origin: "http://github.com/WinterKk2/MorphCursor") })
            Reject(() => GitHubUpdates.Parse(json));
    }

    internal static void RejectBadArchives()
    {
        var stage = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.exe");
        using var source = new MemoryStream();
        using (var zip = new ZipArchive(source, ZipArchiveMode.Create, true))
            zip.CreateEntry("../MorphCursor.exe");
        var correct = Convert.ToHexString(SHA256.HashData(source.ToArray()));
        foreach (var json in new[] { Release(digest: correct, size: source.Length),
            Release(digest: correct, size: source.Length - 1), Release(digest: correct, size: source.Length + 1),
            Release(size: source.Length) })
        {
            source.Position = 0;
            using var archive = new MemoryStream();
            Reject(() => GitHubUpdates.VerifyAndStageAsync(GitHubUpdates.Parse(json), source, archive, stage,
                null, default).GetAwaiter().GetResult());
            if (File.Exists(stage)) throw new Exception("Unexpected staged file.");
        }
    }

    internal static void LocalUpdateCheckThrottles()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"MorphCursor-update-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var state = Path.Combine(directory, "update-check.json");
        try
        {
            var deadline = DateTimeOffset.UtcNow.AddMinutes(5);
            foreach (var key in new[] { "NextAllowedAt", "nextAllowedAt" })
            {
                File.WriteAllText(state, JsonSerializer.Serialize(
                    new Dictionary<string, DateTimeOffset> { [key] = deadline }));
                try
                {
                    // A missed throttle must fail this test without sending a live request.
                    GitHubUpdates.CheckAsync(new CancellationToken(canceled: true), state)
                        .GetAwaiter().GetResult();
                }
                catch (GitHubUpdateCheckThrottledException throttled)
                {
                    if (throttled.RetryAt != deadline)
                        throw new Exception("Throttle deadline was lost.");
                    continue;
                }
                throw new Exception("A recent update check was not throttled.");
            }
        }
        finally
        {
            try { Directory.Delete(directory, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new Exception("Unsafe update was accepted.");
    }
}
