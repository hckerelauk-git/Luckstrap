using Bloxstrap.AppData;
using System.ComponentModel;

namespace Bloxstrap
{
    static class Utilities
    {
        private static readonly Regex GamesUrlRegex = new(@"games/(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex PlaceIdRegex = new(@"placeId=(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex DigitsRegex = new(@"^\d+$", RegexOptions.Compiled);

        /// <summary>
        /// 从 Place ID、游戏链接、roblox:// 链接里抠出 placeId。
        /// 快速启动页和收藏夹都用这个，别各写一份
        /// </summary>
        public static string ExtractPlaceId(string? input)
        {
            if (String.IsNullOrWhiteSpace(input))
                return String.Empty;

            input = input.Trim();

            if (DigitsRegex.IsMatch(input))
                return input;

            Match match = GamesUrlRegex.Match(input);
            if (match.Success)
                return match.Groups[1].Value;

            match = PlaceIdRegex.Match(input);
            if (match.Success)
                return match.Groups[1].Value;

            return String.Empty;
        }

        public static void ShellExecute(string website)
        {
            try
            {
                Process.Start(new ProcessStartInfo 
                { 
                    FileName = website, 
                    UseShellExecute = true 
                });
            }
            catch (Win32Exception ex)
            {
                // lmfao

                if (ex.NativeErrorCode != (int)ErrorCode.CO_E_APPNOTFOUND)
                    throw;

                Process.Start(new ProcessStartInfo
                {
                    FileName = "rundll32.exe",
                    Arguments = $"shell32,OpenAs_RunDLL {website}"
                });
            }
        }

        public static Version GetVersionFromString(string version)
        {
            if (version.StartsWith('v') || version.StartsWith('V'))
                version = version[1..];

            int idx = version.IndexOf('+'); // commit info
            if (idx != -1)
                version = version[..idx];

            // 预发布后缀（-beta.1 之类）截掉按基础版本算。上游没有发预发布版的流程，
            // 留着只是防止 tag 里出现连字符时 new Version() 直接抛异常把更新检查打断
            int dash = version.IndexOf('-');
            if (dash != -1)
                version = version[..dash];

            return NormalizeVersion(new Version(version));
        }

        /// <summary>
        /// 统一补成 4 段版本号。3 段的 "3.5.0" 和 4 段的 "3.5.0.0" 语义上是同一个版本，
        /// 但 Version.CompareTo 会把缺省的 Revision 当成 -1，得出 3.5.0 &lt; 3.5.0.0，
        /// 自更新会因此把同一个版本当成新版本再「更新」一次
        /// </summary>
        public static Version NormalizeVersion(Version version)
            => new(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0));

        /// <summary>
        /// 
        /// </summary>
        /// <param name="versionStr1"></param>
        /// <param name="versionStr2"></param>
        /// <returns>
        /// Result of System.Version.CompareTo <br />
        /// -1: version1 &lt; version2 <br />
        ///  0: version1 == version2 <br />
        ///  1: version1 &gt; version2
        /// </returns>
        public static VersionComparison CompareVersions(string versionStr1, string versionStr2)
        {
            try
            {
                var version1 = GetVersionFromString(versionStr1);
                var version2 = GetVersionFromString(versionStr2);

                return (VersionComparison)version1.CompareTo(version2);
            }
            catch (Exception)
            {
                // temporary diagnostic log for the issue described here:
                // https://github.com/bloxstraplabs/bloxstrap/issues/3193
                // the problem is that this happens only on upgrade, so my only hope of catching this is bug reports following the next release

                App.Logger.WriteLine("Utilities::CompareVersions", "An exception occurred when comparing versions");
                App.Logger.WriteLine("Utilities::CompareVersions", $"versionStr1={versionStr1} versionStr2={versionStr2}");

                throw;
            }
        }

        /// <summary>
        /// Parses the input version string and prints if fails
        /// </summary>
        public static Version? ParseVersionSafe(string versionStr)
        {
            const string LOG_IDENT = "Utilities::ParseVersionSafe";

            if (!Version.TryParse(versionStr, out Version? version))
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to convert {versionStr} to a valid Version type.");
                return version;
            }

            return version;
        }

        public static string GetRobloxVersionStr(IAppData data)
        {
            string playerLocation = data.ExecutablePath;

            if (!File.Exists(playerLocation))
                return "";

            FileVersionInfo versionInfo = FileVersionInfo.GetVersionInfo(playerLocation);

            if (versionInfo.ProductVersion is null)
                return "";

            return versionInfo.ProductVersion.Replace(", ", ".");
        }

        public static string GetRobloxVersionStr(bool studio)
        {
            IAppData data = studio ? new RobloxStudioData() : new RobloxPlayerData();

            return GetRobloxVersionStr(data);
        }

        public static Version? GetRobloxVersion(IAppData data)
        {
            string str = GetRobloxVersionStr(data);
            return ParseVersionSafe(str);
        }

        public static Process[] GetProcessesSafe()
        {
            const string LOG_IDENT = "Utilities::GetProcessesSafe";

            try
            {
                return Process.GetProcesses();
            }
            catch (ArithmeticException ex) // thanks microsoft
            {
                App.Logger.WriteLine(LOG_IDENT, $"Unable to fetch processes!");
                App.Logger.WriteException(LOG_IDENT, ex);
                return Array.Empty<Process>(); // can we retry?
            }
        }

        public static bool DoesMutexExist(string name)
        {
            try
            {
                Mutex.OpenExisting(name).Close();
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void KillBackgroundUpdater()
        {
            using EventWaitHandle handle = new EventWaitHandle(false, EventResetMode.AutoReset, "Luckstrap-BackgroundUpdaterKillEvent");
            handle.Set();
        }
    }
}
