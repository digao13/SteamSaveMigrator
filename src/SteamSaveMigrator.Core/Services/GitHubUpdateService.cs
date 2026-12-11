using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SteamSaveMigrator.Core.Services;

/// <summary>
/// Informações detalhadas de uma Release publicada no GitHub.
/// </summary>
public class GitHubReleaseInfo
{
    public string TagName { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ReleaseNotes { get; set; } = string.Empty;
    public string HtmlUrl { get; set; } = string.Empty;
    public string SetupDownloadUrl { get; set; } = string.Empty;
    public string SetupFileName { get; set; } = string.Empty;
    public long SetupFileSize { get; set; }
    public string PortableDownloadUrl { get; set; } = string.Empty;
    public DateTimeOffset? PublishedAt { get; set; }
    public bool IsNewer { get; set; }
}

/// <summary>
/// Resultado da verificação de atualizações no GitHub.
/// </summary>
public class UpdateCheckResult
{
    public bool Success { get; set; }
    public bool IsUpdateAvailable { get; set; }
    public string CurrentVersion { get; set; } = string.Empty;
    public GitHubReleaseInfo? LatestRelease { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
}

/// <summary>
/// Serviço responsável por verificar, baixar e iniciar atualizações automáticas
/// a partir das Releases do repositório oficial no GitHub (digao13/SteamSaveMigrator).
/// </summary>
public class GitHubUpdateService
{
    public const string DefaultOwner = "digao13";
    public const string DefaultRepo = "SteamSaveMigrator";

    private readonly string _owner;
    private readonly string _repo;
    private readonly HttpClient _httpClient;

    public GitHubUpdateService(string owner = DefaultOwner, string repo = DefaultRepo, HttpClient? httpClient = null)
    {
        _owner = owner;
        _repo = repo;
        _httpClient = httpClient ?? CreateDefaultHttpClient();
    }

    private static HttpClient CreateDefaultHttpClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(25)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SteamSaveMigrator-Updater/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    /// <summary>
    /// Normaliza uma string de versão removendo prefixo 'v'/'V' e sufixos de pré-lançamento (ex: '-beta').
    /// </summary>
    public static string NormalizeVersionString(string? version)
    {
        if (string.IsNullOrWhiteSpace(version)) return "0.0.0";
        var cleaned = version.Trim().TrimStart('v', 'V');
        var dashIndex = cleaned.IndexOf('-');
        if (dashIndex >= 0)
        {
            cleaned = cleaned[..dashIndex];
        }
        var plusIndex = cleaned.IndexOf('+');
        if (plusIndex >= 0)
        {
            cleaned = cleaned[..plusIndex];
        }
        return cleaned.Trim();
    }

    private sealed class GitHubUpdateCacheEntry
    {
        public string ETag { get; set; } = string.Empty;
        public GitHubReleaseInfo? Release { get; set; }
        public DateTimeOffset CachedAtUtc { get; set; }
    }

    private GitHubUpdateCacheEntry? _cachedEntry;

    /// <summary>
    /// Compara duas versões semânticas e retorna true se <paramref name="latestVersion"/> for mais recente que <paramref name="currentVersion"/>.
    /// </summary>
    public static bool IsNewerVersion(string? currentVersion, string? latestVersion)
    {
        var curNorm = NormalizeVersionString(currentVersion);
        var latNorm = NormalizeVersionString(latestVersion);

        if (Version.TryParse(curNorm, out var curVer) && Version.TryParse(latNorm, out var latVer))
        {
            // Normaliza Build/Revision indefinidos (-1) para 0
            var c = new Version(curVer.Major, Math.Max(0, curVer.Minor), Math.Max(0, curVer.Build), Math.Max(0, curVer.Revision));
            var l = new Version(latVer.Major, Math.Max(0, latVer.Minor), Math.Max(0, latVer.Build), Math.Max(0, latVer.Revision));
            return l > c;
        }

        return false;
    }

