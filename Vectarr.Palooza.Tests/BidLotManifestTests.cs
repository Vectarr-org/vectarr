using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Classes.Files;
using Vectarr.Palooza.Classes.Jobs;
using Vectarr.Palooza.CoreClasses.Enums;
using Vectarr.Palooza.CoreClasses.Wrappers;
using Xunit;

namespace Vectarr.Palooza.Tests
{
    public class BidLotManifestTests
    {
        [Fact]
        public void RealManifestShapeGroupsLotsAndKeepsUnknownColumnsAsNotes()
        {
            var assembly = BidLotAssembler.Assemble(
                BidLotManifestTemplate.Csv,
                "csv",
                BidLotManifestTemplate.LotsCsv,
                null,
                null,
                SampleFiles());

            Assert.DoesNotContain(assembly.Issues, issue => issue.Severity == BidLotIssueSeverity.Error);
            Assert.Equal(2, assembly.Lots.Count);
            var turned = assembly.Lots.Single(lot => lot.ClientReference == "LOT-04");
            Assert.Equal("Example turned lot", turned.Name);
            Assert.Equal("CNC", turned.Process);
            Assert.Equal("Austin", turned.ShipTo!.City);
            Assert.Equal("78702", turned.ShipTo.PostalCode);
            Assert.Contains("_reference/LOT-04-notes.pdf", turned.ReferenceFiles);
            var hub = turned.Parts.Single(part => part.PartNumber == "MC-048");
            Assert.Contains("matte", hub.Notes);
            Assert.Contains("Keep the face square.", hub.Requirements);
            Assert.Equal("LH", hub.Hands);
            Assert.Contains("lots/LOT-04_example/MC-048/MC-048_b_LH.step", hub.Files);
            var hubMatch = assembly.PartMatches.Single(match => match.Part.PartNumber == "MC-048");
            Assert.Equal(3, hubMatch.Files.Count);
            Assert.DoesNotContain(hubMatch.Files, file => file.RelativePath == "_reference/LOT-04-notes.pdf");
            var references = assembly.ReferenceMatches.Single(match => match.LotKey == "LOT-04");
            Assert.Single(references.Files);
            Assert.Equal("_reference/LOT-04-notes.pdf", references.Files[0].RelativePath);
            var finish = assembly.Lots.Single(lot => lot.ClientReference == "LOT-09");
            Assert.Equal("tube", finish.Process);
            Assert.True(finish.Parts.Single().FinishingOnly);
            Assert.DoesNotContain(assembly.Issues, issue => issue.Code == BidLotIssueCode.NoFile);
        }

        [Fact]
        public void ShortJsonManifestStillParses()
        {
            var parsed = BidLotManifestParser.Parse(BidLotManifestTemplate.Json, "json");
            Assert.False(parsed.HasErrors);
            Assert.Equal(2, parsed.Document.Parts.Count);
            Assert.Equal("Pilot bracket set", parsed.Document.Name);
        }

        [Fact]
        public void RelativePathMatchesAndBasenameIsUnique()
        {
            var part = new BidLotManifestPart
            {
                PartNumber = "MC-048",
                Quantity = 1,
                Files = ["lots/LOT-04_example/MC-048/MC-048_a.step"]
            };
            var files = new List<BidLotIncomingFile>
            {
                File("lots/LOT-04_example/MC-048/MC-048_a.step", 12),
                File("other/MC-048_a.step", 4),
                File("notes.txt", 3)
            };

            var exact = BidLotFileMatcher.Match([part], files);
            Assert.Contains(exact.Issues, issue => issue.Code == BidLotIssueCode.BadExtension && issue.File == "notes.txt");
            Assert.Single(exact.Parts[0].Files);
            Assert.Equal("lots/LOT-04_example/MC-048/MC-048_a.step", exact.Parts[0].Files[0].RelativePath);
            Assert.Contains(exact.Issues, issue => issue.Code == BidLotIssueCode.UnmatchedFile);
        }

