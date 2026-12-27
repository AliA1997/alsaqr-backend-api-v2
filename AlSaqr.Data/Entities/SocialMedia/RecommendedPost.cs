using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace AlSaqr.Data.Entities.SocialMedia
{
    /// <summary>One entry of a user's precomputed feed (specs/for-you-feed.md). Read-only here.</summary>
    [Table("recommended_posts")]
    public class RecommendedPost : BaseModel
    {
        [Column("user_id")]
        public Guid UserId { get; set; }

        [Column("post_id")]
        public Guid PostId { get; set; }

        [Column("rank")]
        public int Rank { get; set; }
    }
}
