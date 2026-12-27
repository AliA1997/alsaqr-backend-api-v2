using AlSaqr.API.Config;
using AlSaqr.Data.Repositories.SocialMedia.Impl;
using AlSaqr.Domain.SocialMedia;
using AlSaqr.Infrastructure;
using AlSaqr.Infrastructure.SocialMediaCache;
using Microsoft.AspNetCore.Mvc;
using static AlSaqr.Domain.Utils.Common;

namespace AlSaqr.API.Controllers.SocialMedia
{
    /// <summary>The caller's precomputed feed (specs/for-you-feed.md).</summary>
    [ApiController]
    [Route("[controller]")]
    public class ForYouController : ControllerBase
    {
        private const int MaxItemsPerPage = 50;

        private readonly Supabase.Client _supabase;
        private readonly Supabase.Client _serviceRoleClient;
        private readonly IRecommendedPostRepository _recommendedPostRepository;
        private readonly IPostRepository _postRepository;
        private readonly ISocialMediaCacheService _socialMediaCacheService;
        private readonly IAccessTokenVerifier _accessTokenVerifier;

        public ForYouController(
            Supabase.Client supabase,
            [FromKeyedServices(SupabaseClientKeys.ServiceRole)] Supabase.Client serviceRoleClient,
            IRecommendedPostRepository recommendedPostRepository,
            IPostRepository postRepository,
            ISocialMediaCacheService socialMediaCacheService,
            IAccessTokenVerifier accessTokenVerifier
        )
        {
            _supabase = supabase;
            _serviceRoleClient = serviceRoleClient;
            _recommendedPostRepository = recommendedPostRepository;
            _postRepository = postRepository;
            _socialMediaCacheService = socialMediaCacheService;
            _accessTokenVerifier = accessTokenVerifier;
        }

        [HttpGet]
        public async Task<IActionResult> GetForYou(
            [FromQuery] int currentPage = 1,
            [FromQuery] int itemsPerPage = 10,
            CancellationToken ct = default
        )
        {
            var userId = _accessTokenVerifier.GetVerifiedUserId(Request.Headers.Authorization);
            if (userId == Guid.Empty)
                return Unauthorized("Access token is invalid or expired.");

            if (currentPage < 1 || itemsPerPage < 1 || itemsPerPage > MaxItemsPerPage)
                return BadRequest($"currentPage must be at least 1 and itemsPerPage between 1 and {MaxItemsPerPage}.");

            var isInitialPage = currentPage == 1;
            var page = isInitialPage ? _socialMediaCacheService.GetInitialForYou(userId) : null;
            if (page == null || page.Pagination.ItemsPerPage != itemsPerPage)
            {
                page = await _recommendedPostRepository.GetRecommendedPostIds(
                    _serviceRoleClient, userId, currentPage, itemsPerPage, ct);
                if (isInitialPage)
                    _socialMediaCacheService.SetInitialForYou(userId, page);
            }

            // Only ids are cached: likes and comments must be current on every request.
            var posts = await _postRepository.GetPostsInOrder(_supabase, page.Items.ToList(), ct);

            return Ok(new PaginatedResult<PostDto>(posts, page.Pagination));
        }
    }
}
