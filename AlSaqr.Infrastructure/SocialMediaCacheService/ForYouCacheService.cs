using Microsoft.Extensions.Caching.Memory;
using static AlSaqr.Domain.Utils.Common;

namespace AlSaqr.Infrastructure.SocialMediaCache
{
    partial class SocialMediaCacheService
    {
        const string forYouPrefix = "initialForYou_";

        // Never evicted by a write: only the external batch job changes these ids, so the
        // shortest existing expiry (10 minutes at most) bounds how long an old feed is served.
        public void SetInitialForYou(Guid userId, PaginatedResult<Guid> page)
        {
            _cache.Set($"{forYouPrefix}{userId}", page, ListItemsCacheOptions);
        }

        public PaginatedResult<Guid>? GetInitialForYou(Guid userId) =>
            _cache.Get<PaginatedResult<Guid>>($"{forYouPrefix}{userId}");
    }
}