        [Fact]
        public void ZipSlipAndMacJunkAreNotPartFiles()
        {
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            {
                Write(zip, "manifest.csv", "part_number,qty\nBRK-001,1\n");
                Write(zip, "../evil.step", "nope");
                Write(zip, "__MACOSX/._BRK-001.step", "junk");
                Write(zip, "BRK-001.step", "solid");
            }

            stream.Position = 0;
            var inspection = BidLotZipInspector.Read(stream);
            Assert.DoesNotContain(inspection.Files, file => file.RelativePath.Contains("..", StringComparison.Ordinal));
            Assert.DoesNotContain(inspection.Files, file => file.FileName.StartsWith("._", StringComparison.Ordinal));
            Assert.Contains(inspection.Files, file => file.FileName == "BRK-001.step");
        }

        [Fact]
        public void TwoHundredTwentyEightPartsAcrossFourteenLotsAreAccepted()
        {
            var builder = new StringBuilder();
            builder.AppendLine("part_number,qty,material,process,lot_id,lot_name,ship_to_city,ship_to_state,ship_to_country");
            for (var lot = 1; lot <= 14; lot++)
            {
                for (var part = 1; part <= 16; part++)
                {
                    var number = lot * 100 + part;
                    builder.Append("PN-").Append(number).Append(",2,6061-T6,")
                        .Append(lot % 5 == 0 ? "tube" : lot % 4 == 0 ? "wire" : lot % 3 == 0 ? "sheet" : "CNC")
                        .Append(",LOT-").Append(lot).Append(",Synthetic lot ").Append(lot)
                        .Append(",Austin,TX,US\n");
                }
            }

            for (var extra = 1; extra <= 4; extra++)
            {
                builder.Append("PN-").Append(1500 + extra).Append(",1,POM,print,LOT-14,Synthetic lot 14,Austin,TX,US\n");
            }
            var assembly = BidLotAssembler.Assemble(builder.ToString(), "csv", null, null, null, []);
            Assert.False(assembly.HasErrors);
            Assert.Equal(14, assembly.Lots.Count);
            Assert.Equal(228, assembly.Lots.Sum(lot => lot.Parts.Count));
            Assert.Equal(16, assembly.Lots[0].Parts.Count);
            Assert.Equal(20, assembly.Lots[^1].Parts.Count);
        }

        [Fact]
        public void ProcessKindsCoverShopWords()
        {
            Assert.Equal("cnc", BidLotProcessKind.From("CNC"));
            Assert.Equal("print", BidLotProcessKind.From("FDM print"));
            Assert.Equal("tube", BidLotProcessKind.From("tube"));
            Assert.Equal("wire", BidLotProcessKind.From("wire forming"));
            Assert.Equal("sheet", BidLotProcessKind.From("sheet"));
        }

        [Fact]
        public void ApiKeyStoresOnlyAHash()
        {
            var material = BuyerApiKeyCodec.Create();
            Assert.StartsWith("vbk_", material.Secret);
            Assert.Equal(64, material.Hash.Length);
            Assert.DoesNotContain(material.Secret, material.Hash);
            Assert.True(BuyerApiKeyCodec.Verify(material.Secret, material.Hash));
            Assert.False(BuyerApiKeyCodec.Verify(material.Secret + "x", material.Hash));
            Assert.True(BuyerApiKeyCodec.TryRead(material.Secret, null, out var secret, out var error));
            Assert.Null(error);
            Assert.Equal(material.Secret, secret);
            Assert.False(BuyerApiKeyCodec.TryRead(null, "Bearer " + material.Secret, out _, out _));
        }

