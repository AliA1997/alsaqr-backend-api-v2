using AlSaqr.Data.Entities.SocialMedia;
using AlSaqr.Data.Helpers;
using AlSaqr.Data.Repositories.SocialMedia.Impl;
using static AlSaqr.Domain.Utils.Common;
using static Supabase.Postgrest.Constants;

namespace AlSaqr.Data.Repositories.SocialMedia
{
    public class RecommendedPostRepository : IRecommendedPostRepository
    {
        public async Task<PaginatedResult<Guid>> GetRecommendedPostIds(
            Supabase.Client serviceRoleClient,
            Guid userId,
            int currentPage,
            int itemsPerPage,
            CancellationToken ct)
        {
            var total = await SupabaseHelper.CallFunction(
                serviceRoleClient,
                "get_recommended_posts_count",
                new Dictionary<string, object> { { "p_user_id", userId } });
            var totalItems = long.Parse(total);

            var pagination = new Pagination
            {
                ItemsPerPage = itemsPerPage,
                CurrentPage = currentPage,
                TotalItems = (int)totalItems,
                TotalPages = (int)Math.Ceiling((double)totalItems / itemsPerPage)
            };

            // Empty feed or a page past the end. Also keeps skip from overflowing below.
            if (currentPage > pagination.TotalPages)
                return new PaginatedResult<Guid>(new List<Guid>(), pagination);

            var skip = (currentPage - 1) * itemsPerPage;
            var page = await serviceRoleClient
                .From<RecommendedPost>()
                .Filter("user_id", Operator.Equals, userId.ToString())
                .Order("rank", Ordering.Ascending)
                .Range(skip, skip + itemsPerPage - 1)
                .Get(ct);

            return new PaginatedResult<Guid>(page.Models.Select(x => x.PostId).ToList(), pagination);
        }
    }
}
