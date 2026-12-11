using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vectarr.Palooza.Context
{
    /// <summary>
    /// Lets <c>dotnet ef migrations add</c> build the model without starting the web host.
    /// The connection string is only used to select the PostgreSQL provider. Scaffolding does not open it,
    /// and this file holds no environment credential.
    /// </summary>
    public class VectarrPostgresDesignTimeDbContextFactory : IDesignTimeDbContextFactory<VectarrPostgresDBContext>
    {
        public VectarrPostgresDBContext CreateDbContext(string[] args)
        {
            var connectionString = Environment.GetEnvironmentVariable("VECTARR_DESIGN_CONNECTION")
                ?? "Host=127.0.0.1;Port=5432;Database=vectarr_design_time;Username=design_time";

            var options = new DbContextOptionsBuilder<VectarrPostgresDBContext>()
                .UseNpgsql(connectionString)
                .Options;

            return new VectarrPostgresDBContext(options);
        }
    }
}
