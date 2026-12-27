using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace MorphCursor.App.Services;

internal sealed record StableRelease(Version Version, long Size, string Digest)
{
    public string FileName => $"MorphCursor-{Version}-windows-x64.zip";
    public string Address => $"{GitHubUpdates.Releases}/download/v{Version}/{FileName}";

    internal bool IsNewerThan(string build)
    {
        var parts = build.Split('+')[0].Split('-', 2);
        var installed = Version.Parse(parts[0]);
        return Version > installed || (Version == installed && parts.Length == 2);
    }
}

internal sealed class GitHubRateLimitException : HttpRequestException
{
    internal DateTimeOffset RetryAt { get; }

    internal GitHubRateLimitException(HttpStatusCode statusCode, DateTimeOffset retryAt)
        : base("GitHub API rate limit exceeded.", null, statusCode)
    {
        RetryAt = retryAt;
    }
}

internal sealed class GitHubUpdateCheckThrottledException : Exception
{
    internal DateTimeOffset RetryAt { get; }

    internal GitHubUpdateCheckThrottledException(DateTimeOffset retryAt)
        : base("The update check was throttled locally.")
    {
        RetryAt = retryAt;
    }
}

internal static class GitHubUpdates
{
    internal const string Releases = "https://github.com/WinterKk2/MorphCursor/releases";
    private const string Latest = "https://api.github.com/repos/WinterKk2/MorphCursor/releases/latest";
    private static readonly TimeSpan LocalCheckInterval = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan FailedCheckInterval = TimeSpan.FromMinutes(1);
    private const long MaxArchive = 256L << 20;
    private const long MaxExecutable = 400L << 20;
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(30),
        MaxResponseContentBufferSize = 1024 * 1024,
        DefaultRequestHeaders = { { "User-Agent", "MorphCursor-Updater" } }
    };

    internal static string Current => typeof(GitHubUpdates).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    internal static async Task<StableRelease> CheckAsync(CancellationToken token, string? statePath = null)
    {
        var now = DateTimeOffset.UtcNow;
        var state = statePath is null ? null : ReadCheckState(statePath);
        if (state?.NextAllowedAt > now)
            throw new GitHubUpdateCheckThrottledException(state.NextAllowedAt);

        // A failed request still gets a short local cooldown. This protects users
        // who repeatedly click the button while offline and leaves rate-limit
        // responses to GitHub's own reset timestamp below.
        WriteCheckState(statePath, now + FailedCheckInterval);
        try
        {
            using var response = await Client.GetAsync(Latest, token).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            {
                var retryAt = GetRetryAt(response, now);
                WriteCheckState(statePath, retryAt);
                throw new GitHubRateLimitException(response.StatusCode, retryAt);
            }

            response.EnsureSuccessStatusCode();
            var result = Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
            WriteCheckState(statePath, now + LocalCheckInterval);
            return result;
        }
        catch (OperationCanceledException)
        {
            // Cancellation is user-driven or the request timeout. Keep the short
            // cooldown so a repeated click cannot create a request burst.
            throw;
        }
    }

    private static DateTimeOffset GetRetryAt(HttpResponseMessage response, DateTimeOffset now)
    {
        if (response.Headers.RetryAfter?.Delta is { } delay && delay > TimeSpan.Zero)
            return now + delay;
        if (response.Headers.TryGetValues("X-RateLimit-Reset", out var values) &&
            long.TryParse(values.FirstOrDefault(), out var reset))
        {
            try
            {
                var resetAt = DateTimeOffset.FromUnixTimeSeconds(reset);
                if (resetAt > now) return resetAt;
            }
            catch (ArgumentOutOfRangeException)
            {
                // Fall through to the documented one-minute backoff.
            }
        }
        return now + TimeSpan.FromMinutes(1);
    }

    private sealed record CheckState(DateTimeOffset NextAllowedAt);
    private static readonly JsonSerializerOptions CheckStateOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static CheckState? ReadCheckState(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            return JsonSerializer.Deserialize<CheckState>(File.ReadAllText(path), CheckStateOptions);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Debug.WriteLine(ex);
            return null;
        }
    }

    private static void WriteCheckState(string? path, DateTimeOffset nextAllowedAt)
    {
        if (path is null) return;
        try
        {
            var directory = Path.GetDirectoryName(path);
            if (directory is null) return;
            Directory.CreateDirectory(directory);
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(new CheckState(nextAllowedAt)));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // An unwritable cache must never prevent a valid update check.
            Debug.WriteLine(ex);
        }
    }

    internal static StableRelease Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var release = doc.RootElement;
        string? tag = release.GetProperty("tag_name").GetString();
        if (release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean() ||
            tag is not ['v', ..] || !Version.TryParse(tag[1..], out var version) ||
            version.Build < 0 || version.Revision != -1 || tag != $"v{version}")
            throw new InvalidDataException("未找到有效的正式版。");

        var file = $"MorphCursor-{version}-windows-x64.zip";
        var assets = release.GetProperty("assets").EnumerateArray()
            .Where(asset => asset.GetProperty("name").GetString() == file).ToArray();
        if (assets.Length != 1 || assets[0].GetProperty("state").GetString() != "uploaded")
            throw new InvalidDataException("正式版缺少 Windows x64 压缩包。");
        var asset = assets[0];
        var digest = asset.TryGetProperty("digest", out var value) ? value.GetString() : null;
        var size = asset.GetProperty("size").GetInt64();
        if (size is <= 0 or > MaxArchive || digest is not { Length: 71 } ||
            !digest.StartsWith("sha256:", StringComparison.Ordinal) || !digest[7..].All(Uri.IsHexDigit))
            throw new InvalidDataException("安装包大小或 GitHub 校验信息无效。");
        var result = new StableRelease(version, size, digest[7..]);
        if (asset.GetProperty("browser_download_url").GetString() != result.Address)
            throw new InvalidDataException("安装包来源与仓库不符。");
        return result;
    }

    private static async Task<HttpResponseMessage> OpenAssetAsync(Uri uri, CancellationToken token)
    {
        for (var i = 0; i < 4; i++)
        {
            if (uri.Scheme != "https" || !uri.IsDefaultPort || uri.UserInfo.Length != 0 ||
                uri.Host is not ("github.com" or "release-assets.githubusercontent.com" or
                    "objects.githubusercontent.com" or "github-releases.githubusercontent.com"))
                throw new InvalidDataException("下载地址不属于 GitHub。");
            var response = await Client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token)
                .ConfigureAwait(false);
            if (response.StatusCode == System.Net.HttpStatusCode.OK)
                return response;
            using (response)
            {
                if ((int)response.StatusCode is < 300 or >= 400 || response.Headers.Location is not { } next)
                    throw new HttpRequestException("下载请求失败。", null, response.StatusCode);
                uri = new Uri(uri, next);
            }
        }
        throw new HttpRequestException("下载重定向次数过多。");
    }

    internal static async Task DownloadAsync(StableRelease release, string stage,
        IProgress<int> progress, CancellationToken token)
    {
        using var response = await OpenAssetAsync(new Uri(release.Address), token);
        await using var network = await response.Content.ReadAsStreamAsync(token);
        await using var archive = new FileStream(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()),
            FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 131072,
            FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        await VerifyAndStageAsync(release, network, archive, stage, progress, token);
    }

    internal static async Task VerifyAndStageAsync(StableRelease release, Stream source, Stream archive,
        string stage, IProgress<int>? progress, CancellationToken token)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[131072];
        var previous = -1;
        int count;
        while ((count = await source.ReadAsync(buffer, token)) != 0)
        {
            if (archive.Position + count > release.Size)
                throw new InvalidDataException("下载的安装包超过预期大小。");
            hash.AppendData(buffer, 0, count);
            await archive.WriteAsync(buffer.AsMemory(0, count), token);
            int percent = (int)(archive.Position * 100 / release.Size);
            if (previous != percent)
                progress?.Report(previous = percent);
        }
        if (archive.Position != release.Size ||
            !Convert.ToHexString(hash.GetHashAndReset()).Equals(release.Digest, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("安装包校验失败，已保留当前版本。");

        archive.Position = 0;
        using var zip = new ZipArchive(archive, ZipArchiveMode.Read, leaveOpen: true);
        // Only the single-file application is replaced. Never extract archive paths or run package scripts.
        var files = zip.Entries.Where(e => e.FullName == "MorphCursor/MorphCursor.exe").ToArray();
        if (files.Length != 1 || files[0].Length is <= 0 or > MaxExecutable)
            throw new InvalidDataException("压缩包中未找到唯一的 MorphCursor 主程序。");

        await using var input = files[0].Open();
        await using (var output = new FileStream(stage, FileMode.CreateNew, FileAccess.Write,
            FileShare.None, buffer.Length, FileOptions.Asynchronous))
        {
            while ((count = await input.ReadAsync(buffer, token)) != 0)
            {
                if (output.Position + count > files[0].Length)
                    throw new InvalidDataException("主程序解压长度异常。");
                await output.WriteAsync(buffer.AsMemory(0, count), token);
            }
            if (output.Position != files[0].Length)
                throw new InvalidDataException("主程序不完整。");
            output.Flush(true);
        }
        var info = FileVersionInfo.GetVersionInfo(stage);
        if (info.ProductName != "MorphCursor" || info.FileVersion != $"{release.Version}.0" ||
            info.ProductVersion?.Split('+')[0] != release.Version.ToString())
            throw new InvalidDataException("主程序版本与发布标签不一致。");
    }
}
