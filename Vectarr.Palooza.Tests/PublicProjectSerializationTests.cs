using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Vectarr.Palooza.ApiBusiness.Services.Projects;
using Vectarr.Palooza.Classes.Projects;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.CoreClasses.Enums;
using Vectarr.Palooza.Model;
using Xunit;

namespace Vectarr.Palooza.Tests
{
    public class PublicProjectSerializationTests
    {
        private const string SupplierSentinel = "INTERNAL_SUPPLIER_SENTINEL";
        private const string NoteSentinel = "INTERNAL_NOTE_SENTINEL";
        private const string RateNoteSentinel = "INTERNAL_RATE_NOTE_SENTINEL";
        private const string CustomerSentinel = "INTERNAL_CUSTOMER_SENTINEL";

        private static readonly string[] ForbiddenNameFragments =
        {
            "supplier", "markup", "unitcost", "costcurrency", "usdtoinr", "sharetoken", "exchangerate"
        };

        [Fact]
        public void PublicTypesDoNotDeclareInternalFields()
        {
            foreach (var name in PropertyNames(typeof(PublicProjectResponse)))
            {
                var compact = name.ToLowerInvariant();
                Assert.DoesNotContain(ForbiddenNameFragments, fragment => compact.Contains(fragment, StringComparison.Ordinal));
            }
        }

