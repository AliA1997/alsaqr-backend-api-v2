using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace AlSaqr.Tests.ForYou
{
    public sealed record RecordedRequest(string Resource, IQueryCollection Query, string Range, string ApiKey, string Authorization);

    /// <summary>A loopback server posing as PostgREST. Records every request it gets.</summary>
    public sealed class PostgrestStub : IAsyncDisposable
    {
        public const string Count = "rpc/get_recommended_posts_count";
        public const string Feed = "recommended_posts";
        public const string PostDetails = "vw_post_details";

        private readonly WebApplication _app;

        private PostgrestStub(WebApplication app) => _app = app;

        /// <summary>Post ids per user, in rank order.</summary>
        public Dictionary<Guid, List<Guid>> Feeds { get; } = new();

        /// <summary>Posts that exist, with their like count.</summary>
        public Dictionary<Guid, long> Posts { get; } = new();

        public ConcurrentQueue<RecordedRequest> Requests { get; } = new();

        public string Url => _app.Urls.Single();

        public static async Task<PostgrestStub> StartAsync()
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            var app = builder.Build();
            var stub = new PostgrestStub(app);
            app.Map("/rest/v1/{**resource}", stub.Handle);
            await app.StartAsync();
            return stub;
        }

        public ValueTask DisposeAsync() => _app.DisposeAsync();

        private async Task<IResult> Handle(string resource, HttpRequest request)
        {
            Requests.Enqueue(new RecordedRequest(
                resource,
                request.Query,
                request.Headers.Range.ToString(),
                request.Headers["apikey"].ToString(),
                request.Headers.Authorization.ToString()));

            switch (resource)
            {
                case Count:
                    var body = await request.ReadFromJsonAsync<Dictionary<string, Guid>>();
                    return Results.Json(FeedOf(body!["p_user_id"]).Count);

                case Feed:
                    var userId = Guid.Parse(request.Query["user_id"].ToString()["eq.".Length..]);
                    // The client pages with a "Range: first-last" header, both ends included.
                    var range = request.Headers.Range.ToString().Split('-').Select(int.Parse).ToArray();
                    return Results.Json(FeedOf(userId)
                        .Select((postId, rank) => new { user_id = userId, post_id = postId, rank })
                        .Take(range[0]..(range[1] + 1)));

                case PostDetails:
                    // Sorted by id, which is never the rank order the tests set up.
                    var filter = request.Query["post_id"].ToString();
                    return Results.Json(Posts
                        .Where(post => filter.Contains(post.Key.ToString()))
                        .OrderBy(post => post.Key)
                        .Select(post => new { post_id = post.Key, content = "text", like_count = post.Value }));

                default:
                    return Results.NotFound();
            }
        }

        private List<Guid> FeedOf(Guid userId) => Feeds.GetValueOrDefault(userId) ?? new List<Guid>();
    }
}
