using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DroneAid.Barcelona.Api.Data;

/// <summary>
/// Lets <c>dotnet ef migrations add</c> build the context without starting the web host (which would open the
/// database). The connection string is a placeholder: design-time commands never connect to it.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<DroneAidDbContext>
{
    public DroneAidDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<DroneAidDbContext>()
            .UseNpgsql("Host=localhost;Database=design_time_only;Username=design_time_only")
            .Options;
        return new DroneAidDbContext(options);
    }
}
