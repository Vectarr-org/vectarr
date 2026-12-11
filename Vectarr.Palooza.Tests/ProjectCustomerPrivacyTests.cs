using System.Text.Json;
using Vectarr.Palooza.Classes.Projects;
using Vectarr.Palooza.Model;
using Xunit;

namespace Vectarr.Palooza.Tests
{
    public class ProjectCustomerPrivacyTests
    {
        private const string AdminName = "Riley Admin";
        private const string AdminEmail = "riley.admin@example.com";

        [Theory]
        [InlineData("3 weeks", false)]
        [InlineData("pending", false)]
        [InlineData("PETG", false)]
        [InlineData("Matte black", false)]
        [InlineData("10-12 days", false)]
        [InlineData("email the shop at shop@supplier.example", true)]
        [InlineData("call +1 (415) 555-0199", true)]
        [InlineData("415-555-0199", true)]
        [InlineData("see https://supplier.example/contact", true)]
        [InlineData("www.supplier.example", true)]
        [InlineData("supplier.com", true)]
        public void ContactDetailsAreDetectedOnlyInCustomerText(string value, bool contact)
        {
            Assert.Equal(contact, ProjectCustomerText.ContainsContact(value));
        }

        [Fact]
        public async Task PublicSharePayloadOmitsAdminNameAndEmail()
        {
            await using var harness = await PublicProjectSerializationTests.OpenHarness();
            var actor = AdminName + " " + AdminEmail;
            var created = await harness.Service.CreateAsync(new ProjectWriteRequest { Name = "Sample project" }, actor);
            await harness.Service.AddLineAsync(created.Value!.Id, new ProjectLineWriteRequest
            {
                PartNumber = "PN-1",
                Description = "Bracket",
                Kind = "manufactured",
                PilotQuantity = 1,
                Status = "pendingSupplier",
                LeadTime = "3 weeks",
                Shipping = "pending",
                Options = new List<ProjectOptionWriteRequest> { new() { Label = "PETG", UnitCost = 10m, CostCurrency = "usd" } }
            }, actor);

            var share = await harness.Service.CreateShareAsync(created.Value.Id, actor);
            var json = JsonSerializer.Serialize(
                (await harness.Service.ReadPublicAsync(share.Value!.Token, includeBody: true))!.Body,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));

            Assert.DoesNotContain(AdminName, json, StringComparison.Ordinal);
            Assert.DoesNotContain(AdminEmail, json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("\"changedBy\"", json, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("\"field\":\"created\"", json, StringComparison.Ordinal);

            var adminJson = JsonSerializer.Serialize(
                (await harness.Service.GetAsync(created.Value.Id)).Value,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.Contains(AdminName, adminJson, StringComparison.Ordinal);
            Assert.Contains(AdminEmail, adminJson, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("\"changedBy\"", adminJson, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task CustomerFieldsRejectEmailPhoneAndUrl()
        {
            await using var harness = await PublicProjectSerializationTests.OpenHarness();
            var created = await harness.Service.CreateAsync(new ProjectWriteRequest { Name = "Sample project" }, "Vectarr");
            var id = created.Value!.Id;

            var email = await harness.Service.AddLineAsync(id, Line("shop@supplier.example", "pending", "PETG", "Matte black"), "Vectarr");
            Assert.Contains("email", email.Error, StringComparison.OrdinalIgnoreCase);
            Assert.Null(email.Value);

            var phone = await harness.Service.AddLineAsync(id, Line("3 weeks", "415-555-0199", "PETG", null), "Vectarr");
            Assert.Contains("phone", phone.Error, StringComparison.OrdinalIgnoreCase);

            var note = await harness.Service.AddLineAsync(id, Line("3 weeks", "pending", "PETG", "https://supplier.example/contact"), "Vectarr");
            Assert.Contains("web address", note.Error, StringComparison.OrdinalIgnoreCase);

            var label = await harness.Service.AddLineAsync(id, Line("3 weeks", "pending", "www.supplier.example", null), "Vectarr");
            Assert.Contains("web address", label.Error, StringComparison.OrdinalIgnoreCase);

            var saved = await harness.Service.AddLineAsync(id, Line("3 weeks", "pending", "PETG", "Matte black"), "Vectarr");
            Assert.Null(saved.Error);
            Assert.Equal("3 weeks", saved.Value!.LeadTime);

            var bulk = await harness.Service.BulkUpdateAsync(id, new ProjectLineBulkUpdate
            {
                LineIds = new List<int> { saved.Value.Id },
                SetShipping = true,
                Shipping = "call +1 415 555 0199"
            }, "Vectarr");
            Assert.Contains("phone", bulk.Error, StringComparison.OrdinalIgnoreCase);

            var imported = await harness.Service.ImportAsync(id, """
                partNumber,description,leadTime
                PN-9,Widget,email buyer@supplier.example
                """, "Vectarr");
            Assert.NotEmpty(imported.Value!.Issues);
            Assert.Contains("email", imported.Value.Issues[0].Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task StoredContactTextIsLeftOffThePublicPayload()
        {
            await using var harness = await PublicProjectSerializationTests.OpenHarness();
            var created = await harness.Service.CreateAsync(new ProjectWriteRequest { Name = "Sample project" }, "Vectarr");
            var line = await harness.Service.AddLineAsync(created.Value!.Id, Line("3 weeks", "pending", "PETG", "Matte black"), "Vectarr");
            var stored = await harness.Db.ProjectLines.FindAsync(line.Value!.Id);
            stored!.LeadTime = "email shop@supplier.example";
            stored.Shipping = "https://supplier.example/ship";
            var option = await harness.Db.ProjectLineOptions.FindAsync(line.Value.Options[0].Id);
            option!.CustomerNote = "call 415-555-0199";
            option.Label = "see www.supplier.example";
            await harness.Db.SaveChangesAsync();

            var share = await harness.Service.CreateShareAsync(created.Value.Id, "Vectarr");
            var json = JsonSerializer.Serialize(
                (await harness.Service.ReadPublicAsync(share.Value!.Token, includeBody: true))!.Body,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));

            Assert.DoesNotContain("shop@supplier.example", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("supplier.example", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("415-555-0199", json, StringComparison.Ordinal);
            Assert.Contains("https://files.example/drawing.pdf", json, StringComparison.Ordinal);
        }

        private static ProjectLineWriteRequest Line(string leadTime, string shipping, string label, string? note) => new()
        {
            PartNumber = "PN-1",
            Description = "Bracket",
            Kind = "manufactured",
            PilotQuantity = 1,
            Status = "quoted",
            LeadTime = leadTime,
            Shipping = shipping,
            FileLinks = new List<ProjectFileLinkWriteRequest>
            {
                new() { Url = "https://files.example/drawing.pdf", Label = "Drawing" }
            },
            Options = new List<ProjectOptionWriteRequest>
            {
                new() { Label = label, CustomerNote = note, UnitCost = 10m, CostCurrency = "usd" }
            }
        };
    }
}
