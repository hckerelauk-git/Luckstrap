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

        // 离线/没在游戏里的人 placeId 等字段是 null，声明成 long 会让整批 presence 反序列化失败
        [JsonPropertyName("placeId")]
        public long? PlaceId { get; set; }

        [JsonPropertyName("rootPlaceId")]
        public long? RootPlaceId { get; set; }

        [JsonPropertyName("gameId")]
        public string? GameId { get; set; }

        [JsonPropertyName("universeId")]
        public long? UniverseId { get; set; }
    }

    internal class FriendListResponse
    {
        [JsonPropertyName("data")]
        public List<FriendEntry> Data { get; set; } = new();

        // 新版 /friends/find 把列表放在 PageItems 里，游标叫 NextCursor
        [JsonPropertyName("PageItems")]
        public List<FriendEntry> PageItems { get; set; } = new();

        [JsonPropertyName("nextPageCursor")]
        public string? NextPageCursor { get; set; }

        [JsonPropertyName("NextCursor")]
        public string? NextCursor { get; set; }

        public List<FriendEntry> Items => Data.Count > 0 ? Data : PageItems;

        public string? Cursor => !String.IsNullOrEmpty(NextPageCursor) ? NextPageCursor : NextCursor;
    }

    /// <summary>friends/online 新版返回：{ data: [ { id, userPresence: { UserPresenceType: "InGame", ... } } ] }</summary>
    internal class OnlineFriendsResponse
    {
        [JsonPropertyName("data")]
        public List<OnlineFriendItem> Data { get; set; } = new();

        [JsonPropertyName("nextPageCursor")]
        public string? NextPageCursor { get; set; }

        [JsonPropertyName("NextCursor")]
        public string? NextCursor { get; set; }

        public string? Cursor => !String.IsNullOrEmpty(NextPageCursor) ? NextPageCursor : NextCursor;
    }

    internal class OnlineFriendItem
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("userPresence")]
        public OnlinePresence? UserPresence { get; set; }
    }

    internal class OnlinePresence
    {
        // 新接口给的是字符串（InGame / Online / Studio），旧接口是数字，用 JsonElement 两种都接
        [JsonPropertyName("UserPresenceType")]
        public JsonElement PresenceType { get; set; }

        [JsonPropertyName("lastLocation")]
        public string LastLocation { get; set; } = "";

        [JsonPropertyName("placeId")]
        public long? PlaceId { get; set; }

        [JsonPropertyName("rootPlaceId")]
        public long? RootPlaceId { get; set; }

        [JsonPropertyName("gameInstanceId")]
        public string? GameInstanceId { get; set; }

        [JsonPropertyName("universeId")]
        public long? UniverseId { get; set; }

        public int PresenceTypeCode => PresenceType.ValueKind switch
        {
            JsonValueKind.Number => PresenceType.TryGetInt32(out int n) ? n : 1,
            JsonValueKind.String => PresenceType.GetString()?.ToLowerInvariant() switch
            {
                "ingame" or "in_game" or "in game" => 2,
                "studio" => 3,
                "online" => 1,
                _ => 1
            },
            _ => 1
        };
    }

    internal class UserProfileEntry
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("displayName")]
        public string? DisplayName { get; set; }
    }

    internal class UserProfilesResponse
    {
        [JsonPropertyName("data")]
        public List<UserProfileEntry> Data { get; set; } = new();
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

        /// <summary>
        /// 好友列表的候选，{0} 是 userId。按顺序试，前一条不通就换下一条。
        /// Extra 为空时带 limit=100；非空时直接当 query（/friends/find 不接受 limit 参数，会返回 400）
        /// </summary>
        private static readonly (string Path, string Extra)[] ListPaths =
        {
            ("/v1/users/{0}/friends", ""),
            ("/v1/users/{0}/friends/find", "userSort=0"),
            ("/v2/users/{0}/friends/find", "userSort=0")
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
                    string query = String.IsNullOrEmpty(extra) ? "limit=100" : extra;
                    string url = $"https://friends.roblox.com{String.Format(path, userId)}?{query}";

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

                    if (parsed is null)
                    {
                        App.Logger.WriteLine(LOG_IDENT, $"{url} 返回体解析失败：{Snippet(json)}");
                        break;
                    }

                    // 200 且解析成功就算这条路径通了；空列表（data: []）是没好友，不是接口不可用
                    reached = true;

                    if (parsed.Items.Count == 0)
                        break;

                    friends.AddRange(parsed.Items);

                    string? nextCursor = parsed.Cursor;

                    if (String.IsNullOrEmpty(nextCursor))
                        break;

                    cursor = nextCursor;
                }

                if (reached)
                {
                    // /friends 接口只给 id，name/displayName 是空串，名字得另外批量查
                    await PopulateNamesAsync(friends, cookie, token);

                    App.Logger.WriteLine(LOG_IDENT, $"Got {friends.Count} friends for {userId} from {path}");
                    return friends;
                }

                friends.Clear();
            }

            throw new InvalidHTTPResponseException(lastError ?? "好友列表接口都不可用");
        }

        /// <summary>
        /// 批量补好友的名字。好友列表接口现在只返回 id，name/displayName 都是空串，
        /// 不补的话卡片上没名字（首字母也只能显示 ?）
        /// </summary>
        private static async Task PopulateNamesAsync(List<FriendEntry> friends, string cookie, CancellationToken token)
        {
            var missing = friends.Where(x => String.IsNullOrWhiteSpace(x.Name) && String.IsNullOrWhiteSpace(x.DisplayName)).ToList();

            if (missing.Count == 0)
                return;

            foreach (FriendEntry[] chunk in missing.Chunk(100))
            {
                try
                {
                    string body = JsonSerializer.Serialize(new { userIds = chunk.Select(x => x.Id).ToArray() });

                    using var response = await SendAsync(() => new HttpRequestMessage(HttpMethod.Post, "https://users.roblox.com/v1/users")
                    {
                        Content = new StringContent(body, Encoding.UTF8, "application/json")
                    }, cookie, null, token);

                    if (!response.IsSuccessStatusCode)
                    {
                        App.Logger.WriteLine(LOG_IDENT, $"users 批量查名字返回 HTTP {(int)response.StatusCode}");
                        continue;
                    }

                    var parsed = JsonSerializer.Deserialize<UserProfilesResponse>(await response.Content.ReadAsStringAsync(token));

                    if (parsed?.Data is null)
                        continue;

                    var byId = chunk.ToDictionary(x => x.Id);

                    foreach (UserProfileEntry user in parsed.Data)
                    {
                        if (byId.TryGetValue(user.Id, out FriendEntry? friend))
                        {
                            friend.Name = user.Name ?? "";
                            friend.DisplayName = user.DisplayName ?? "";
                        }
                    }
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"批量查名字失败：{ex.Message}");
                }
            }
        }

        /// <summary>
        /// 只拿在线好友。presence 那条走不通时用它兜底：
        /// 它和好友列表同一个域，列表能通这条一般也能通。
        /// 新版返回里自带 userPresence（状态、游戏名、placeId），兜底时也能显示「在游戏中」和加入按钮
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

                var parsed = JsonSerializer.Deserialize<OnlineFriendsResponse>(json);

                if (parsed?.Data is null)
                    break;

                reached = true;

                foreach (OnlineFriendItem item in parsed.Data)
                {
                    // 新版把状态包在 userPresence 里，带 placeId / gameInstanceId，够拼加入链接
                    OnlinePresence? up = item.UserPresence;

                    result[item.Id] = new FriendPresence
                    {
                        UserId = item.Id,
                        PresenceType = up?.PresenceTypeCode ?? 1,
                        LastLocation = up?.LastLocation ?? "",
                        PlaceId = up?.PlaceId,
                        RootPlaceId = up?.RootPlaceId,
                        GameId = up?.GameInstanceId,
                        UniverseId = up?.UniverseId
                    };
                }

                if (String.IsNullOrEmpty(parsed.Cursor))
                    break;

                cursor = parsed.Cursor;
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
