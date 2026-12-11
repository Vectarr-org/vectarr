using Microsoft.EntityFrameworkCore;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.Context.Migrations;
using Vectarr.Palooza.Model;
using Xunit;

namespace Vectarr.Palooza.Tests
{
    /// <summary>
    /// The model snapshot is what <c>dotnet ef database update</c> builds before it applies anything.
    /// A snapshot that names a navigation in the wrong section throws here, which is what main 5b84ff97 did.
    /// </summary>
    public class MigrationSnapshotTests
    {
        [Fact]
        public void SnapshotBuildsAndMatchesTheCurrentModel()
        {
            var snapshotModel = new VectarrPostgresDBContextModelSnapshot().Model;
            var project = snapshotModel.FindEntityType(typeof(Project));
            Assert.NotNull(project);
            Assert.NotNull(project.FindNavigation(nameof(Project.Changes)));
            Assert.NotNull(project.FindNavigation(nameof(Project.Lines)));

            var options = new DbContextOptionsBuilder<VectarrPostgresDBContext>()
                .UseNpgsql("Host=127.0.0.1;Database=vectarr_model_check;Username=vectarr")
                .Options;
            using var db = new VectarrPostgresDBContext(options);
            Assert.False(db.Database.HasPendingModelChanges());
        }
    }
}
