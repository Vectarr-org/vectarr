using System.IO.Compression;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.Model;
using Xunit;

namespace Vectarr.Palooza.Tests
{
    public class PackageUploadValidatorTests
    {
        [Fact]
        public void SyntheticPackageIsValidWithWarningsAndExactCounts()
        {
            var bytes = SyntheticPackageFixture.Zip();
            using var stream = new MemoryStream(bytes);
            var report = PackageUploadValidator.CheckZip(BidLotZipInspector.Read(stream));

            Assert.Equal(PackageUploadOutcomes.ValidWithWarnings, report.Outcome);
            Assert.Equal(SyntheticPackageFixture.LotCount, report.Counts.LotCount);
            Assert.Equal(SyntheticPackageFixture.PartCount, report.Counts.PartCount);
            Assert.Equal(SyntheticPackageFixture.PieceCount, report.Counts.PieceCount);
            Assert.Equal(SyntheticPackageFixture.PartFileCount, report.Counts.PartFileCount);
            Assert.Equal(SyntheticPackageFixture.ReferenceFileCount, report.Counts.ReferenceFileCount);
            Assert.Equal(0, report.Counts.ErrorCount);
            Assert.Equal(SyntheticPackageFixture.FileCountMismatchLots, report.Counts.WarningCount);
            Assert.Equal(2, report.Lots.Count(lot => lot.FinishingOnly));
            Assert.All(report.Lots.Where(lot => lot.FinishingOnly), lot => Assert.Equal(0, lot.PartFileCount));
            Assert.Contains(report.Warnings, issue => issue.Code == BidLotIssueCode.Manifest && issue.Message.Contains("file_count", StringComparison.Ordinal));
            Assert.DoesNotContain(report.Warnings, issue => issue.Code == BidLotIssueCode.NoFile);
            Assert.DoesNotContain(report.Errors, issue => issue.Code == BidLotIssueCode.MissingFile);
        }

        [Fact]
        public void MissingReferencedFileIsAnError()
        {
            var report = PackageUploadValidator.Check(
                "part_number,qty,material,lot_id,file_name\nPN-1,1,6061-T6,LOT-1,missing.step\n",
                "csv",
                null,
                [File("other.step")]);

            Assert.Equal(PackageUploadOutcomes.Invalid, report.Outcome);
            Assert.Contains(report.Errors, issue => issue.Code == BidLotIssueCode.MissingFile && issue.File == "missing.step");
        }

        [Fact]
        public void PartPieceAndLotCountsThatDisagreeAreWarnings()
        {
            var manifest = "part_number,qty,material,lot_id,lot_name,file_name\nPN-1,2,6061-T6,LOT-1,Lot one,PN-1.step\nPN-2,3,6061-T6,LOT-1,Lot one,PN-2.step\n";
            var catalog = "lot_id,lot_name,kind,part_count,piece_count,parts,reference_files\nLOT-1,Lot one,manufactured,9,100,PN-1,notes.pdf\nLOT-9,Empty lot,finishing,1,1,PN-9,\n";
            var report = PackageUploadValidator.Check(manifest, "csv", catalog, [File("PN-1.step"), File("PN-2.step"), File("notes.pdf")]);

            Assert.Equal(PackageUploadOutcomes.ValidWithWarnings, report.Outcome);
            Assert.Contains(report.Warnings, issue => issue.Message.Contains("9 parts", StringComparison.Ordinal));
            Assert.Contains(report.Warnings, issue => issue.Message.Contains("100 pieces", StringComparison.Ordinal));
            Assert.Contains(report.Warnings, issue => issue.Code == BidLotIssueCode.Catalog && issue.Message.Contains("LOT-9", StringComparison.Ordinal));
        }

        [Fact]
        public void ManifestLotMissingFromLotsCsvIsAWarning()
        {
            var manifest = "part_number,qty,lot_id\nPN-1,1,LOT-1\nPN-2,1,LOT-2\n";
            var catalog = "lot_id,lot_name,part_count,piece_count\nLOT-1,Lot one,1,1\n";
            var report = PackageUploadValidator.Check(manifest, "csv", catalog, []);

            Assert.Contains(report.Warnings, issue => issue.Code == BidLotIssueCode.Catalog && issue.Message.Contains("LOT-2", StringComparison.Ordinal));
        }

