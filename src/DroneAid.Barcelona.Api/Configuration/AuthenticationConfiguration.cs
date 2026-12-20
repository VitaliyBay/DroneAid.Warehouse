using DroneAid.Barcelona.Api.Contracts;
using DroneAid.Barcelona.Api.Security;
using Microsoft.AspNetCore.Authentication;

namespace Microsoft.Extensions.DependencyInjection;

public static class AuthenticationConfiguration
{
    /// <summary>The header every state-changing API call must carry (see <see cref="UseDroneAidRequestGuard" />).</summary>
    public const string RequestGuardHeader = "X-Requested-With";

    public static IServiceCollection AddDroneAidAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.Section));
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<SessionService>();
        services.AddScoped<SignInService>();
        services.AddAuthentication(SessionAuthentication.Scheme)
            .AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(SessionAuthentication.Scheme, null);
        // Deny by default: an endpoint is open only when it says [AllowAnonymous].
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build());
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
