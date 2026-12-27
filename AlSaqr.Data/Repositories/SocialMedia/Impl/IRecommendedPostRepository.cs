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
    }
}