        [Fact]
        public async Task PublicJsonOmitsCostSupplierMarkupAndRate()
        {
            await using var harness = await ProjectHarness.Create();
            var created = await harness.Service.CreateAsync(new ProjectWriteRequest
            {
                Name = "Sample project",
                CustomerDisplayName = CustomerSentinel,
                Notes = NoteSentinel,
                DefaultMarkupPercent = 30m,
                UsdToInrRate = 80m,
                ExchangeRateSourceNote = RateNoteSentinel,
                TaxLabel = "GST extra"
            }, "Alex Admin");
            var projectId = created.Value!.Id;

            var line = await harness.Service.AddLineAsync(projectId, new ProjectLineWriteRequest
            {
                PartNumber = "PN-1",
                Description = "Bracket",
                Kind = "manufactured",
                PilotQuantity = 2,
                Status = "pendingSupplier",
                CustomerNeed = "Confirm the hole size",
                LeadTime = "3 weeks",
                Shipping = "pending",
                FileLinks = new List<ProjectFileLinkWriteRequest>
                {
                    new() { Url = "https://files.example/drawing.pdf", Label = "Drawing" }
                },
                Options = new List<ProjectOptionWriteRequest>
                {
                    new()
                    {
                        Label = "PETG",
                        SupplierName = SupplierSentinel,
                        UnitCost = 10.01m,
                        CostCurrency = "usd",
                        CustomerNote = "Matte black"
                    },
                    new() { Label = "ABS" }
                }
            }, "Alex Admin");

            await harness.Service.AddOptionAsync(projectId, line.Value!.Id, new ProjectOptionWriteRequest
            {
                Label = "Nylon",
                SupplierName = "SECOND_SUPPLIER_SENTINEL",
                UnitCost = 80m,
                CostCurrency = "inr",
                MarkupPercentOverride = 25m
            }, "Alex Admin");

            var share = await harness.Service.CreateShareAsync(projectId, "Alex Admin");
            var token = share.Value!.Token;

            var stored = await harness.Db.Projects.AsNoTracking().SingleAsync();
            Assert.Equal(ProjectShareTokens.HashHex(token), stored.ShareTokenHash);
            Assert.Equal(64, stored.ShareTokenHash!.Length);
            Assert.NotEqual(token, stored.ShareTokenHash);
            foreach (var property in typeof(Project).GetProperties().Where(item => item.PropertyType == typeof(string)))
            {
                var value = property.GetValue(stored) as string;
                Assert.DoesNotContain(token, value ?? "", StringComparison.Ordinal);
            }

            var admin = await harness.Service.GetAsync(projectId);
            var adminJson = JsonSerializer.Serialize(admin.Value, JsonOptions());
            Assert.Contains(SupplierSentinel, adminJson, StringComparison.Ordinal);

            var hit = await harness.Service.ReadPublicAsync(token, includeBody: true);
            var json = JsonSerializer.Serialize(hit!.Body, JsonOptions());
            using var document = JsonDocument.Parse(json);

            AssertAbsent(json, SupplierSentinel);
            AssertAbsent(json, "SECOND_SUPPLIER_SENTINEL");
            AssertAbsent(json, NoteSentinel);
            AssertAbsent(json, RateNoteSentinel);
            AssertAbsent(json, CustomerSentinel);
            AssertAbsent(json, token);
            AssertAbsent(json, "10.01");
            AssertAbsent(json, "Alex Admin");
            Assert.DoesNotContain("\"changedBy\"", json, StringComparison.OrdinalIgnoreCase);
            AssertAbsent(json, stored.ShareTokenHash);
            AssertNoForbiddenProperties(document.RootElement);

            Assert.Contains("\"unitPriceUsd\":13.01", json, StringComparison.Ordinal);
            Assert.Contains("\"unitPriceInr\":1040.80", json, StringComparison.Ordinal);
            Assert.Contains("\"linePriceUsd\":26.02", json, StringComparison.Ordinal);
            Assert.Contains("\"linePriceInr\":2081.60", json, StringComparison.Ordinal);
            Assert.Contains("\"unitPriceUsd\":1.25", json, StringComparison.Ordinal);
            Assert.Contains("\"taxLabel\":\"GST extra\"", json, StringComparison.Ordinal);
            Assert.Contains("\"customerNeed\":\"Confirm the hole size\"", json, StringComparison.Ordinal);
            Assert.Contains("\"shipping\":\"pending\"", json, StringComparison.Ordinal);
            Assert.Contains("https://files.example/drawing.pdf", json, StringComparison.Ordinal);
            Assert.Contains("\"unitPriceUsd\":null", json, StringComparison.Ordinal);
            Assert.DoesNotContain("customerDisplayName", json, StringComparison.Ordinal);
            Assert.DoesNotContain("exchangeRateSourceNote", json, StringComparison.Ordinal);

            var header = await harness.Service.ReadPublicAsync(token, includeBody: false);
            Assert.NotNull(header);
            Assert.Null(header!.Body);
            Assert.True(ProjectCacheValidators.IsNotModified(header.Version, header.UpdatedAt, "W/\"" + header.Version + "\"", header.UpdatedAt));

            harness.Db.ProjectChanges.Add(new ProjectChange
            {
                ProjectId = projectId,
                Field = "supplierName",
                NewValue = SupplierSentinel,
                ChangedBy = "Alex Admin",
                CustomerVisible = true,
                CreatedDate = DateTime.UtcNow,
                LastModified = DateTime.UtcNow
            });
            await harness.Db.SaveChangesAsync();

            var afterRogue = JsonSerializer.Serialize((await harness.Service.ReadPublicAsync(token, includeBody: true))!.Body, JsonOptions());
            AssertAbsent(afterRogue, SupplierSentinel);
            Assert.DoesNotContain("\"field\":\"supplierName\"", afterRogue, StringComparison.Ordinal);
            Assert.Contains("\"field\":\"created\"", afterRogue, StringComparison.Ordinal);

            await harness.Service.RevokeShareAsync(projectId, "Alex Admin");
            Assert.Null(await harness.Service.ReadPublicAsync(token, includeBody: true));

            var rotated = await harness.Service.RotateShareAsync(projectId, "Alex Admin");
            Assert.Null(await harness.Service.ReadPublicAsync(token, includeBody: false));
            Assert.NotNull(await harness.Service.ReadPublicAsync(rotated.Value!.Token, includeBody: false));
            Assert.Null(await harness.Service.ReadPublicAsync("not-a-real-token", includeBody: false));

            var detail = JsonSerializer.Serialize((await harness.Service.GetAsync(projectId)).Value, JsonOptions());
            Assert.DoesNotContain(token, detail, StringComparison.Ordinal);
            Assert.DoesNotContain(rotated.Value.Token, detail, StringComparison.Ordinal);
        }