        [Fact]
        public void BadExtensionZeroByteAndQuantityAndMaterialAreRejected()
        {
            var badExtension = PackageUploadValidator.Check(
                "part_number,qty,file_name\nPN-1,1,shell.exe\n",
                "csv",
                null,
                [File("shell.exe")]);
            Assert.Contains(badExtension.Errors, issue => issue.Code == BidLotIssueCode.BadExtension);

            var empty = PackageUploadValidator.Check(
                "part_number,qty,file_name\nPN-1,1,PN-1.step\n",
                "csv",
                null,
                [File("PN-1.step", 0)]);
            Assert.Contains(empty.Errors, issue => issue.Code == BidLotIssueCode.EmptyFile);

            var quantity = PackageUploadValidator.Check("part_number,qty\nPN-1,0\nPN-2,-3\nPN-3,1.5\nPN-4,two\n", "csv", null, []);
            Assert.Equal(4, quantity.Errors.Count(issue => issue.Code == BidLotIssueCode.BadRow && issue.Message.Contains("quantity", StringComparison.Ordinal)));

            var columns = PackageUploadValidator.Check("name,notes\nHub,none\n", "csv", null, []);
            Assert.Contains(columns.Errors, issue => issue.Code == BidLotIssueCode.Manifest && issue.Message.Contains("partNumber", StringComparison.Ordinal));

            var material = new string('A', 200);
            var accepted = PackageUploadValidator.Check("part_number,qty,material\nPN-1,1," + material + "\n", "csv", null, []);
            Assert.DoesNotContain(accepted.Errors, issue => issue.Code is BidLotIssueCode.BadRow or BidLotIssueCode.BadMaterial);
            Assert.Equal(material, accepted.Assembly.Lots[0].Parts[0].Material);

            var tooLong = PackageUploadValidator.Check("part_number,qty,material\nPN-1,1," + new string('B', 501) + "\n", "csv", null, []);
            Assert.Contains(tooLong.Errors, issue => issue.Message.Contains("500", StringComparison.Ordinal));

            var garbage = PackageUploadValidator.Check("part_number,qty,material\nPN-1,1,@@@\n", "csv", null, []);
            Assert.Contains(garbage.Errors, issue => issue.Code == BidLotIssueCode.BadMaterial);
        }

        [Fact]
        public void MaterialMayUseSemicolonsAndEqualsSigns()
        {
            const string material = "Steel sheet 2.0 mm, IS 2062 E250 (= S235JR); weldable";
            var report = PackageUploadValidator.Check("part_number,qty,material\nPN-1,1,\"" + material + "\"\n", "csv", null, []);

            Assert.Empty(report.Errors);
            Assert.Equal(material, report.Assembly.Lots[0].Parts[0].Material);
        }

        [Theory]
        [InlineData("process_detail", "processDetail", nameof(BidLotPart.ProcessDetail))]
        [InlineData("thickness_mm", "thicknessMm", nameof(BidLotPart.ThicknessMm))]
        [InlineData("size_mm", "sizeMm", nameof(BidLotPart.SizeMm))]
        [InlineData("hands", "hands", nameof(BidLotPart.Hands))]
        [InlineData("finish_code", "finishCode", nameof(BidLotPart.FinishCode))]
        [InlineData("finish_text", "finishText", nameof(BidLotPart.FinishText))]
        [InlineData("finish_lot_id", "finishLotId", nameof(BidLotPart.FinishLotId))]
        public void PartTextIsCheckedAgainstTheDatabaseColumn(string column, string field, string property)
        {
            var max = ColumnLength(typeof(BidLotPart), property);
            PackageUploadReport Check(int length) => PackageUploadValidator.Check(
                "part_number,qty," + column + "\nPN-1,1," + new string('A', length) + "\n", "csv", null, []);

            Assert.Empty(Check(max).Errors);
            var error = Assert.Single(Check(max + 1).Errors);
            Assert.Equal(BidLotIssueCode.BadRow, error.Code);
            Assert.Equal("PN-1", error.PartNumber);
            Assert.Equal(field + " is longer than " + max + " characters.", error.Message);
        }

