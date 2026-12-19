using System.Security.Cryptography;

namespace Bloxstrap.Integrations
{
    /// <summary>
    /// 自动更新里不碰网络、不碰界面的那部分逻辑：tag 解析、产物选择、校验和、临时文件管理。
    /// 单独拆出来是为了能直接跑单元测试，设置页的「立即检查更新」也复用这里的版本判断
    /// </summary>
    public static class UpdateService
    {
        /// <summary>release 里校验和清单的文件名。CI 打包时生成，一行一个产物</summary>
        public const string ChecksumAssetName = "SHA256SUMS.txt";

        /// <summary>
        /// 更新包的最小体积。镜像站有时候会返回 200 的错误页，撑死几百 KB，
        /// 直接当 exe 存下来会启动失败。lite 那份也有 12MB 左右，3MB 的底线足够低
        /// </summary>
        public const long MinimumUpdateSize = 3 * 1024 * 1024;

        /// <summary>
        /// 当前发行形态对应的 release 产物名。
        /// lite-folder 是多文件发布，没法靠复制单个 exe 更新，并到 lite 那份单文件上，更新完就变成单文件
        /// </summary>
        public static string GetAssetName(string variant) => variant switch
        {
            "full" => "Luckstrap-full.exe",
            "lite" => "Luckstrap-lite.exe",
            "lite-folder" => "Luckstrap-lite.exe",
            _ => "Luckstrap.exe"
        };

        /// <summary>
        /// 从跳转后的最终地址里取 tag。releases/latest 会 302 到 releases/tag/vX.Y.Z，
        /// 地址本身就带着版本号，不用管页面长什么样
        /// </summary>
        public static string? ExtractTagFromUri(Uri? uri)
        {
            if (uri is null)
                return null;

            Match match = Regex.Match(uri.AbsoluteUri, @"/releases/tag/(v?\d[\w.\-]*)");
            return match.Success ? match.Groups[1].Value : null;
        }

        /// <summary>
        /// 从 release 页面 HTML 里抠最新 tag。GitHub 的 tag 链接格式很固定，第一个就是最新的。
        /// 跳转地址里拿不到 tag 时的兜底（比如某些镜像会把页面地址重写成自己的落地页）
        /// </summary>
        public static string? ExtractLatestReleaseTag(string? html)
        {
            if (String.IsNullOrEmpty(html))
                return null;

            Match match = Regex.Match(html, @"/releases/tag/(v?\d[\w.\-]*)");
            return match.Success ? match.Groups[1].Value : null;
        }

        public static string BuildDownloadUrl(string repository, string tag, string assetName)
            => $"https://github.com/{repository}/releases/download/{tag}/{assetName}";

        /// <summary>镜像优先，直连兜底。空的前缀直接跳过，别拼出一个只有原地址的重复项</summary>
        public static IReadOnlyList<string> BuildDownloadUrls(IEnumerable<string> mirrors, string url)
        {
            var urls = new List<string>();

            foreach (string prefix in mirrors)
            {
                if (!String.IsNullOrEmpty(prefix))
                    urls.Add(prefix + url);
            }

            urls.Add(url);
            return urls;
        }

        /// <summary>日志里显示的来源名：走了镜像就写镜像域名，没走就是 direct</summary>
        public static string GetSourceName(string url, string originalUrl)
        {
            if (url == originalUrl)
                return "direct";

            return Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) ? uri.Host : "mirror";
        }

        /// <summary>
        /// 解析 SHA256SUMS.txt。每行 "hash  filename" 或 "hash *filename"（sha256sum 的二进制标记），
        /// # 开头是注释，空行跳过。格式不对的行忽略，不因为一行坏数据把整份清单作废
        /// </summary>
        public static Dictionary<string, string> ParseChecksums(string? text)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            if (String.IsNullOrEmpty(text))
                return result;

            foreach (string rawLine in text.Split('\n'))
            {
                string line = rawLine.Trim();

                if (line.Length == 0 || line.StartsWith('#'))
                    continue;

                int split = line.IndexOfAny(new[] { ' ', '\t' });

                if (split <= 0)
                    continue;

                string hash = line[..split].Trim().ToLowerInvariant();
                string name = line[(split + 1)..].Trim().TrimStart('*').Trim();

                // 只收 64 位十六进制的 SHA-256
                if (hash.Length != 64 || !hash.All(Uri.IsHexDigit))
                    continue;

                if (name.Length == 0)
                    continue;

                // 清单里就算写了路径，也只按文件名匹配，避免 ../ 之类的东西混进来
                result[Path.GetFileName(name)] = hash;
            }

            return result;
        }

        public static string? FindChecksum(Dictionary<string, string>? checksums, string assetName)
        {
            if (checksums is null || String.IsNullOrEmpty(assetName))
                return null;

            return checksums.TryGetValue(assetName, out string? hash) ? hash : null;
        }

        public static string ComputeSha256(string path)
        {
            using FileStream stream = File.OpenRead(path);
            using SHA256 sha = SHA256.Create();
            return Convert.ToHexString(sha.ComputeHash(stream)).ToLowerInvariant();
        }

        public static bool VerifyChecksum(string path, string? expectedHash)
        {
            if (String.IsNullOrEmpty(expectedHash) || !File.Exists(path))
                return false;

            return String.Equals(ComputeSha256(path), expectedHash.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 已经下好的更新包能不能直接用：体积够大，且在有校验和的时候哈希对得上。
        /// 老版本 release 没有 SHA256SUMS.txt，这时只能退回体积校验
        /// </summary>
        public static bool IsUsableUpdateFile(string path, string? expectedHash = null)
        {
            try
            {
                if (!File.Exists(path))
                    return false;

                if (new FileInfo(path).Length < MinimumUpdateSize)
                    return false;

                if (!String.IsNullOrEmpty(expectedHash))
                    return VerifyChecksum(path, expectedHash);

                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 清掉 TempUpdates 里和本次更新无关的旧包、半截的 .part。
        /// 只动 Luckstrap 开头的文件，目录里别的东西不碰
        /// </summary>
        public static int CleanupStaleDownloads(string directory, string keepFileName)
        {
            if (!Directory.Exists(directory))
                return 0;

            int removed = 0;

            foreach (string file in Directory.GetFiles(directory))
            {
                string name = Path.GetFileName(file);

                if (String.Equals(name, keepFileName, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!name.StartsWith("Luckstrap", StringComparison.OrdinalIgnoreCase))
                    continue;

                try
                {
                    File.Delete(file);
                    removed++;
                }
                catch
                {
                    // 被占用或者没权限就算了，下次启动再清
                }
            }

            return removed;
        }
    }
}
