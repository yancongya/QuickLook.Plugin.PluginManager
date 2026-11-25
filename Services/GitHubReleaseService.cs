using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using QuickLook.Plugin.PluginManager.Models;

namespace QuickLook.Plugin.PluginManager.Services
{
    public sealed class GitHubApiException : Exception
    {
        public bool IsRateLimited { get; set; }

        public GitHubApiException(string message, bool isRateLimited = false) : base(message)
        {
            IsRateLimited = isRateLimited;
        }
    }

    public sealed class GitHubReleaseService
    {
        private static readonly HttpClient Http = HttpHelper.CreateClient(TimeSpan.FromSeconds(30));
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, CachedRelease> Cache
            = new System.Collections.Concurrent.ConcurrentDictionary<string, CachedRelease>(StringComparer.OrdinalIgnoreCase);
        private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(15);
        private static bool _diskLoaded;
        private static readonly object DiskLock = new object();

        private sealed class CachedRelease
        {
            public GitHubRelease Release { get; set; }
            public DateTime CachedAtUtc { get; set; }
        }

        private static string DiskCachePath
        {
            get
            {
                var root = DataRootResolver.DataRoot;
                if (string.IsNullOrWhiteSpace(root))
                    root = Path.Combine(Path.GetTempPath(), "QuickLook.PluginManager");
                return Path.Combine(root, "PluginManager", "release-cache.json");
            }
        }

        private static void EnsureDiskCacheLoaded()
        {
            if (_diskLoaded) return;
            lock (DiskLock)
            {
                if (_diskLoaded) return;
                _diskLoaded = true;
                try
                {
                    if (!File.Exists(DiskCachePath)) return;
                    var json = File.ReadAllText(DiskCachePath, System.Text.Encoding.UTF8);
                    var dict = Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, CachedRelease>>(json);
                    if (dict == null) return;
                    var now = DateTime.UtcNow;
                    foreach (var kv in dict)
                    {
                        if (kv.Value != null && now - kv.Value.CachedAtUtc < CacheTtl)
                            Cache[kv.Key] = kv.Value;
                    }
                }
                catch { }
            }
        }

