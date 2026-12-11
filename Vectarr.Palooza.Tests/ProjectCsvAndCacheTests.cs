using Vectarr.Palooza.Classes.Projects;
using Vectarr.Palooza.CoreClasses.Enums;
using Xunit;

namespace Vectarr.Palooza.Tests
{
    public class ProjectCsvAndCacheTests
    {
        [Fact]
        public void CanonicalHeaderCoversTheImportColumns()
        {
            Assert.Equal(
                "partNumber,description,kind,qty,optionLabel,status,customerNeed,supplier,unitCost,costCurrency,leadTime,shipping,fileLink",
                ProjectCsv.CanonicalHeader);
        }

        [Fact]
        public void ParsesAliasesQuotesAndRejectsBadLinks()
        {
            var csv = """
                Part Number,Description,Type,Pilot Qty,Option,Status,What we need,Supplier Name,Unit Cost,Currency,Lead Time,Shipping,File Link
                PN-1,"Bracket, left",purchased,4,PETG,Quoted,Send the STEP,Example Supplier,"1,234.50",INR,3 weeks,pending,https://files.example/a.pdf
                ,missing part,,,,,,,,
                PN-2,Widget,manufactured,2,,,,,,10,USD,,,javascript:alert(1)
                """;

            var parsed = ProjectCsv.Parse(csv);

            Assert.Equal(2, parsed.Issues.Count);
            var row = Assert.Single(parsed.Rows);
            Assert.Equal("PN-1", row.PartNumber);
            Assert.Equal("Bracket, left", row.Description);
            Assert.Equal(ProjectLineKind.Purchased, row.Kind);
            Assert.Equal(4, row.Quantity);
            Assert.Equal("PETG", row.OptionLabel);
            Assert.Equal(ProjectLineStatus.Quoted, row.Status);
            Assert.Equal("Send the STEP", row.CustomerNeed);
            Assert.Equal("Example Supplier", row.Supplier);
            Assert.Equal(1234.50m, row.UnitCost);
            Assert.True(row.UnitCostProvided);
            Assert.Equal(ProjectCostCurrency.Inr, row.CostCurrency);
            Assert.Equal("3 weeks", row.LeadTime);
            Assert.Equal("pending", row.Shipping);
            Assert.Equal("https://files.example/a.pdf", row.FileLink);
        }

        [Fact]
        public void BlankCostIsNotAZeroCost()
        {
            var parsed = ProjectCsv.Parse("partNumber,unitCost\nPN-1,\n");
            var row = Assert.Single(parsed.Rows);
            Assert.False(row.UnitCostProvided);
            Assert.Null(row.UnitCost);
        }

        [Fact]
        public void BulkUpdateAppliesOnlyPresentFields()
        {
            var json = """{"lineIds":[3,3,8],"shipping":"pending","customerNeed":""}""";
            Assert.True(ProjectBulkUpdateParser.TryParse(json, out var update, out var error));
            Assert.Null(error);
            Assert.Equal(new[] { 3, 3, 8 }, update!.LineIds);
            Assert.False(update.SetStatus);
            Assert.True(update.SetShipping);
            Assert.Equal("pending", update.Shipping);
            Assert.True(update.SetCustomerNeed);
            Assert.Equal("", update.CustomerNeed);
        }

        [Fact]
        public void UpdatedSinceAndWeakEtagBothCountAsUnchanged()
        {
            var at = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            var version = ProjectCacheValidators.Version(9, at);

            Assert.True(ProjectCacheValidators.IsNotModified(version, at, null, new DateTimeOffset(at)));
            Assert.False(ProjectCacheValidators.IsNotModified(version, at, null, new DateTimeOffset(at).AddMilliseconds(-1)));
            Assert.True(ProjectCacheValidators.IsNotModified(version, at, "W/\"" + version + "\"", null));
            Assert.True(ProjectCacheValidators.IsNotModified(version, at, "*", null));
            Assert.False(ProjectCacheValidators.IsNotModified(version, at, "W/\"other\"", null));
        }

        [Theory]
        [InlineData("https://files.example/drawings/a.pdf", true)]
        [InlineData("http://files.example/a", true)]
        [InlineData("javascript:alert(1)", false)]
        [InlineData("file:///tmp/a.pdf", false)]
        [InlineData("https://user:secret@files.example/a", false)]
        [InlineData("not a url", false)]
        public void FileLinksAreHttpOrHttpsOnly(string raw, bool accepted)
        {
            Assert.Equal(accepted, ProjectFileLinks.TryNormalize(raw, out _, out _));
        }
    }
}
