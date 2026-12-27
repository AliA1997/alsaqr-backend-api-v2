using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using AlSaqr.API.Config;
using AlSaqr.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace AlSaqr.Tests.ForYou
{
    /// <summary>GET /api/ForYou end to end: real Program.cs, HTTP in, HTTP out to a PostgREST stub.</summary>
    public sealed class ForYouTests : IAsyncLifetime
    {
        // Not in id order, so the stub's view returns them in another order than the feed.
        private static readonly Guid[] Ranked = new[] { 3, 1, 5, 2, 4 }
            .Select(n => Guid.Parse($"00000000-0000-0000-0000-00000000000{n}"))
            .ToArray();

        private readonly Guid _user = Guid.NewGuid();
        private PostgrestStub _stub = null!;
        private ForYouApi _api = null!;
        private HttpClient _http = null!;

        public async Task InitializeAsync()
        {
            _stub = await PostgrestStub.StartAsync();
            _stub.Feeds[_user] = Ranked.ToList();
            foreach (var id in Ranked)
                _stub.Posts[id] = 0;

            _api = new ForYouApi(_stub.Url);
            _http = _api.CreateClient();
        }

        public async Task DisposeAsync()
        {
            _http.Dispose();
            await _api.DisposeAsync();
            await _stub.DisposeAsync();
        }

        [Fact]
        public async Task MissingToken_Returns401_WithoutDatabaseRequest() => await AssertUnauthorized(null);

        [Fact]
        public async Task ExpiredToken_Returns401_WithoutDatabaseRequest()
        {
            var key = new SymmetricSecurityKey(Encoding.ASCII.GetBytes(ForYouApi.TokenSecret));
            var expired = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
                claims: new[] { new Claim("nameid", _user.ToString()) },
                notBefore: DateTime.UtcNow.AddHours(-2),
                expires: DateTime.UtcNow.AddHours(-1),
                signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)));

            await AssertUnauthorized(expired);
        }

        [Fact]
        public async Task WronglySignedToken_Returns401_WithoutDatabaseRequest() =>
            await AssertUnauthorized(Token(_user, "a-completely-different-secret-0123456789-xyz"));

        [Fact]
        public async Task Feed_BelongsToTheTokenUser_InRankOrder()
        {
            _stub.Feeds[Guid.NewGuid()] = new List<Guid> { Ranked[0] };

            var page = await GetPage(_user);

            Assert.Equal(Ranked, PostIds(page));
            Assert.Equal($"eq.{_user}", Single(PostgrestStub.Feed).Query["user_id"]);
        }

        [Fact]
        public async Task PostMissingFromTheView_IsDropped()
        {
            _stub.Posts.Remove(Ranked[1]);

            var page = await GetPage(_user);

            Assert.Equal(new[] { Ranked[0], Ranked[2], Ranked[3], Ranked[4] }, PostIds(page));
        }

        [Fact]
        public async Task SecondPage_RequestsItsRange_AndReportsTotals()
        {
            var page = await GetPage(_user, "?currentPage=2&itemsPerPage=2");

            Assert.Equal(Ranked[2..4], PostIds(page));
            var request = Single(PostgrestStub.Feed);
            Assert.Equal("2-3", request.Range);
            Assert.StartsWith("rank.asc", request.Query["order"].ToString());
            AssertPagination(page, currentPage: 2, itemsPerPage: 2, totalItems: 5, totalPages: 3);
        }

        [Fact]
        public async Task EmptyFeed_ReturnsEmptyPage()
        {
            var page = await GetPage(Guid.NewGuid());

            Assert.Empty(PostIds(page));
            AssertPagination(page, currentPage: 1, itemsPerPage: 10, totalItems: 0, totalPages: 0);
            Assert.Equal(PostgrestStub.Count, Assert.Single(_stub.Requests).Resource);
        }

        [Fact]
        public async Task PagePastTheEnd_IsEmpty_EvenWhenTheOffsetWouldOverflow()
        {
            var page = await GetPage(_user, $"?currentPage={int.MaxValue}&itemsPerPage=50");

            Assert.Empty(PostIds(page));
        }

        [Theory]
        [InlineData("?currentPage=0")]
        [InlineData("?itemsPerPage=0")]
        [InlineData("?itemsPerPage=51")]
        public async Task BadPaging_Returns400_WithoutDatabaseRequest(string query)
        {
            using var response = await Get(Token(_user), query);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Empty(_stub.Requests);
        }

        [Fact]
        public async Task ServiceRoleKey_IsUsedOnlyForTheFeedAndItsCount()
        {
            await GetPage(_user);

            Assert.Equal(3, _stub.Requests.Count);
            AssertKey(ForYouApi.ServiceRoleKey, Single(PostgrestStub.Count));
            AssertKey(ForYouApi.ServiceRoleKey, Single(PostgrestStub.Feed));
            AssertKey(ForYouApi.AnonKey, Single(PostgrestStub.PostDetails));
        }

        [Fact]
        public async Task RepeatedRequest_ReusesIds_ButRefetchesPostDetails()
        {
            await GetPage(_user);
            _stub.Posts[Ranked[0]] = 7;

            var second = await GetPage(_user);

            Assert.Equal(7, second.GetProperty("items")[0].GetProperty("likeCount").GetInt64());
            Assert.Equal(1, RequestCount(PostgrestStub.Count));
            Assert.Equal(1, RequestCount(PostgrestStub.Feed));
            Assert.Equal(2, RequestCount(PostgrestStub.PostDetails));
        }

        [Fact]
        public async Task CachedInitialPage_IsNotServedForAnotherPageOrSize()
        {
            await GetPage(_user, "?itemsPerPage=2");

            Assert.Equal(Ranked[2..4], PostIds(await GetPage(_user, "?currentPage=2&itemsPerPage=2")));
            Assert.Equal(Ranked[..3], PostIds(await GetPage(_user, "?itemsPerPage=3")));
        }

        [Fact]
        public async Task LaterPages_AreNotCached()
        {
            await GetPage(_user, "?currentPage=2&itemsPerPage=2");
            await GetPage(_user, "?currentPage=2&itemsPerPage=2");

            Assert.Equal(2, RequestCount(PostgrestStub.Feed));
        }

        [Fact]
        public async Task TwoUsers_NeverShareACacheEntry()
        {
            var other = Guid.NewGuid();
            _stub.Feeds[other] = new List<Guid> { Ranked[4], Ranked[0] };

            Assert.Equal(Ranked, PostIds(await GetPage(_user)));
            Assert.Equal(_stub.Feeds[other], PostIds(await GetPage(other)));
            Assert.Equal(Ranked, PostIds(await GetPage(_user)));
        }

        [Fact]
        public void Program_ResolvesAnonAndServiceRoleClients_AsDifferentInstances()
        {
            var anon = _api.Services.GetRequiredService<Supabase.Client>();
            var serviceRole = _api.Services.GetRequiredKeyedService<Supabase.Client>(SupabaseClientKeys.ServiceRole);

            Assert.NotSame(anon, serviceRole);
        }

        private static string Token(Guid userId, string secret = ForYouApi.TokenSecret) =>
            new TokenService(secret).GenerateTokens(userId.ToString()).AccessToken;

        private async Task<HttpResponseMessage> Get(string? token, string query = "")
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/ForYou{query}");
            if (token != null)
                request.Headers.Add("Authorization", $"Bearer {token}");
            return await _http.SendAsync(request);
        }

        private async Task<JsonElement> GetPage(Guid userId, string query = "")
        {
            using var response = await Get(Token(userId), query);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.Clone();
        }

        private async Task AssertUnauthorized(string? token)
        {
            using var response = await Get(token);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("Access token is invalid or expired.", await response.Content.ReadAsStringAsync());
            Assert.Empty(_stub.Requests);
        }

        private static IEnumerable<Guid> PostIds(JsonElement page) =>
            page.GetProperty("items").EnumerateArray().Select(post => post.GetProperty("postId").GetGuid());

        private static void AssertPagination(
            JsonElement page, int currentPage, int itemsPerPage, int totalItems, int totalPages)
        {
            var pagination = page.GetProperty("pagination");
            Assert.Equal(currentPage, pagination.GetProperty("currentPage").GetInt32());
            Assert.Equal(itemsPerPage, pagination.GetProperty("itemsPerPage").GetInt32());
            Assert.Equal(totalItems, pagination.GetProperty("totalItems").GetInt32());
            Assert.Equal(totalPages, pagination.GetProperty("totalPages").GetInt32());
        }

        private static void AssertKey(string key, RecordedRequest request)
        {
            Assert.Equal(key, request.ApiKey);
            Assert.Equal($"Bearer {key}", request.Authorization);
        }

        private int RequestCount(string resource) => _stub.Requests.Count(r => r.Resource == resource);

        private RecordedRequest Single(string resource) => Assert.Single(_stub.Requests, r => r.Resource == resource);
    }
}
