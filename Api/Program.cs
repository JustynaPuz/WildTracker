using System.IdentityModel.Tokens.Jwt;
using System.Text;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using WildTracker.API.Extensions;
using WildTracker.API.Middleware;
using WildTracker.Domain.Repositories;
using WildTracker.Infrastructure;
using WildTracker.Infrastructure.Auth;
using WildTracker.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(o =>
        o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()))
    .ConfigureApiBehaviorOptions(o =>
        // [Produces("application/json")] on ApiControllerBase rewrites the content type of every ObjectResult,
        // so the automatic 400 is returned as a JsonResult, which that filter leaves alone
        o.InvalidModelStateResponseFactory = context =>
        {
            var problem = context.HttpContext.RequestServices
                .GetRequiredService<ProblemDetailsFactory>()
                .CreateValidationProblemDetails(context.HttpContext, context.ModelState);

            return new JsonResult(problem)
            {
                StatusCode  = problem.Status,
                ContentType = "application/problem+json",
            };
        });
builder.Services.AddOpenApi();

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        var allowedOrigins = builder.Configuration
            .GetSection("AllowedOrigins")
            .Get<string[]>() ?? ["http://localhost:5173"];

        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var jwtSection = builder.Configuration.GetSection(JwtSettings.SectionName);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer           = true,
            ValidateAudience         = true,
            ValidateLifetime         = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer              = jwtSection["Issuer"],
            ValidAudience            = jwtSection["Audience"],
            IssuerSigningKey         = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtSection["Secret"]!)),
        };
        options.Events = new JwtBearerEvents
        {
            // a token outlives the account changes made after it was issued, so check the current state
            OnTokenValidated = async context =>
            {
                var principal = context.Principal!;
                var users = context.HttpContext.RequestServices.GetRequiredService<IAppUserRepository>();
                var user = Guid.TryParse(principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
                    ? await users.GetByIdAsync(userId)
                    : null;

                // a token without a role gains nothing, authorization rejects it with 403
                var roleChanged = user is not null
                    && principal.Identities.Any(i => i.HasClaim(c => c.Type == i.RoleClaimType))
                    && !principal.IsInRole(user.Role.ToString());

                if (user is null || !user.IsActive || roleChanged)
                    context.Fail("The account no longer exists, was deactivated or its role changed.");
            },
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddHealthChecks();
builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    for (var attempt = 0; attempt < 5; attempt++)
    {
        try
        {
            await db.Database.EnsureCreatedAsync();
            await DataSeeder.SeedAsync(db);
            break;
        }
        catch (Exception ex)
        {
            if (attempt == 4) throw;
            app.Logger.LogWarning(ex, "Database not ready, retrying in 3 s (attempt {Attempt}/5)…", attempt + 1);
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
    }
}

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.MapHealthChecks("/health");
app.MapOpenApi();
app.MapScalarApiReference();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program { }
