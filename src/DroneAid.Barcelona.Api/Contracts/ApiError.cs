namespace DroneAid.Barcelona.Api.Contracts;

/// <summary>
/// The one shape of every error the API returns: <c>{ "code", "message", "args" }</c>. The web app translates the
/// <c>code</c> (see docs/features/localization.md); <c>message</c> is an English fallback and is never the only
/// source of information for a user.
/// </summary>
public sealed record ApiError(string Code, string Message, object? Args = null)
{
    public object ToBody() => new { code = Code, message = Message, args = Args };
}