        [Theory]
        [InlineData("kind", nameof(BidLot.Kind))]
        [InlineData("process", nameof(BidLot.Process))]
        [InlineData("folder", nameof(BidLot.Folder))]
        public void LotTextIsCheckedAgainstTheDatabaseColumn(string column, string property)
        {
            var max = ColumnLength(typeof(BidLot), property);
            PackageUploadReport Check(int length) => PackageUploadValidator.Check(
                "part_number,qty,lot_id\nPN-1,1,LOT-1\n", "csv",
                "lot_id,lot_name," + column + "\nLOT-1,Lot one," + new string('A', length) + "\n", []);

            Assert.Empty(Check(max).Errors);
            var error = Assert.Single(Check(max + 1).Errors);
            Assert.Equal(column + " is longer than " + max + " characters.", error.Message);
        }

        private static int ColumnLength(Type entity, string property)
        {
            var options = new DbContextOptionsBuilder<VectarrPostgresDBContext>()
                .UseNpgsql("Host=127.0.0.1;Database=vectarr_model_check;Username=vectarr")
                .Options;
            using var db = new VectarrPostgresDBContext(options);
            return db.Model.FindEntityType(entity)!.FindProperty(property)!.GetMaxLength()!.Value;
        }

        [Fact]
        public void OneFileMayAttachToSeveralPartsAndLots()
        {
            var manifest = "part_number,qty,lot_id,file_name\nPN-1,1,LOT-1,shared/plate.step\nPN-2,2,LOT-2,shared/plate.step\n";
            var catalog = "lot_id,lot_name,part_count,piece_count,reference_files\nLOT-1,One,1,1,shared/plate.step\nLOT-2,Two,1,2,\n";
            var report = PackageUploadValidator.Check(manifest, "csv", catalog, [File("shared/plate.step")]);

            Assert.Equal(PackageUploadOutcomes.Valid, report.Outcome);
            Assert.Equal(2, report.Counts.PartFileCount);
            Assert.Equal(1, report.Counts.ReferenceFileCount);
            Assert.All(report.Assembly.PartMatches, match => Assert.Equal("shared/plate.step", match.Files[0].RelativePath));
            Assert.DoesNotContain(report.Errors, issue => issue.Code == BidLotIssueCode.MissingFile);
        }

        [Fact]
        public void LotReferenceFilesAreNotCountedAsPartFiles()
        {
            var report = PackageUploadValidator.Check(
                BidLotManifestTemplate.Csv,
                "csv",
                BidLotManifestTemplate.LotsCsv,
                [
                    File("lots/LOT-04_example/MC-048/MC-048_a.step"),
                    File("lots/LOT-04_example/MC-048/MC-048_b_LH.step"),
                    File("lots/LOT-04_example/MC-048/MC-048.pdf"),
                    File("lots/LOT-04_example/MC-049/MC-049.dxf"),
                    File("_reference/LOT-04-notes.pdf")
                ]);

            Assert.Equal(4, report.Counts.PartFileCount);
            Assert.Equal(1, report.Counts.ReferenceFileCount);
            Assert.Equal(4, report.Lots.Single(lot => lot.LotId == "LOT-04").PartFileCount);
            Assert.Equal(1, report.Lots.Single(lot => lot.LotId == "LOT-04").ReferenceFileCount);
            Assert.True(report.Lots.Single(lot => lot.LotId == "LOT-09").FinishingOnly);
            Assert.DoesNotContain(report.Warnings, issue => issue.Code == BidLotIssueCode.NoFile);
        }

        [Fact]
        public void FinishingOnlyLotWithoutCadIsValid()
        {
            var manifest = "part_number,qty,material,process,lot_id,file_count\nFN-1,4,1018,zinc plating,LOT-F,0\n";
            var catalog = "lot_id,lot_name,kind,process,part_count,piece_count\nLOT-F,Finish only,finishing,zinc plating,1,4\n";
            var report = PackageUploadValidator.Check(manifest, "csv", catalog, []);

            Assert.Equal(PackageUploadOutcomes.Valid, report.Outcome);
            Assert.True(report.Lots[0].FinishingOnly);
            Assert.Equal(0, report.Counts.PartFileCount);
            Assert.Equal(0, report.Counts.ReferenceFileCount);
        }

