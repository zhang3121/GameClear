using System.Buffers;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace GameClear.Core;

public sealed class UpdateCheckResult
{
    public bool Success { get; set; }
    public bool UpdateAvailable { get; set; }
    public string Error { get; set; } = "";
    public Version CurrentVersion { get; set; } = new(0, 0, 0);
    public Version? LatestVersion { get; set; }
    public string Tag { get; set; } = "";
    public string ReleaseNotes { get; set; } = "";
    public string ReleaseUrl { get; set; } = "";
    public string AssetName { get; set; } = "";
    public string DownloadUrl { get; set; } = "";
    public long AssetSize { get; set; }
    public string ExpectedSha256 { get; set; } = "";

    public string CurrentText => FormatVersion(CurrentVersion);
    public string LatestText => LatestVersion != null ? FormatVersion(LatestVersion) : Tag;
    public static string FormatVersion(Version v) => $"v{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}";
}

/// <summary>
/// Reads the public GitHub Releases feed. GitHub is the only remote dependency;
/// an update is never downloaded unless its exact SHA-256 digest is supplied.
/// </summary>
public static class UpdateService
{
    public const string DefaultFeedUrl = "https://api.github.com/repos/zhang3121/GameClear/releases/latest";
    public const string AssetFileName = "GameClear.exe";