        private static void SaveDiskCache()
        {
            try
            {
                var dir = Path.GetDirectoryName(DiskCachePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var snapshot = Cache.ToDictionary(k => k.Key, v => v.Value, StringComparer.OrdinalIgnoreCase);
                File.WriteAllText(DiskCachePath, Newtonsoft.Json.JsonConvert.SerializeObject(snapshot), new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        /// <summary>
        /// 轻量检查最新版本：优先走 github.com Web 跳转，不消耗 api.github.com 60次/小时配额。
        /// </summary>
        public async Task<GitHubRelease> CheckLatestTagAsync(string repoUrl, CancellationToken cancellationToken, bool forceRefresh = false)
        {
            var slug = ParseRepoSlug(repoUrl);
            if (string.IsNullOrWhiteSpace(slug))
                throw new GitHubApiException("Not a GitHub repository URL.");

            EnsureDiskCacheLoaded();
            if (!forceRefresh && Cache.TryGetValue(slug, out var hit)
                && DateTime.UtcNow - hit.CachedAtUtc < CacheTtl)
                return hit.Release;

            var webRel = await GetLatestViaWebAsync(slug, includeAssets: false, cancellationToken).ConfigureAwait(false);
            if (webRel != null)
            {
                Cache[slug] = new CachedRelease { Release = webRel, CachedAtUtc = DateTime.UtcNow };
                SaveDiskCache();
                return webRel;
            }

            return await GetLatestAsync(repoUrl, cancellationToken, forceRefresh).ConfigureAwait(false);
        }

        public async Task<GitHubRelease> GetLatestAsync(string repoUrl, CancellationToken cancellationToken, bool forceRefresh = false)
        {
            var slug = ParseRepoSlug(repoUrl);
            if (string.IsNullOrWhiteSpace(slug))
                throw new GitHubApiException("Not a GitHub repository URL.");

            EnsureDiskCacheLoaded();
            if (!forceRefresh && Cache.TryGetValue(slug, out var hit)
                && DateTime.UtcNow - hit.CachedAtUtc < CacheTtl
                && (hit.Release == null || hit.Release.Assets.Count > 0 || string.IsNullOrEmpty(hit.Release.TagName)))
                return hit.Release;

            var apiUrl = "https://api.github.com/repos/" + slug + "/releases/latest";
            try
            {
                using (var request = new HttpRequestMessage(HttpMethod.Get, apiUrl))
                {
                    request.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");
                    request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");
                    using (var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead,
                               cancellationToken).ConfigureAwait(false))
                    {
                        if (IsRateLimited(response))
                        {
                            var fallback = await GetLatestViaWebAsync(slug, includeAssets: true, cancellationToken).ConfigureAwait(false);
                            if (fallback != null)
                            {
                                Cache[slug] = new CachedRelease { Release = fallback, CachedAtUtc = DateTime.UtcNow };
                                SaveDiskCache();
                                return fallback;
                            }
                            throw new GitHubApiException("GitHub API rate limit reached.", true);
                        }
                        if (response.StatusCode == HttpStatusCode.NotFound)
                            throw new GitHubApiException("This repository has no published release.");
                        response.EnsureSuccessStatusCode();

                        var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                        var root = JObject.Parse(json);
                        var release = new GitHubRelease
                        {
                            TagName = (string)root["tag_name"],
                            HtmlUrl = (string)root["html_url"]
                        };

                        var assets = root["assets"] as JArray;
                        if (assets != null)
                        {
                            foreach (var item in assets.OfType<JObject>())
                            {
                                var name = (string)item["name"];
                                var url = (string)item["browser_download_url"];
                                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url)) continue;
                                release.Assets.Add(new ReleaseAsset
                                {
                                    Name = name,
                                    DownloadUrl = url,
                                    Size = item["size"] != null ? (long)item["size"] : 0,
                                    Digest = (string)item["digest"]
                                });
                            }
                        }
                        Cache[slug] = new CachedRelease { Release = release, CachedAtUtc = DateTime.UtcNow };
                        SaveDiskCache();
                        return release;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (GitHubApiException)
            {
                throw;
            }
            catch
            {
                var fallback = await GetLatestViaWebAsync(slug, includeAssets: true, cancellationToken).ConfigureAwait(false);
                if (fallback != null)
                {
                    Cache[slug] = new CachedRelease { Release = fallback, CachedAtUtc = DateTime.UtcNow };
                    SaveDiskCache();
                    return fallback;
                }
                throw;
            }
        }

        public static string ParseRepoSlug(string repoUrl)
        {
            if (string.IsNullOrWhiteSpace(repoUrl)) return null;
            try
            {
                var uri = new Uri(repoUrl);
                if (!string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase)) return null;
                var segments = uri.AbsolutePath.Trim('/').Split('/');
                if (segments.Length < 2) return null;
                var owner = segments[0];
                var repo = segments[1];
                if (repo.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
                    repo = repo.Substring(0, repo.Length - 4);
                if (string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(repo)) return null;
                return owner + "/" + repo;
            }
            catch
            {
                return null;
            }
        }

        public static ReleaseAsset SelectAsset(GitHubRelease release, string expectedNamespace, out string reason)
        {
            reason = null;
            if (release == null || release.Assets == null || release.Assets.Count == 0)
            {
                reason = "The release has no assets.";
                return null;
            }

            var candidates = release.Assets
                .Where(a => !string.IsNullOrWhiteSpace(a.Name)
                            && a.Name.EndsWith(".qlplugin", StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (candidates.Count == 0)
            {
                reason = "The release has no .qlplugin asset.";
                return null;
            }
            if (candidates.Count == 1) return candidates[0];

            if (!string.IsNullOrWhiteSpace(expectedNamespace))
            {
                var exact = expectedNamespace + ".qlplugin";
                var match = candidates.FirstOrDefault(a =>
                    string.Equals(a.Name, exact, StringComparison.OrdinalIgnoreCase));
                if (match != null) return match;

                var expected = Models.CatalogEntry.NormalizeName(expectedNamespace);
                match = candidates.FirstOrDefault(a =>
                    Models.CatalogEntry.NormalizeName(Path.GetFileNameWithoutExtension(a.Name)) == expected);
                if (match != null) return match;

                match = candidates.FirstOrDefault(a =>
                    Models.CatalogEntry.NormalizeName(Path.GetFileNameWithoutExtension(a.Name)).Contains(expected));
                if (match != null) return match;
            }

            reason = "Multiple .qlplugin assets found: " + string.Join(", ", candidates.Select(a => a.Name));
            return null;
        }

        public async Task<string> DownloadAsync(ReleaseAsset asset, string destinationDirectory,
            IProgress<double> progress, CancellationToken cancellationToken)
        {
            if (asset == null) throw new ArgumentNullException(nameof(asset));
            if (string.IsNullOrWhiteSpace(asset.DownloadUrl))
                throw new GitHubApiException("Asset has no download URL.");
            if (asset.Size > 200L * 1024 * 1024)
                throw new GitHubApiException("Asset is larger than 200 MB.");

            var fileName = Path.GetFileName(asset.Name);
            if (string.IsNullOrWhiteSpace(fileName) || fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new GitHubApiException("Asset has an invalid file name.");
            if (string.Equals(fileName, ".", StringComparison.Ordinal) || string.Equals(fileName, "..", StringComparison.Ordinal))
                throw new GitHubApiException("Asset has an invalid file name.");

            Directory.CreateDirectory(destinationDirectory);
            var target = Path.Combine(destinationDirectory, fileName);
            if (File.Exists(target))
            {
                var stem = Path.GetFileNameWithoutExtension(fileName);
                var ext = Path.GetExtension(fileName);
                var index = 1;
                while (File.Exists(target))
                {
                    target = Path.Combine(destinationDirectory, stem + "-" + index.ToString(CultureInfo.InvariantCulture) + ext);
                    index++;
                }
            }

            var downloadUrls = new List<string> { asset.DownloadUrl };
            if (asset.DownloadUrl.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase))
            {
                downloadUrls.Add("https://ghfast.top/" + asset.DownloadUrl);
                downloadUrls.Add("https://gh-proxy.com/" + asset.DownloadUrl);
            }

            Exception lastErr = null;
            foreach (var url in downloadUrls)
            {
                try
                {
                    using (var request = new HttpRequestMessage(HttpMethod.Get, url))
                    using (var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead,
                               cancellationToken).ConfigureAwait(false))
                    {
                        if (IsRateLimited(response))
                            throw new GitHubApiException("GitHub download rate limit reached.", true);
                        response.EnsureSuccessStatusCode();

                        var total = response.Content.Headers.ContentLength ?? asset.Size;
                        if (total > 200L * 1024 * 1024)
                            throw new GitHubApiException("Asset is larger than 200 MB.");

                        try
                        {
                            using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                            using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                            {
                                var buffer = new byte[81920];
                                long readTotal = 0;
                                int read;
                                while ((read = await input.ReadAsync(buffer, 0, buffer.Length, cancellationToken)
                                           .ConfigureAwait(false)) > 0)
                                {
                                    await output.WriteAsync(buffer, 0, read, cancellationToken).ConfigureAwait(false);
                                    readTotal += read;
                                    if (readTotal > 200L * 1024 * 1024)
                                        throw new GitHubApiException("Asset is larger than 200 MB.");
                                    if (total > 0 && progress != null)
                                        progress.Report(Math.Min(100.0, readTotal * 100.0 / total));
                                }
                            }
                        }
                        catch
                        {
                            TryDelete(target);
                            throw;
                        }
                    }

                    lastErr = null;
                    break;
                }
                catch (OperationCanceledException)
                {
                    TryDelete(target);
                    throw;
                }
                catch (GitHubApiException)
                {
                    TryDelete(target);
                    throw;
                }
                catch (Exception ex)
                {
                    TryDelete(target);
                    Log("Download fail " + url + " -> " + HttpHelper.Describe(ex));
                    lastErr = ex;
                }
            }

            if (lastErr != null) throw lastErr;

            if (!SafeArchive.VerifySha256(target, asset.Digest))
            {
                TryDelete(target);
                throw new GitHubApiException("SHA-256 digest does not match.");
            }

            if (progress != null) progress.Report(100.0);
            return target;
        }

        private static void Log(string message)
        {
            try
            {
                var root = DataRootResolver.DataRoot;
                if (string.IsNullOrWhiteSpace(root))
                    root = Path.Combine(Path.GetTempPath(), "QuickLook.PluginManager");
                var path = Path.Combine(root, "PluginManager", "manager.log");
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                if (File.Exists(path) && new FileInfo(path).Length > 512 * 1024)
                    File.WriteAllText(path, "", new System.Text.UTF8Encoding(false));
                File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + message + Environment.NewLine,
                    new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        private static async Task<GitHubRelease> GetLatestViaWebAsync(string slug, bool includeAssets, CancellationToken cancellationToken)
        {
            var webLatestUrls = new[]
            {
                "https://github.com/" + slug + "/releases/latest",
                "https://ghfast.top/https://github.com/" + slug + "/releases/latest",
                "https://gh-proxy.com/https://github.com/" + slug + "/releases/latest"
            };

            foreach (var latestUrl in webLatestUrls)
            {
                try
                {
                    string finalUri = null;
                    using (var req = new HttpRequestMessage(HttpMethod.Get, latestUrl))
                    using (var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
                    {
                        if (!resp.IsSuccessStatusCode)
                        {
                            Log("WebLatest HTTP " + (int)resp.StatusCode + " " + latestUrl);
                            continue;
                        }
                        finalUri = resp.RequestMessage?.RequestUri?.ToString();
                    }

                    if (string.IsNullOrWhiteSpace(finalUri)) continue;
                    var marker = "/releases/tag/";
                    var idx = finalUri.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                    if (idx < 0)
                    {
                        Log("WebLatest no tag (no release): " + finalUri);
                        return new GitHubRelease { TagName = "", HtmlUrl = finalUri };
                    }

                    var tag = Uri.UnescapeDataString(finalUri.Substring(idx + marker.Length).Split('?', '#')[0].Trim('/'));
                    if (string.IsNullOrWhiteSpace(tag)) continue;

                    var release = new GitHubRelease
                    {
                        TagName = tag,
                        HtmlUrl = "https://github.com/" + slug + "/releases/tag/" + Uri.EscapeDataString(tag)
                    };

                    if (includeAssets)
                    {
                        var assetsUrls = new[]
                        {
                            "https://github.com/" + slug + "/releases/expanded_assets/" + Uri.EscapeDataString(tag),
                            "https://ghfast.top/https://github.com/" + slug + "/releases/expanded_assets/" + Uri.EscapeDataString(tag),
                            "https://gh-proxy.com/https://github.com/" + slug + "/releases/expanded_assets/" + Uri.EscapeDataString(tag)
                        };
                        foreach (var assetsUrl in assetsUrls)
                        {
                            try
                            {
                                using (var req2 = new HttpRequestMessage(HttpMethod.Get, assetsUrl))
                                using (var resp2 = await Http.SendAsync(req2, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
                                {
                                    if (!resp2.IsSuccessStatusCode) continue;
                                    var html = await resp2.Content.ReadAsStringAsync().ConfigureAwait(false);
                                    var matches = System.Text.RegularExpressions.Regex.Matches(
                                        html,
                                        @"href=""([^""]*/releases/download/[^""]+\.qlplugin)""",
                                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                                    foreach (System.Text.RegularExpressions.Match m in matches)
                                    {
                                        var relPath = m.Groups[1].Value;
                                        var dlIdx = relPath.IndexOf("/" + slug + "/releases/download/", StringComparison.OrdinalIgnoreCase);
                                        var cleanRel = dlIdx >= 0 ? relPath.Substring(dlIdx) : relPath;
                                        var fullUrl = cleanRel.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                                            ? cleanRel
                                            : "https://github.com" + cleanRel;
                                        if (!seen.Add(fullUrl)) continue;
                                        var fileName = Path.GetFileName(new Uri(fullUrl).LocalPath);
                                        release.Assets.Add(new ReleaseAsset
                                        {
                                            Name = Uri.UnescapeDataString(fileName),
                                            DownloadUrl = fullUrl
                                        });
                                    }
                                    if (release.Assets.Count > 0) break;
                                }
                            }
                            catch (OperationCanceledException) { throw; }
                            catch (Exception ex2)
                            {
                                Log("ExpandedAssets fail " + assetsUrl + " -> " + HttpHelper.Describe(ex2));
                            }
                        }
                    }

                    return release;
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    Log("WebLatest fail " + latestUrl + " -> " + HttpHelper.Describe(ex));
                }
            }
            return null;
        }

        private static bool IsRateLimited(HttpResponseMessage response)
        {
            if (response.StatusCode != (HttpStatusCode)403 && response.StatusCode != (HttpStatusCode)429)
                return false;
            IEnumerable<string> values;
            if (response.Headers.TryGetValues("X-RateLimit-Remaining", out values))
            {
                var value = values.FirstOrDefault();
                if (string.Equals(value, "0", StringComparison.Ordinal)) return true;
            }
            return response.StatusCode == (HttpStatusCode)429;
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
            }
        }
    }
}
