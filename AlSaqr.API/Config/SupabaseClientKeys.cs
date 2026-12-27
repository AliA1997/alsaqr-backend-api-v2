namespace AlSaqr.API.Config
{
    public static class SupabaseClientKeys
    {
        /// <summary>
        /// Keyed Supabase.Client that bypasses row level security. Server-side only: use it
        /// for tables the anon key must not read, never as a default.
        /// </summary>
        public const string ServiceRole = "service-role";
    }
}