    public static async Task<UpdateCheckResult> CheckForUpdateAsync(Version current, string? feedUrl = null, CancellationToken cancellationToken = default)
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("GameClear-Update", $"{Math.Max(0, current.Major)}.{Math.Max(0, current.Minor)}.{Math.Max(0, current.Build)}"));
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            string requestUrl = feedUrl ?? $"{DefaultFeedUrl}?t={DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
            if (feedUrl == null)
            {
                client.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
                client.DefaultRequestHeaders.Pragma.Add(new NameValueHeaderValue("no-cache"));
            }
            using var response = await client.GetAsync(requestUrl, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return Failure(current, $"更新服务返回 HTTP {(int)response.StatusCode}");
            string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return ParseLatestRelease(json, current);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (TaskCanceledException) { return Failure(current, "检查更新超时，请检查网络后重试"); }
        catch (HttpRequestException ex) { return Failure(current, "无法连接更新服务器：" + ex.Message); }
        catch (Exception ex) { return Failure(current, "检查更新失败：" + ex.Message); }
    }

    private static UpdateCheckResult Failure(Version current, string error) => new() { Success = false, Error = error, CurrentVersion = Normalize(current) };

    public static Version Normalize(Version value) => new(Math.Max(0, value.Major), Math.Max(0, value.Minor), Math.Max(0, value.Build));

    public static Version? ParseTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        string text = tag.Trim();
        if (text.StartsWith('v') || text.StartsWith('V')) text = text[1..];
        int suffix = text.IndexOfAny(['-', '+']);
        if (suffix >= 0) text = text[..suffix];
        return Version.TryParse(text, out var parsed) ? Normalize(parsed) : null;
    }

    public static UpdateCheckResult ParseLatestRelease(string json, Version current)
    {
        var normalized = Normalize(current);
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return Failure(normalized, "更新服务返回了无法识别的数据");
            string tag = root.TryGetProperty("tag_name", out var tagElement) ? tagElement.GetString() ?? "" : "";
            var latest = ParseTag(tag);
            if (latest == null) return Failure(normalized, "最新版本的版本号无法识别");
            var result = new UpdateCheckResult
            {
                Success = true, CurrentVersion = normalized, LatestVersion = latest, Tag = tag,
                ReleaseNotes = root.TryGetProperty("body", out var body) ? body.GetString() ?? "" : "",
                ReleaseUrl = root.TryGetProperty("html_url", out var url) ? url.GetString() ?? "" : ""
            };
            bool pre = root.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True
                || root.TryGetProperty("prerelease", out var prepublish) && prepublish.ValueKind == JsonValueKind.True;
            if (pre || latest.CompareTo(normalized) <= 0) return result;
            result.UpdateAvailable = true;
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    string name = asset.TryGetProperty("name", out var nameElement) ? nameElement.GetString() ?? "" : "";
                    if (!string.Equals(name, AssetFileName, StringComparison.OrdinalIgnoreCase)) continue;
                    result.AssetName = name;
                    result.DownloadUrl = asset.TryGetProperty("browser_download_url", out var download) ? download.GetString() ?? "" : "";
                    result.AssetSize = asset.TryGetProperty("size", out var size) && size.TryGetInt64(out long bytes) ? bytes : 0;
                    string digest = asset.TryGetProperty("digest", out var digestElement) && digestElement.ValueKind == JsonValueKind.String ? digestElement.GetString() ?? "" : "";
                    if (digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                    {
                        string candidate = digest[7..].Trim().ToLowerInvariant();
                        if (IsSha256(candidate)) result.ExpectedSha256 = candidate;
                    }
                    break;
                }
            }
            return result;
        }
        catch (JsonException) { return Failure(normalized, "更新服务返回了无法识别的数据"); }
    }

    public static bool IsSha256(string hex)
    {
        if (hex.Length != 64) return false;
        foreach (char c in hex) if (!Uri.IsHexDigit(c)) return false;
        return true;
    }

    public static string ComputeSha256(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    /// <summary>Downloads to a .part file, verifies SHA-256 and only then publishes the destination.</summary>
    public static async Task<string> DownloadVerifiedAsync(UpdateCheckResult update, string destinationPath, IProgress<int>? progress = null, bool allowInsecureLoopbackForTests = false, CancellationToken cancellationToken = default)
    {
        if (!update.UpdateAvailable || string.IsNullOrWhiteSpace(update.DownloadUrl)) throw new InvalidOperationException("此更新没有可下载的安装文件");
        if (!IsSha256(update.ExpectedSha256)) throw new InvalidDataException("发布页没有提供有效的 SHA-256，已取消下载");
        bool secure = Uri.TryCreate(update.DownloadUrl, UriKind.Absolute, out var downloadUri)
            && (downloadUri.Scheme == Uri.UriSchemeHttps || (allowInsecureLoopbackForTests && downloadUri.Scheme == Uri.UriSchemeHttp && downloadUri.IsLoopback));
        if (!secure)
            throw new InvalidDataException("更新下载地址不是安全的 HTTPS 地址");
        string directory = Path.GetDirectoryName(destinationPath) ?? throw new InvalidOperationException("更新目录无效");
        Directory.CreateDirectory(directory);
        string partPath = destinationPath + ".part";
        try
        {
            Exception? lastError = null;
            for (int attempt = 1; attempt <= 4; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report(-attempt);
                try
                {
                    // A fresh handler on every attempt gives a stalled CDN address
                    // another chance to resolve/connect instead of hanging for minutes.
                    using var handler = new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(10) };
                    using var client = new HttpClient(handler) { Timeout = TimeSpan.FromMinutes(2) };
                    client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("GameClear-Update", "download"));
                    using var attemptTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    attemptTimeout.CancelAfter(TimeSpan.FromMinutes(2));
                    using var headerTimeout = CancellationTokenSource.CreateLinkedTokenSource(attemptTimeout.Token);
                    headerTimeout.CancelAfter(TimeSpan.FromSeconds(15));
                    using var response = await client.GetAsync(downloadUri, HttpCompletionOption.ResponseHeadersRead, headerTimeout.Token).ConfigureAwait(false);
                    response.EnsureSuccessStatusCode();
                    long total = response.Content.Headers.ContentLength ?? update.AssetSize;
                    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    byte[] buffer = ArrayPool<byte>.Shared.Rent(131072);
                    try
                    {
                        await using var input = await response.Content.ReadAsStreamAsync(attemptTimeout.Token).ConfigureAwait(false);
                        await using var output = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 131072, useAsync: true);
                        long received = 0;
                        int lastPercent = -1;
                        int read;
                        while (true)
                        {
                            using var stallTimeout = CancellationTokenSource.CreateLinkedTokenSource(attemptTimeout.Token);
                            stallTimeout.CancelAfter(TimeSpan.FromSeconds(15));
                            read = await input.ReadAsync(buffer.AsMemory(0, buffer.Length), stallTimeout.Token).ConfigureAwait(false);
                            if (read <= 0) break;
                            await output.WriteAsync(buffer.AsMemory(0, read), attemptTimeout.Token).ConfigureAwait(false);
                            hash.AppendData(buffer, 0, read);
                            received += read;
                            if (total > 0)
                            {
                                int percent = (int)Math.Clamp(received * 100 / total, 0, 100);
                                if (percent != lastPercent) { progress?.Report(percent); lastPercent = percent; }
                            }
                        }
                        await output.FlushAsync(attemptTimeout.Token).ConfigureAwait(false);
                        if (update.AssetSize > 0 && received != update.AssetSize)
                            throw new InvalidDataException($"下载文件大小不符：应为 {update.AssetSize} 字节，实际收到 {received} 字节");
                        string actual = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
                        if (!string.Equals(actual, update.ExpectedSha256, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("新版本的 SHA-256 校验失败，文件可能损坏或被篡改");
                    }
                    finally { ArrayPool<byte>.Shared.Return(buffer); }
                    File.Move(partPath, destinationPath, true);
                    progress?.Report(100);
                    return update.ExpectedSha256;
                }
                catch (InvalidDataException) { throw; }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    lastError = new TimeoutException("连接或下载超时");
                    AppLog.Warn($"Update download attempt {attempt} timed out");
                }
                catch (Exception ex) when (ex is HttpRequestException or IOException)
                {
                    lastError = ex;
                    AppLog.Warn($"Update download attempt {attempt} failed: {ex.Message}");
                }
                if (attempt < 4) await Task.Delay(TimeSpan.FromMilliseconds(750 * attempt), cancellationToken).ConfigureAwait(false);
            }
            throw new IOException("多次尝试后仍无法从更新服务器下载安装包：" + (lastError?.Message ?? "网络不可用"), lastError);
        }
        catch
        {
            try { if (File.Exists(partPath)) File.Delete(partPath); } catch { }
            throw;
        }
    }
}
