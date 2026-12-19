using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using TalentMatch.Application.Abstractions;
using TalentMatch.Domain;
using TalentMatch.Infrastructure.Accounts;

namespace TalentMatch.Api;

public static class AuthSetup
{
    public static IServiceCollection AddAuth(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).Configure<JwtSettings>((options, jwt) =>
        {
            options.MapInboundClaims = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = JwtSettings.Issuer,
                ValidAudience = JwtSettings.Issuer,
                IssuerSigningKey = jwt.Key,
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                ClockSkew = TimeSpan.FromSeconds(30),
            };

            // A JWT stays valid until it expires, so also check that the account hasn't been
            // deactivated, given other roles or had its password reset since.
            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = async context =>
                {
                    var users = context.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
                    var user = await users.GetAsync(context.Principal!.FindFirstValue("sub") ?? "", context.HttpContext.RequestAborted);
                    if (user is not { IsActive: true } || user.SessionVersion != context.Principal!.FindFirstValue(JwtSettings.SessionVersionClaim))
                        context.Fail("This session is no longer valid.");
                },
            };
        });

        var ready = new AuthorizationPolicyBuilder().RequireAuthenticatedUser()
            .RequireAssertion(c => !c.User.HasClaim(x => x.Type == JwtSettings.MustChangePasswordClaim)).Build();
        services.AddAuthorizationBuilder()
            // Every endpoint needs a sign-in unless it says [AllowAnonymous].
            .SetDefaultPolicy(ready)
            .SetFallbackPolicy(ready)
            .AddPolicy(Policies.AnySession, p => p.RequireAuthenticatedUser())
            .AddPolicy(Policies.Recruit, Allow(r => r.CanRecruit()))
            .AddPolicy(Policies.ManageHiring, Allow(r => r.CanManageHiring()))
            .AddPolicy(Policies.SeeBudgets, Allow(r => r.CanSeeBudgets()))
            .AddPolicy(Policies.ManageUsers, Allow(r => r.CanManageUsers()));

        // Slows down password guessing.
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, ct) =>
                await context.HttpContext.Response.WriteAsJsonAsync(new { detail = "Too many attempts. Wait a minute and try again." }, ct);
            options.AddPolicy(Policies.LoginLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
        });
        return services;

        AuthorizationPolicy Allow(Func<IReadOnlyList<Role>, bool> rule) =>
            new AuthorizationPolicyBuilder().Combine(ready).RequireAssertion(c => rule(CurrentUser.RolesOf(c.User))).Build();
    }
}