        [Fact]
        public void BuyerAndPublicJsonOmitInternalFields()
        {
            var buyer = new BidLotBuyerModel
            {
                Id = Guid.NewGuid(),
                Name = "Example",
                Parts =
                [
                    new BidLotPartBuyerModel
                    {
                        PartNumber = "MC-048",
                        Bids = [new BidLotBidBuyerModel { Amount = 12.5m, Currency = "usd", Status = "received" }]
                    }
                ]
            };
            var publicCard = new PublicBidLotCard
            {
                Id = Guid.NewGuid().ToString("D"),
                Name = "Hub",
                PartNumber = "MC-048",
                Process = "CNC",
                ProcessKind = "cnc",
                City = "Austin",
                State = "TX",
                Country = "US",
                Status = "open"
            };
            var buyerJson = JsonSerializer.Serialize(buyer);
            var publicJson = JsonSerializer.Serialize(new PublicBidLotListResponse { Lots = [publicCard] });
            Assert.Empty(BidLotBuyerJson.FindForbidden(JsonDocument.Parse(buyerJson).RootElement));
            Assert.Empty(BidLotBuyerJson.FindForbidden(JsonDocument.Parse(publicJson).RootElement));
            Assert.Empty(BidLotBuyerJson.ForbiddenOnBuyerTypes());
            Assert.DoesNotContain("postalCode", publicJson, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("78702", publicJson);
        }

        [Fact]
        public void AccessIsOwnerOnly()
        {
            Assert.True(BidLotAccess.CanRead(4, 4));
            Assert.False(BidLotAccess.CanRead(4, 9));
        }

        [Fact]
        public void IdempotencyConflictsWhenTheBodyChanges()
        {
            Assert.Equal(IdempotencyRules.Decision.Replay, IdempotencyRules.Decide("abc", "abc"));
            Assert.Equal(IdempotencyRules.Decision.Conflict, IdempotencyRules.Decide("abc", "def"));
            Assert.Equal(IdempotencyRules.Decision.Proceed, IdempotencyRules.Decide(null, "def"));
        }

        [Fact]
        public void OpenJobsStayVisibleAfterAPendingBidAndHideWhenAwarded()
        {
            Assert.True(WorkshopOpenJobRules.IsOpenForShops(JobStatusEnum.Published, false, false, null, false));
            Assert.False(WorkshopOpenJobRules.IsOpenForShops(JobStatusEnum.Published, false, false, winningBidId: 3, false));
            Assert.False(WorkshopOpenJobRules.IsOpenForShops(JobStatusEnum.Published, false, false, null, hasAcceptedBid: true));
            Assert.False(WorkshopOpenJobRules.IsOpenForShops(JobStatusEnum.InProgress, false, false, null, false));
            Assert.False(WorkshopOpenJobRules.IsOpenForShops(JobStatusEnum.Published, false, manualPricing: true, null, false));
        }

        [Fact]
        public void UploadAllowListRejectsScriptsAndHugeFilesAreCapped()
        {
            Assert.True(UploadFileRules.IsAllowed("photo.PNG"));
            Assert.True(UploadFileRules.IsAllowed("bracket.step"));
            Assert.False(UploadFileRules.IsAllowed("shell.exe"));
            Assert.False(UploadFileRules.IsAllowed("page.html"));
            Assert.Equal(30_000_000, UploadFileRules.MaxBytes);
        }

        [Fact]
        public void NewEnumValuesAreAppended()
        {
            Assert.Equal(9, (int)MaterialEnum.StanelessSteel);
            Assert.True((int)MaterialEnum.PlasticPP > (int)MaterialEnum.StanelessSteel);
            Assert.Equal("Plastic POM", new MaterialEnumWrapper().GetDisplayText(MaterialEnum.PlasticPOM));
            Assert.Equal(8, (int)ManufacturingTypeEnum.Other);
            Assert.True((int)ManufacturingTypeEnum.WireForming > (int)ManufacturingTypeEnum.Other);
            Assert.Equal("Tube Bending", new ManufacturingTypeEnumWrapper().GetDisplayText(ManufacturingTypeEnum.TubeBending));
            Assert.Equal(5, (int)SourceFinishEnum.Painted);
            Assert.Equal("Zinc Plating", new SourceFinishEnumWrapper().GetDisplayText(SourceFinishEnum.ZincPlating));
            Assert.Equal("Conversion Coat", new SourceFinishEnumWrapper().GetDisplayText(SourceFinishEnum.ConversionCoat));
        }

        private static List<BidLotIncomingFile> SampleFiles()
        {
            return
            [
                File("lots/LOT-04_example/MC-048/MC-048_a.step", 20),
                File("lots/LOT-04_example/MC-048/MC-048_b_LH.step", 21),
                File("lots/LOT-04_example/MC-048/MC-048.pdf", 8),
                File("lots/LOT-04_example/MC-049/MC-049.dxf", 6),
                File("_reference/LOT-04-notes.pdf", 4)
            ];
        }

        private static BidLotIncomingFile File(string path, int length)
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
    }
}
