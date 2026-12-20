namespace DroneAid.Barcelona.Api.Contracts.Authentication;

/// <summary>Who is signed in and what they may do (the web app only uses this to show or hide things; the API checks every call).</summary>
public sealed record LoginResponse(string UserName, string Role, IReadOnlyList<string> Permissions, bool MustChangePassword);
