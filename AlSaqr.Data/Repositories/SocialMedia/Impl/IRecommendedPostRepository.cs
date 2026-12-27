using AlSaqr.Domain.SocialMedia;
using static AlSaqr.Domain.Utils.Common;

namespace AlSaqr.Data.Repositories.SocialMedia.Impl
{
    public interface IRecommendedPostRepository
    {
        /// <summary>
        /// One page of the user's feed as post ids, best rank first. The table is closed to
        /// the anon key, so this needs the service-role client.
        /// </summary>
        Task<PaginatedResult<Guid>> GetRecommendedPostIds(
            Supabase.Client serviceRoleClient,
            Guid userId,
            int currentPage,
            int itemsPerPage,
            CancellationToken ct);

        /// <summary>Post details in the order of postIds. Posts that no longer exist are left out.</summary>
        Task<List<PostDto>> GetPostsInOrder(
            Supabase.Client supabase,
            IReadOnlyList<Guid> postIds,
            CancellationToken ct);
    }
}