        [Fact]
        public async Task CsvUpsertAndBulkStatusAreCustomerVisibleWithoutSupplier()
        {
            await using var harness = await ProjectHarness.Create();
            var project = await harness.Service.CreateAsync(new ProjectWriteRequest { Name = "Import sample", DefaultMarkupPercent = 30m, UsdToInrRate = 80m }, "Alex Admin");
            var id = project.Value!.Id;
            var csv = """
                partNumber,description,kind,qty,optionLabel,status,customerNeed,supplier,unitCost,costCurrency,leadTime,shipping,fileLink
                PN-9,First,manufactured,1,PETG,pendingSupplier,Need a drawing,INTERNAL_SUPPLIER_SENTINEL,10,USD,2 weeks,pending,https://files.example/a.pdf
                PN-9,Renamed,purchased,3,ABS,awaitingCustomer,,OTHER_SUPPLIER_SENTINEL,5,USD,4 weeks,pending,https://files.example/b.pdf
                """;

            var imported = await harness.Service.ImportAsync(id, csv, "Alex Admin");
            Assert.Null(imported.Error);
            Assert.Equal(1, imported.Value!.CreatedLines);
            Assert.Equal(1, imported.Value.UpdatedLines);
            Assert.Equal(2, imported.Value.CreatedOptions);
            Assert.Empty(imported.Value.Issues);

            var stable = """
                partNumber,description,kind,qty,optionLabel,status,supplier,unitCost,costCurrency,leadTime,shipping
                PN-9,Renamed,purchased,3,PETG,awaitingCustomer,INTERNAL_SUPPLIER_SENTINEL,10,USD,4 weeks,pending
                """;
            var again = await harness.Service.ImportAsync(id, stable, "Alex Admin");
            Assert.Null(again.Error);
            Assert.Equal(0, again.Value!.CreatedLines);
            Assert.Equal(0, again.Value.UpdatedLines);
            Assert.Equal(0, again.Value.CreatedOptions);

            var detail = await harness.Service.GetAsync(id);
            var line = Assert.Single(detail.Value!.Lines);
            Assert.Equal("Renamed", line.Description);
            Assert.Equal("purchased", line.Kind);
            Assert.Equal(3, line.PilotQuantity);
            Assert.Equal("awaitingCustomer", line.Status);
            Assert.Equal(2, line.Options.Count);
            Assert.Equal(2, line.FileLinks.Count);

            var bulk = await harness.Service.BulkUpdateAsync(id, new ProjectLineBulkUpdate
            {
                LineIds = new List<int> { line.Id },
                SetStatus = true,
                Status = "quoted",
                SetShipping = true,
                Shipping = "pending"
            }, "Alex Admin");
            Assert.Equal(1, bulk.Value!.Updated);

            var share = await harness.Service.CreateShareAsync(id, "Alex Admin");
            var json = JsonSerializer.Serialize((await harness.Service.ReadPublicAsync(share.Value!.Token, includeBody: true))!.Body, JsonOptions());
            Assert.Contains("\"status\":\"quoted\"", json, StringComparison.Ordinal);
            Assert.Contains("\"field\":\"status\"", json, StringComparison.Ordinal);
            AssertAbsent(json, SupplierSentinel);
            AssertAbsent(json, "OTHER_SUPPLIER_SENTINEL");
            using var document = JsonDocument.Parse(json);
            AssertNoForbiddenProperties(document.RootElement);
        }

        private static void AssertAbsent(string json, string secret)
        {
            Assert.DoesNotContain(secret, json, StringComparison.OrdinalIgnoreCase);
        }

        private static void AssertNoForbiddenProperties(JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in element.EnumerateObject())
                {
                    var compact = property.Name.ToLowerInvariant();
                    Assert.DoesNotContain(ForbiddenNameFragments, fragment => compact.Contains(fragment, StringComparison.Ordinal));
                    AssertNoForbiddenProperties(property.Value);
                }
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in element.EnumerateArray())
                {
                    AssertNoForbiddenProperties(item);
                }
            }
        }

        private static JsonSerializerOptions JsonOptions() => new(JsonSerializerDefaults.Web);

        internal static Task<ProjectHarness> OpenHarness() => ProjectHarness.Create();

        private static IEnumerable<string> PropertyNames(Type type)
        {
            var seen = new HashSet<Type>();
            var names = new List<string>();
            Walk(type, seen, names);
            return names;
        }

        private static void Walk(Type type, HashSet<Type> seen, List<string> names)
        {
            if (!seen.Add(type))
            {
                return;
            }

            foreach (var property in type.GetProperties())
            {
                names.Add(property.Name);
                var next = property.PropertyType;
                if (next.IsGenericType)
                {
                    next = next.GetGenericArguments()[0];
                }

                if (next.Namespace?.StartsWith("Vectarr.Palooza.Classes", StringComparison.Ordinal) == true)
                {
                    Walk(next, seen, names);
                }
            }
        }

        internal sealed class ProjectHarness : IAsyncDisposable
        {
            public required SqliteConnection Connection { get; init; }
            public required VectarrPostgresDBContext Db { get; init; }
            public required ProjectService Service { get; init; }

            public static async Task<ProjectHarness> Create()
            {
                var connection = new SqliteConnection("Data Source=:memory:");
                await connection.OpenAsync();
                var options = new DbContextOptionsBuilder<VectarrPostgresDBContext>().UseSqlite(connection).Options;
                var db = new VectarrPostgresDBContext(options);
                await db.Database.EnsureCreatedAsync();
                return new ProjectHarness { Connection = connection, Db = db, Service = new ProjectService(db) };
            }

            public async ValueTask DisposeAsync()
            {
                await Db.DisposeAsync();
                await Connection.DisposeAsync();
            }
        }
    }
}
