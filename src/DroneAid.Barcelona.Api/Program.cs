using DroneAid.Barcelona.Api.Data;
using DroneAid.Barcelona.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

if (!builder.Environment.IsDevelopment())
{
    // One JSON object per line (with the trace id in its scope) so a log tool can filter and search it.
    builder.Logging.AddJsonConsole(options => options.IncludeScopes = true);
}

var connectionString = builder.Configuration.GetConnectionString("DroneAidDatabase")
    ?? throw new InvalidOperationException(
        "The DroneAidDatabase connection string must be configured.");

builder.Services.AddDbContext<DroneAidDbContext>(options =>
    options.UseNpgsql(connectionString));
builder.Services.AddDroneAidControllers();
builder.Services.AddDroneAidAuthentication(builder.Configuration);
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddDroneAidHealthChecks();
builder.Services.AddCors(options =>
{
    options.AddPolicy("AngularDevelopment", policy =>
        policy.WithOrigins("http://localhost:4200")
            .AllowAnyHeader()
            .AllowAnyMethod());
});
builder.Services.AddOpenApi();

var app = builder.Build();

await DatabaseInitializer.InitialiseAsync(app.Services);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseCors("AngularDevelopment"); // before the handler, so error responses carry the CORS headers in development
app.UseExceptionHandler(_ => { }); // the registered ApiExceptionHandler writes the response
app.UseDroneAidRequestGuard();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapDroneAidHealth();
app.MapControllers();

app.Run();

/// <summary>Exposes the entry point to integration tests (WebApplicationFactory).</summary>
public partial class Program;
