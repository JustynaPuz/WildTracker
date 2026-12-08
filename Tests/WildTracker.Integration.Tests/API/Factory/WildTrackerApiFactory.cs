using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WildTracker.Infrastructure.Auth;

namespace WildTracker.Integration.Tests.API.Factory;

/// <summary>
/// Hosts the real API in-process (TestServer) against the Testcontainers database.
/// Program.cs runs EnsureCreated + DataSeeder on startup, so the seeded users are available.
/// </summary>
public sealed class WildTrackerApiFactory(string connectionString, bool checkAccounts = true)
    : WebApplicationFactory<Program>
{
    public JwtSettings JwtSettings => Services.GetRequiredService<IOptions<JwtSettings>>().Value;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
        builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
        if (!checkAccounts)
            builder.ConfigureTestServices(services => services.PostConfigure<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme, options => options.Events = new JwtBearerEvents()));
    }
}
