using System.IO;
using System.Windows.Media.Imaging;

using Bloxstrap.Models.APIs.Roblox;
using Bloxstrap.Utility;

namespace Bloxstrap.Integrations
{
    /// <summary>
    /// 按 userId 拉圆形头像。失败返回 null，调用方自己画首字母。
    /// 图片走 App.ImageHttpClient，不用 BitmapImage 的 UriSource —— 后者用 WebRequest，
    /// 代理和 TLS 设置跟 App.HttpClient 不一致，容易下不来。
    /// </summary>
    internal static class AvatarLoader
    {
        private const string LOG_IDENT = "AvatarLoader";

        public static async Task<BitmapImage?> LoadAsync(long userId)
        {
            if (userId <= 0)
                return null;

            try
            {
                string url = $"https://thumbnails.roblox.com/v1/users/avatar-headshot?userIds={userId}&size=150x150&format=Png&isCircular=true";

                // 新号第一次取头像时接口先返回 Pending，过一会儿才有图。给它一次重试
                string? imageUrl = null;

                for (int attempt = 0; attempt < 2 && String.IsNullOrEmpty(imageUrl); attempt++)
                {
                    if (attempt > 0)
                        await Task.Delay(700);

                    var response = await Http.GetJson<ApiArrayResponse<ThumbnailResponse>>(url);
                    imageUrl = response?.Data?.FirstOrDefault()?.ImageUrl;
                }

                if (String.IsNullOrEmpty(imageUrl))
                {
                    App.Logger.WriteLine(LOG_IDENT, $"接口没给图，userId={userId}");
                    return null;
                }

                byte[] bytes = await App.ImageHttpClient.GetByteArrayAsync(imageUrl);

                using var stream = new MemoryStream(bytes);

                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = stream;
                image.EndInit();
                image.Freeze();

                return image;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"头像下载失败，userId={userId}：{ex.Message}");
                return null;
            }
        }
    }
}