    /// <summary>
    /// Consulta a API do GitHub para verificar se há uma versão mais recente disponível.
    /// </summary>
    public async Task<UpdateCheckResult> CheckForUpdatesAsync(string currentVersion, CancellationToken cancellationToken = default)
    {
        var result = new UpdateCheckResult
        {
            CurrentVersion = NormalizeVersionString(currentVersion)
        };

        try
        {
            var url = $"https://api.github.com/repos/{_owner}/{_repo}/releases/latest";
            var cached = _cachedEntry ?? LoadCache();

            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (!string.IsNullOrWhiteSpace(cached?.ETag))
            {
                request.Headers.TryAddWithoutValidation("If-None-Match", cached.ETag);
            }

            using var response = await _httpClient.SendAsync(request, cancellationToken);

            if (response.StatusCode == System.Net.HttpStatusCode.NotModified && cached?.Release != null)
            {
                var isNewerFromCache = IsNewerVersion(currentVersion, cached.Release.Version);
                result.Success = true;
                result.IsUpdateAvailable = isNewerFromCache;
                result.LatestRelease = CloneReleaseWithIsNewer(cached.Release, isNewerFromCache);
                return result;
            }

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                result.Success = true;
                result.IsUpdateAvailable = false;
                result.ErrorMessage = "Nenhuma release publicada encontrada no GitHub.";
                return result;
            }

            if (response.StatusCode == System.Net.HttpStatusCode.Forbidden || response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            {
                var fallbackResult = await TryCheckViaWebRedirectAsync(currentVersion, cancellationToken);
                if (fallbackResult != null)
                {
                    return fallbackResult;
                }

                if (cached?.Release != null)
                {
                    var cachedIsNewer = IsNewerVersion(currentVersion, cached.Release.Version);
                    return new UpdateCheckResult
                    {
                        Success = true,
                        CurrentVersion = result.CurrentVersion,
                        IsUpdateAvailable = cachedIsNewer,
                        LatestRelease = CloneReleaseWithIsNewer(cached.Release, cachedIsNewer)
                    };
                }

                result.Success = false;
                result.ErrorMessage = "Limite de requisições da API do GitHub atingido. Tente novamente em alguns minutos.";
                return result;
            }

            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var tagName = root.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() ?? string.Empty : string.Empty;
            var title = root.TryGetProperty("name", out var nameProp) ? nameProp.GetString() ?? tagName : tagName;
            var body = root.TryGetProperty("body", out var bodyProp) ? bodyProp.GetString() ?? string.Empty : string.Empty;
            var htmlUrl = root.TryGetProperty("html_url", out var htmlProp) ? htmlProp.GetString() ?? string.Empty : string.Empty;

            DateTimeOffset? publishedAt = null;
            if (root.TryGetProperty("published_at", out var pubProp) && pubProp.ValueKind == JsonValueKind.String)
            {
                if (DateTimeOffset.TryParse(pubProp.GetString(), out var parsedDate))
                {
                    publishedAt = parsedDate;
                }
            }

            string setupUrl = string.Empty;
            string setupName = string.Empty;
            long setupSize = 0;
            string portableUrl = string.Empty;

            if (root.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assetsProp.EnumerateArray())
                {
                    var assetName = asset.TryGetProperty("name", out var aName) ? aName.GetString() ?? string.Empty : string.Empty;
                    var downloadUrl = asset.TryGetProperty("browser_download_url", out var aUrl) ? aUrl.GetString() ?? string.Empty : string.Empty;
                    var size = asset.TryGetProperty("size", out var aSize) && aSize.TryGetInt64(out var s) ? s : 0;

                    if (assetName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        setupUrl = downloadUrl;
                        setupName = assetName;
                        setupSize = size;
                    }
                    else if (assetName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        portableUrl = downloadUrl;
                    }
                }
            }

            var latestVersion = NormalizeVersionString(tagName);
            var isNewer = IsNewerVersion(currentVersion, latestVersion);

            if (string.IsNullOrWhiteSpace(body))
            {
                body = await FetchReleaseNotesFromRepoAsync(tagName, cancellationToken) ?? string.Empty;
            }

            result.Success = true;
            result.IsUpdateAvailable = isNewer;
            result.LatestRelease = new GitHubReleaseInfo
            {
                TagName = tagName,
                Version = latestVersion,
                Title = string.IsNullOrWhiteSpace(title) ? $"Versão {latestVersion}" : title,
                ReleaseNotes = body,
                HtmlUrl = htmlUrl,
                SetupDownloadUrl = setupUrl,
                SetupFileName = setupName,
                SetupFileSize = setupSize,
                PortableDownloadUrl = portableUrl,
                PublishedAt = publishedAt,
                IsNewer = isNewer
            };

            var etag = response.Headers.ETag?.Tag ?? (response.Headers.TryGetValues("ETag", out var vals) ? vals.FirstOrDefault() : null);
            var newCache = new GitHubUpdateCacheEntry
            {
                ETag = etag ?? string.Empty,
                Release = result.LatestRelease,
                CachedAtUtc = DateTimeOffset.UtcNow
            };

            _cachedEntry = newCache;
            SaveCache(newCache);
        }
        catch (TaskCanceledException)
        {
            result.Success = false;
            result.ErrorMessage = "Tempo limite excedido ao verificar atualizações no GitHub.";
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.ErrorMessage = $"Erro ao verificar atualizações: {ex.Message}";
        }

