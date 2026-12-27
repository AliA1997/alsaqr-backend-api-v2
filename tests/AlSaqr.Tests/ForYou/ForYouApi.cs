using AlSaqr.API.HostedServices;
using AlSaqr.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AlSaqr.Tests.ForYou
{
    /// <summary>
    /// Boots the real Program.cs against the stub, without its external side effects: no AWS
    /// Secrets Manager read, no realtime connection at startup and no space reaper.
    /// </summary>
    public sealed class ForYouApi : WebApplicationFactory<Program>
    {
        public const string TokenSecret = "test-access-token-secret-0123456789-abcdefghij";
        public const string AnonKey = "test-anon-key";
        public const string ServiceRoleKey = "test-service-role-key";

        private readonly string _supabaseUrl;

        public ForYouApi(string supabaseUrl)
        {
            _supabaseUrl = supabaseUrl;

            // Program.cs builds AWS credentials even when no secret is read, and rejects empty
            // ones. Overwriting them also keeps real credentials out of the test process.
            Environment.SetEnvironmentVariable("AWS_ACCESS_KEY_ID", "test");
            Environment.SetEnvironmentVariable("AWS_SECRET_ACCESS_KEY", "test");
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("SecretsKey", " ");
            builder.UseSetting("Supabase:Url", _supabaseUrl);
            builder.UseSetting("Supabase:Key", AnonKey);
            builder.UseSetting("Supabase:ServiceRoleSecret", ServiceRoleKey);
            builder.UseSetting("Supabase:Schema", "test");
            builder.UseSetting("JwtSettings:Key", TokenSecret);
            builder.UseSetting("JwtSettings:Secret", TokenSecret);

            builder.ConfigureTestServices(services =>
            {
                var external = services
                    .Where(d => d.ImplementationType == typeof(SupabaseInitializer)
                             || d.ImplementationType == typeof(SpaceReaperService))
                    .ToList();
                foreach (var descriptor in external)
                    services.Remove(descriptor);
            });
        }
    }
}