        [Fact]
        public void CsvWinsWhenJsonDisagreesAndTheConflictIsReported()
        {
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            {
                Write(zip, "manifest.csv", "part_number,qty,material,lot_id\nPN-1,2,6061-T6,LOT-1\n");
                Write(zip, "manifest.json", """{"parts":[{"partNumber":"PN-1","quantity":9,"material":"POM","lotId":"LOT-1"}]}""");
                Write(zip, "PN-1.step", "STEP");
            }

            stream.Position = 0;
            var inspection = BidLotZipInspector.Read(stream);
            Assert.Equal("csv", inspection.ManifestFormat);
            Assert.Contains("PN-1,2,", inspection.ManifestText, StringComparison.Ordinal);
            var report = PackageUploadValidator.CheckZip(inspection);
            Assert.Equal(2, report.Assembly.Lots[0].Parts[0].Quantity);
            Assert.Contains(report.Warnings, issue => issue.Code == BidLotIssueCode.ManifestConflict);
            Assert.Equal(PackageUploadOutcomes.ValidWithWarnings, report.Outcome);
        }

        [Fact]
        public void AgreeingJsonAndCsvDoNotConflict()
        {
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            {
                Write(zip, "manifest.csv", "part_number,qty,lot_id\nPN-1,2,LOT-1\n");
                Write(zip, "manifest.json", """{"parts":[{"partNumber":"PN-1","quantity":2,"lotId":"LOT-1"}]}""");
            }

            stream.Position = 0;
            var report = PackageUploadValidator.CheckZip(BidLotZipInspector.Read(stream));
            Assert.DoesNotContain(report.Warnings, issue => issue.Code == BidLotIssueCode.ManifestConflict);
            Assert.Equal(2, report.Assembly.Lots[0].Parts[0].Quantity);
        }

        [Fact]
        public void UnreadableZipEntryIsAnError()
        {
            var bytes = BrokenStepZip();
            using var stream = new MemoryStream(bytes);
            var inspection = BidLotZipInspector.Read(stream);
            Assert.Contains(inspection.Issues, issue => issue.Code == BidLotIssueCode.Unreadable);
            var report = PackageUploadValidator.CheckZip(inspection);
            Assert.Equal(PackageUploadOutcomes.Invalid, report.Outcome);
            Assert.Contains(report.Errors, issue => issue.Code == BidLotIssueCode.Unreadable);
        }

        private static BidLotIncomingFile File(string path, int length = 8)
        {
            return new BidLotIncomingFile
            {
                RelativePath = path,
                FileName = Path.GetFileName(path),
                Length = length,
                Sha256 = new string('a', 64)
            };
        }

        private static void Write(ZipArchive zip, string name, string text)
        {
            var entry = zip.CreateEntry(name);
            using var writer = new StreamWriter(entry.Open());
            writer.Write(text);
        }

        private static byte[] BrokenStepZip()
        {
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            {
                Write(zip, "manifest.csv", "part_number,qty\nPN-1,1\n");
                var entry = zip.CreateEntry("PN-1.step", CompressionLevel.Optimal);
                using var output = entry.Open();
                var payload = new byte[400];
                for (var i = 0; i < payload.Length; i++)
                {
                    payload[i] = (byte)(i * 17 + 3);
                }

                output.Write(payload, 0, payload.Length);
            }

            var bytes = stream.ToArray();
            var name = Encoding.ASCII.GetBytes("PN-1.step");
            var index = IndexOf(bytes, name);
            Assert.True(index > 0);
            var data = index + name.Length;
            for (var i = 0; i < 80; i++)
            {
                bytes[data + 10 + i] = 0xFF;
            }

            return bytes;
        }

        private static int IndexOf(byte[] haystack, byte[] needle)
        {
            for (var i = 0; i <= haystack.Length - needle.Length; i++)
            {
                var match = true;
                for (var j = 0; j < needle.Length; j++)
                {
                    if (haystack[i + j] != needle[j])
                    {
                        match = false;
                        break;
                    }
                }

                if (match)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
