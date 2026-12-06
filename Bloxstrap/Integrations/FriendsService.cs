namespace Bloxstrap.Integrations
{
    /// <summary>好友列表里的一个人。</summary>
    public class FriendEntry
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("displayName")]
        public string DisplayName { get; set; } = "";

        public string Title => String.IsNullOrWhiteSpace(DisplayName) ? Name : DisplayName;
    }

    /// <summary>presence/users 返回的一条。PresenceType：0 离线、1 在线、2 游戏中、3 Studio。</summary>
    public class FriendPresence
    {
        [JsonPropertyName("userId")]
        public long UserId { get; set; }

        [JsonPropertyName("userPresenceType")]
        public int PresenceType { get; set; }

        [JsonPropertyName("lastLocation")]
        public string LastLocation { get; set; } = "";

        [JsonPropertyName("placeId")]
        public long PlaceId { get; set; }

        [JsonPropertyName("rootPlaceId")]
        public long RootPlaceId { get; set; }

        [JsonPropertyName("gameId")]
        public string? GameId { get; set; }

        [JsonPropertyName("universeId")]
        public long UniverseId { get; set; }
    }

    internal class FriendListResponse
    {
        [JsonPropertyName("data")]
        public List<FriendEntry> Data { get; set; } = new();

        [JsonPropertyName("nextPageCursor")]
        public string? NextPageCursor { get; set; }
    }

    internal class PresenceResponse
    {
        [JsonPropertyName("userPresences")]
        public List<FriendPresence> UserPresences { get; set; } = new();
    }

    /// <summary>
    /// 好友列表、在线状态、头像。三个接口都走当前登录账号的 cookie。
    /// presence 是 POST，Roblox 要求带 X-CSRF-TOKEN：先发一次拿 403 和 token，再带上重发。
    /// </summary>
    internal static class FriendsService
    {
        private const string LOG_IDENT = "FriendsService";
        private const int ChunkSize = 50;
        private const int MaxPages = 5;

        /// <summary>好友列表的候选，{0} 是 userId。按顺序试，前一条不通就换下一条。</summary>
        private static readonly (string Path, string Extra)[] ListPaths =
        {
            ("/v1/users/{0}/friends/find", ""),
            ("/v1/users/{0}/friends", ""),
            ("/v1/users/{0}/friends/find", "&userSort=0"),
            ("/v2/users/{0}/friends/find", "")
        };

        public static async Task<List<FriendEntry>> GetFriendsAsync(string cookie, long userId, CancellationToken token)
        {
            var friends = new List<FriendEntry>();
            string? lastError = null;

            // 官方文档里 /friends 已经归到 Recommended Alternatives，属于要下线的那条；
            // 现在网页和别家启动器走的是 /friends/find。候选全试一遍，谁先通就用谁
            foreach (var (path, extra) in ListPaths)
            {
                string? cursor = null;
                bool reached = false;

                for (int page = 0; page < MaxPages; page++)
                {
                    string url = $"https://friends.roblox.com{String.Format(path, userId)}?limit=100{extra}";

                    if (!String.IsNullOrEmpty(cursor))
                        url += "&cursor=" + Uri.EscapeDataString(cursor);

                    using var response = await SendAsync(() => new HttpRequestMessage(HttpMethod.Get, url), cookie, null, token);

                    string json = await response.Content.ReadAsStringAsync(token);

                    if (!response.IsSuccessStatusCode)
                    {
                        lastError = $"HTTP {(int)response.StatusCode}";
                        App.Logger.WriteLine(LOG_IDENT, $"{url} 返回 HTTP {(int)response.StatusCode}：{Snippet(json)}");
                        break;
                    }

                    var parsed = JsonSerializer.Deserialize<FriendListResponse>(json);

                    // 结构对不上也当这条路径不通，交给下一条
                    if (parsed?.Data is null)
                    {
                        App.Logger.WriteLine(LOG_IDENT, $"{url} 返回体里没有 data：{Snippet(json)}");
                        break;
                    }

                    reached = true;

                    friends.AddRange(parsed.Data);

                    if (String.IsNullOrEmpty(parsed.NextPageCursor))
                        break;

                    cursor = parsed.NextPageCursor;
                }

                if (reached)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Got {friends.Count} friends for {userId} from {path}");
                    return friends;
                }

                friends.Clear();
            }

            throw new InvalidHTTPResponseException(lastError ?? "好友列表接口都不可用");
        }

        /// <summary>
        /// 只拿在线好友。presence 那条走不通时用它兜底：
        /// 它和好友列表同一个域，列表能通这条一般也能通，至少能分出在线和离线。
        /// 拿不到游戏名，所以这些人的状态只显示「在线」。
        /// </summary>
        public static async Task<Dictionary<long, FriendPresence>> GetOnlineFriendsAsync(string cookie, long userId, CancellationToken token)
        {
            var result = new Dictionary<long, FriendPresence>();
            string? cursor = null;
            bool reached = false;

            for (int page = 0; page < MaxPages; page++)
            {
                string url = $"https://friends.roblox.com/v1/users/{userId}/friends/online?limit=100";

                if (!String.IsNullOrEmpty(cursor))
                    url += "&cursor=" + Uri.EscapeDataString(cursor);

                using var response = await SendAsync(() => new HttpRequestMessage(HttpMethod.Get, url), cookie, null, token);

                string json = await response.Content.ReadAsStringAsync(token);

                if (!response.IsSuccessStatusCode)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"friends/online 返回 HTTP {(int)response.StatusCode}：{Snippet(json)}");
                    break;
                }

                var parsed = JsonSerializer.Deserialize<FriendListResponse>(json);

                if (parsed?.Data is null)
                    break;

                reached = true;

                foreach (FriendEntry friend in parsed.Data)
                    result[friend.Id] = new FriendPresence { UserId = friend.Id, PresenceType = 1 };

                if (String.IsNullOrEmpty(parsed.NextPageCursor))
                    break;

                cursor = parsed.NextPageCursor;
            }

            if (!reached)
                throw new InvalidHTTPResponseException("friends/online 不可用");

            App.Logger.WriteLine(LOG_IDENT, $"Got {result.Count} online friends for {userId}");

            return result;
        }

        public static async Task<Dictionary<long, FriendPresence>> GetPresenceAsync(string cookie, IReadOnlyCollection<long> userIds, CancellationToken token)
        {
            var result = new Dictionary<long, FriendPresence>();

            foreach (long[] chunk in userIds.Chunk(ChunkSize))
            {
                string body = JsonSerializer.Serialize(new { userIds = chunk });

                using var response = await SendWithCsrfAsync(() => new HttpRequestMessage(HttpMethod.Post, "https://presence.roblox.com/v1/presence/users")
                {
                    Content = new StringContent(body, Encoding.UTF8, "application/json")
                }, cookie, token);

                string json = await response.Content.ReadAsStringAsync(token);

                if (!response.IsSuccessStatusCode)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"presence HTTP {(int)response.StatusCode}：{Snippet(json)}");
                    throw new InvalidHTTPResponseException($"HTTP {(int)response.StatusCode}");
                }

                var parsed = JsonSerializer.Deserialize<PresenceResponse>(json);

                if (parsed is null)
                    continue;

                foreach (var presence in parsed.UserPresences)
                    result[presence.UserId] = presence;
            }

            return result;
        }

        public static async Task<Dictionary<long, string>> GetHeadshotsAsync(IReadOnlyCollection<long> userIds, CancellationToken token)
        {
            var result = new Dictionary<long, string>();

            foreach (long[] chunk in userIds.Chunk(ChunkSize))
            {
                string url = $"https://thumbnails.roblox.com/v1/users/avatar-headshot?userIds={String.Join(',', chunk)}&size=150x150&format=Png&isCircular=true";

                using var response = await App.HttpClient.GetAsync(url, token);

                if (!response.IsSuccessStatusCode)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"头像接口返回 HTTP {(int)response.StatusCode}");
                    continue;
                }

                string json = await response.Content.ReadAsStringAsync(token);
                var parsed = JsonSerializer.Deserialize<ApiArrayResponse<ThumbnailResponse>>(json);

                if (parsed?.Data is null)
                    continue;

                foreach (var item in parsed.Data)
                {
                    if (!String.IsNullOrEmpty(item.ImageUrl))
                        result[item.TargetId] = item.ImageUrl;
                }
            }

            return result;
        }

        public static string BuildJoinLink(FriendPresence presence)
        {
            string link = $"roblox://experiences/start?placeId={presence.PlaceId}";

            if (!String.IsNullOrEmpty(presence.GameId))
                link += "&gameInstanceId=" + presence.GameId;

            return link;
        }

        private static string Snippet(string text) => text.Length <= 200 ? text : text[..200];

        private static Task<HttpResponseMessage> SendWithCsrfAsync(Func<HttpRequestMessage> factory, string cookie, CancellationToken token)
            => SendWithCsrfAsync(factory, cookie, null, token);

        private static async Task<HttpResponseMessage> SendWithCsrfAsync(Func<HttpRequestMessage> factory, string cookie, string? csrf, CancellationToken token)
        {
            var response = await SendAsync(factory, cookie, csrf, token);

            if (response.StatusCode != HttpStatusCode.Forbidden ||
                !response.Headers.TryGetValues("x-csrf-token", out var values))
                return response;

            string? fresh = values.FirstOrDefault();

            response.Dispose();

            if (String.IsNullOrEmpty(fresh))
                return await SendAsync(factory, cookie, null, token);

            return await SendAsync(factory, cookie, fresh, token);
        }

        private static async Task<HttpResponseMessage> SendAsync(Func<HttpRequestMessage> factory, string cookie, string? csrf, CancellationToken token)
        {
            using var request = factory();

            request.Headers.TryAddWithoutValidation("User-Agent", "Roblox/WinInet");
            request.Headers.TryAddWithoutValidation("Cookie", $".ROBLOSECURITY={cookie}");

            if (!String.IsNullOrEmpty(csrf))
                request.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", csrf);

            return await App.HttpClient.SendAsync(request, token);
        }
    }
}
