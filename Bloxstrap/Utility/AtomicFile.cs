using System.IO;

namespace Bloxstrap.Utility
{
    /// <summary>
    /// 原子写文件：先写 .tmp 再整体换过去。
    /// 直接 File.WriteAllText 写到一半崩溃、断电或者磁盘满，会留下半截文件，
    /// 下次读取失败按空数据处理，用户再保存就把原数据覆盖没了
    /// </summary>
    internal static class AtomicFile
    {
        public static void WriteAllText(string path, string contents)
        {
            string? directory = Path.GetDirectoryName(path);

            if (!String.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            string tempPath = path + ".tmp";

            File.WriteAllText(tempPath, contents);

            try
            {
                if (File.Exists(path))
                {
                    // 旧文件不留备份，直接换掉
                    File.Replace(tempPath, path, null, true);
                }
                else
                {
                    File.Move(tempPath, path);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 替换失败通常是被杀软或者另一个实例占着。退回直接覆盖，至少别把这次修改丢掉
                File.Move(tempPath, path, true);
            }
        }

        /// <summary>
        /// 读取失败时把损坏的原文件留一份 .corrupt，别让后续的保存把它盖掉
        /// </summary>
        public static void KeepCorruptCopy(string path, string logIdent)
        {
            try
            {
                if (File.Exists(path))
                    File.Copy(path, path + ".corrupt", true);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(logIdent, $"Failed to keep a copy of the broken file: {path}.corrupt");
                App.Logger.WriteException(logIdent, ex);
            }
        }
    }
}
