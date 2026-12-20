using Microsoft.Extensions.Options;

namespace DroneAid.Barcelona.Api.Security;

/// <summary>The donor's cookie: HttpOnly, SameSite=Strict, and only sent to <c>/api/donor</c>, never to the staff API.</summary>
public sealed class DonorSessionCookie(IOptions<AuthOptions> options, IHostEnvironment environment)
{
    public const string Name = "da_donor";

    public void Write(HttpResponse response, string token) => response.Cookies.Append(Name, token, Options());

    public void Clear(HttpResponse response) => response.Cookies.Delete(Name, Options());

    private CookieOptions Options() => new()
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Strict,
        Secure = options.Value.SecureCookie ?? !environment.IsDevelopment(),
        Path = "/api/donor",
        IsEssential = true
    };
}