        return result;
    }

    private async Task<UpdateCheckResult?> TryCheckViaWebRedirectAsync(string currentVersion, CancellationToken cancellationToken)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"https://github.com/{_owner}/{_repo}/releases/latest");
            using var resp = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

            var finalPath = resp.RequestMessage?.RequestUri?.AbsolutePath ?? string.Empty;
            const string marker = "/releases/tag/";
            var idx = finalPath.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
            {
                return null;
            }

            var tagName = finalPath.Substring(idx + marker.Length).Trim('/');
            if (string.IsNullOrWhiteSpace(tagName) || string.Equals(tagName, "latest", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var latestVersion = NormalizeVersionString(tagName);
            var isNewer = IsNewerVersion(currentVersion, latestVersion);
            var fetchedNotes = await FetchReleaseNotesFromRepoAsync(tagName, cancellationToken);

            return new UpdateCheckResult
            {
                Success = true,
                CurrentVersion = NormalizeVersionString(currentVersion),
                IsUpdateAvailable = isNewer,
                LatestRelease = new GitHubReleaseInfo
                {
                    TagName = tagName,
                    Version = latestVersion,
                    Title = $"Versão {latestVersion}",
                    HtmlUrl = $"https://github.com/{_owner}/{_repo}/releases/tag/{tagName}",
                    SetupFileName = $"SteamSaveMigrator_{tagName}_Setup.exe",
                    SetupDownloadUrl = $"https://github.com/{_owner}/{_repo}/releases/download/{tagName}/SteamSaveMigrator_{tagName}_Setup.exe",
                    PortableDownloadUrl = $"https://github.com/{_owner}/{_repo}/releases/download/{tagName}/SteamSaveMigrator_{tagName}_Portable.zip",
                    ReleaseNotes = string.IsNullOrWhiteSpace(fetchedNotes)
                        ? "Consulte as notas da versão na página oficial do GitHub."
                        : fetchedNotes,
                    IsNewer = isNewer
                }
            };
        }
        catch
        {
            return null;
        }
    }

    private static GitHubReleaseInfo CloneReleaseWithIsNewer(GitHubReleaseInfo source, bool isNewer)
    {
        return new GitHubReleaseInfo
        {
            TagName = source.TagName,
            Version = source.Version,
            Title = source.Title,
            ReleaseNotes = source.ReleaseNotes,
            HtmlUrl = source.HtmlUrl,
            SetupDownloadUrl = source.SetupDownloadUrl,
            SetupFileName = source.SetupFileName,
            SetupFileSize = source.SetupFileSize,
            PortableDownloadUrl = source.PortableDownloadUrl,
            PublishedAt = source.PublishedAt,
            IsNewer = isNewer
        };
    }

