using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using DroneAid.Barcelona.Api.Contracts;
using DroneAid.Barcelona.Api.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace Microsoft.Extensions.DependencyInjection;

public static class AuthenticationConfiguration
{
    /// <summary>The header every state-changing API call must carry (see <see cref="UseDroneAidRequestGuard" />).</summary>
    public const string RequestGuardHeader = "X-Requested-With";

    public const string LoginRateLimit = "login";

    public const string DonorRateLimit = "donor";

    public static IServiceCollection AddDroneAidAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.Section));
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<SessionService>();
        services.AddScoped<SignInService>();
        services.AddScoped<AccountService>();
        services.AddScoped<DonorLinkService>();
        services.AddSingleton<DonorSessionCookie>();
        services.AddAuthentication(SessionAuthentication.Scheme)
            .AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(SessionAuthentication.Scheme, null);
        // Every sign-in attempt costs a password hash; without a cap a flood from outside would use all the CPU.
        var limit = configuration.GetSection(AuthOptions.Section).Get<AuthOptions>()?.LoginRequestsPerMinute ?? new AuthOptions().LoginRequestsPerMinute;
        var donorLimit = configuration.GetSection(AuthOptions.Section).Get<AuthOptions>()?.DonorRequestsPerMinute ?? new AuthOptions().DonorRequestsPerMinute;
        services.AddRateLimiter(rateLimiter =>
        {
            rateLimiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            rateLimiter.OnRejected = async (context, token) =>
                await context.HttpContext.Response.WriteAsJsonAsync(
                    new ApiError("auth.rateLimited", "Too many sign-in attempts. Wait a minute and try again.").ToBody(), token);
            rateLimiter.AddFixedWindowLimiter(DonorRateLimit, window =>
            {
                window.PermitLimit = donorLimit;
                window.Window = TimeSpan.FromMinutes(1);
                window.QueueLimit = 0;
            });
            rateLimiter.AddFixedWindowLimiter(LoginRateLimit, window =>
            {
                window.PermitLimit = limit;
                window.Window = TimeSpan.FromMinutes(1);
                window.QueueLimit = 0;
            });
        });
        services.AddSingleton<IAuthorizationHandler, PermissionHandler>();
        services.AddSingleton<IAuthorizationHandler, PasswordChangeHandler>();
        // Deny by default: an endpoint without its own policy needs a signed-in user, and an endpoint is open to
        // everybody only when it says [AllowAnonymous]. Each permission is a policy: [Authorize(Policy = Permissions.X)].
        services.AddAuthorization(authorization =>
        {
            authorization.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new PasswordChangeRequirement())
                .Build();
            foreach (var permission in Permissions.All)
            {
                authorization.AddPolicy(permission, policy => policy
                    .RequireAuthenticatedUser()
                    .AddRequirements(new PasswordChangeRequirement(), new PermissionRequirement(permission)));
            }
        });
        return services;
    }

    /// <summary>
    /// Second layer against cross-site request forgery (the cookie is already SameSite=Strict): a browser cannot add a
    /// custom header to a request started by another site without a CORS preflight, which this API never allows.
    /// </summary>
    public static IApplicationBuilder UseDroneAidRequestGuard(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var method = context.Request.Method;
            var changesState = !HttpMethods.IsGet(method) && !HttpMethods.IsHead(method) && !HttpMethods.IsOptions(method);
            if (changesState
                && context.Request.Path.StartsWithSegments("/api")
                && !context.Request.Headers.ContainsKey(RequestGuardHeader))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(
                    new ApiError("request.invalid", $"The {RequestGuardHeader} header is required.").ToBody());
                return;
            }

            await next();
        });
}
