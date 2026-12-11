using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vectarr.Palooza.Context
{
    /// <summary>
    /// Used by `dotnet ef migrations add`. The connection string is not contacted for a model diff.
    /// </summary>
    public class VectarrPostgresDesignTimeFactory : IDesignTimeDbContextFactory<VectarrPostgresDBContext>
    {
        public VectarrPostgresDBContext CreateDbContext(string[] args)
        {
            var options = new DbContextOptionsBuilder<VectarrPostgresDBContext>()
                .UseNpgsql("Host=localhost;Database=vectarr_design;Username=vectarr;Password=vectarr")
                .Options;
            return new VectarrPostgresDBContext(options);
        }
    }
}