    private static string GetCacheFilePath()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SteamSaveMigrator",
            "github_update_cache.json");
    }

    private GitHubUpdateCacheEntry? LoadCache()
    {
        try
        {
            var path = GetCacheFilePath();
            if (!File.Exists(path))
            {
                return null;
            }

            var json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            return System.Text.Json.JsonSerializer.Deserialize<GitHubUpdateCacheEntry>(json);
        }
        catch
        {
            return null;
        }
    }

    private void SaveCache(GitHubUpdateCacheEntry entry)
    {
        try
        {
            var path = GetCacheFilePath();
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var json = System.Text.Json.JsonSerializer.Serialize(entry, new System.Text.Json.JsonSerializerOptions
            {
                WriteIndented = true
            });

            File.WriteAllText(path, json);
        }
        catch
        {
            // Cache opcional: falhas são ignoradas silenciosamente.
        }
    }

    /// <summary>
    /// Limpa instaladores antigos baixados anteriormente na pasta temporária.
    /// </summary>
    public static string GetUpdatesTempDirectory()
    {
        var dir = Path.Combine(Path.GetTempPath(), "SteamSaveMigrator_Updates");
        if (!Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }
        return dir;
    }

    public static void CleanupOldDownloads()
    {
        try
        {
            var dir = GetUpdatesTempDirectory();
            foreach (var file in Directory.GetFiles(dir))
            {
                try { File.Delete(file); } catch { }
            }
        }
        catch { }
    }

    /// <summary>
    /// Faz o download do instalador (.exe) da release com relatório de progresso (0 a 100).
    /// </summary>
    public async Task<string> DownloadUpdateAsync(
        GitHubReleaseInfo release,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (release == null || string.IsNullOrWhiteSpace(release.SetupDownloadUrl))
        {
            throw new InvalidOperationException("Nenhum instalador (.exe) encontrado nesta release do GitHub.");
        }

        CleanupOldDownloads();

        var updatesDir = GetUpdatesTempDirectory();
        var fileName = string.IsNullOrWhiteSpace(release.SetupFileName)
            ? $"SteamSaveMigrator_v{release.Version}_Setup.exe"
            : release.SetupFileName;
        var destinationPath = Path.Combine(updatesDir, fileName);

        using var downloadClient = CreateDefaultHttpClient();
        downloadClient.Timeout = TimeSpan.FromMinutes(10);

        using var response = await downloadClient.GetAsync(release.SetupDownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        var totalBytes = response.Content.Headers.ContentLength ?? release.SetupFileSize;

        await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var fileStream = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);

        var buffer = new byte[81920];
        long totalRead = 0;
        int bytesRead;

        while ((bytesRead = await contentStream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
        {
            await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
            totalRead += bytesRead;

            if (totalBytes > 0)
            {
                progress?.Report(Math.Min(100.0, (double)totalRead / totalBytes * 100.0));
            }
        }

        progress?.Report(100.0);
        return destinationPath;
    }

    /// <summary>
    /// Inicia o instalador Inno Setup baixado para aplicar a atualização.
    /// </summary>
    public static bool LaunchInstaller(string installerPath, bool silent = false)
    {
        if (string.IsNullOrWhiteSpace(installerPath) || !File.Exists(installerPath))
        {
            throw new FileNotFoundException("Arquivo de instalação não encontrado.", installerPath);
        }

        var args = silent
            ? "/SILENT /SUPPRESSMSGBOXES /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS"
            : "/CLOSEAPPLICATIONS /RESTARTAPPLICATIONS";

        var psi = new ProcessStartInfo
        {
            FileName = installerPath,
            Arguments = args,
            UseShellExecute = true
        };

        var proc = Process.Start(psi);
        return proc != null;
    }

    private async Task<string?> FetchReleaseNotesFromRepoAsync(string tagName, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(tagName)) return null;

        var normalizedTag = tagName.StartsWith("v", StringComparison.OrdinalIgnoreCase)
            ? tagName
            : $"v{tagName}";
        var fileName = Uri.EscapeDataString($"RELEASE_NOTES_{normalizedTag}.md");
        var candidates = new[]
        {
            $"https://raw.githubusercontent.com/{_owner}/{_repo}/main/{fileName}",
            $"https://raw.githubusercontent.com/{_owner}/{_repo}/{Uri.EscapeDataString(tagName)}/{fileName}"
        };

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

        foreach (var url in candidates)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, url);
                using var resp = await _httpClient.SendAsync(req, timeoutCts.Token);
                if (!resp.IsSuccessStatusCode) continue;

                var content = await resp.Content.ReadAsStringAsync(timeoutCts.Token);
                if (!string.IsNullOrWhiteSpace(content))
                {
                    return content.Trim();
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // Ignora falhas individuais de fallback
            }
        }

        return null;
    }
}
