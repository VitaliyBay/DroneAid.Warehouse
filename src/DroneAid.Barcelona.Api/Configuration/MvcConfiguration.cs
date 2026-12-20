using System.Text.Json.Serialization;
using DroneAid.Barcelona.Api.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace Microsoft.Extensions.DependencyInjection;

public static class MvcConfiguration
{
    private const int MaxReportedFields = 20;

    public static IMvcBuilder AddDroneAidControllers(this IServiceCollection services) =>
        services.AddControllers()
            .AddJsonOptions(options =>
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            .ConfigureApiBehaviorOptions(options =>
                // [ApiController] would answer a bad request with its own ProblemDetails shape; use the standard one.
                options.InvalidModelStateResponseFactory = context =>
                {
                    var fields = context.ModelState
                        .Where(entry => entry.Value?.Errors.Count > 0)
                        .Select(entry => FieldName(entry.Key))
                        .Where(name => name.Length > 0)
                        .Distinct()
                        .Take(MaxReportedFields) // the keys are client-supplied: keep the answer small
                        .ToList();
                    return new BadRequestObjectResult(
                        new ApiError("request.invalid", "The request is not valid.", new { fields }).ToBody());
                });

    /// <summary>"UserName" or "$.type" becomes "userName" or "type", the name the client sends.</summary>
    private static string FieldName(string key)
    {
        var name = key.StartsWith("$.", StringComparison.Ordinal) ? key[2..] : key;
        return name.Length == 0 || name == "$" ? string.Empty : char.ToLowerInvariant(name[0]) + name[1..];
    }
}
