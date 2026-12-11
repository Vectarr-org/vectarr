using System.IO.Compression;
using System.Text;
using Vectarr.Palooza.Classes.BidLots;

namespace Vectarr.Palooza.Tests
{
    /// <summary>
    /// Synthetic package shaped like a shop upload. Names, counts, and file bytes are invented.
    /// There is no customer, part number, or file from a real order in this fixture.
    /// </summary>
    public static class SyntheticPackageFixture
    {
        public const int LotCount = 14;
        public const int PartCount = 228;
        public const int PieceCount = 575;
        public const int PartFileCount = 606;
        public const int ReferenceFileCount = 12;
        public const int FinishingLotCount = 2;
        public const int FileCountMismatchLots = 2;

        public sealed class Package
        {
            public string ManifestCsv { get; init; } = "";
            public string LotsCsv { get; init; } = "";
            public List<string> PartFiles { get; init; } = [];
            public List<string> ReferenceFiles { get; init; } = [];
        }

        public static Package Build()
        {
            var manifest = new StringBuilder();
            manifest.AppendLine("part_number,qty,material,process,lot_id,lot_name,file_name,file_count,ship_to_city,ship_to_state,ship_to_postal,ship_to_country");
            var lots = new StringBuilder();
            lots.AppendLine("lot_id,lot_name,kind,process,part_count,piece_count,parts,folder,reference_files");
            var partFiles = new List<string>();
            var referenceFiles = new List<string>();
            var manufacturedIndex = 0;
            var partTotal = 0;
            var pieceTotal = 0;

            for (var lot = 1; lot <= LotCount; lot++)
            {
                var finishing = lot >= LotCount - 1;
                var count = finishing
                    ? (lot == LotCount - 1 ? 8 : 6)
                    : (lot <= 10 ? 18 : 17);
                var lotId = "SYN-" + lot.ToString("00");
                var partNumbers = new List<string>();
                var pieces = 0;
                for (var index = 1; index <= count; index++)
                {
                    var partNumber = lotId + "-" + index.ToString("000");
                    partNumbers.Add(partNumber);
                    int quantity;
                    List<string> files;
                    int declaredCount;
                    if (finishing)
                    {
                        quantity = 2;
                        files = [];
                        declaredCount = 0;
                    }
                    else
                    {
                        quantity = manufacturedIndex < 119 ? 3 : 2;
                        var fileCount = manufacturedIndex < 36 ? 2 : 3;
                        files = FilesFor(lotId, partNumber, fileCount);
                        partFiles.AddRange(files);
                        declaredCount = fileCount;
                        if ((lot == 2 && index == 1) || (lot == 5 && index == 1))
                        {
                            declaredCount = 99;
                        }

                        manufacturedIndex++;
                    }

                    pieces += quantity;
                    partTotal++;
                    pieceTotal += quantity;
                    manifest.Append(partNumber).Append(',').Append(quantity).Append(',')
                        .Append(finishing ? "1018" : Material(manufacturedIndex)).Append(',')
                        .Append(finishing ? "zinc plating" : "CNC").Append(',')
                        .Append(lotId).Append(",Synthetic lot ").Append(lot.ToString("00")).Append(',')
                        .Append(string.Join(';', files)).Append(',')
                        .Append(declaredCount)
                        .Append(",Sample City,ST,00000,US\n");
                }

                string reference = "";
                if (!finishing)
                {
                    reference = "_reference/" + lotId + "-notes.pdf";
                    referenceFiles.Add(reference);
                }

                lots.Append(lotId).Append(",Synthetic lot ").Append(lot.ToString("00")).Append(',')
                    .Append(finishing ? "finishing" : "manufactured").Append(',')
                    .Append(finishing ? "zinc plating" : "CNC").Append(',')
                    .Append(count).Append(',').Append(pieces).Append(',')
                    .Append(string.Join(';', partNumbers)).Append(',')
                    .Append("lots/").Append(lotId).Append(',')
                    .Append(reference).Append('\n');
            }

            if (partTotal != PartCount || pieceTotal != PieceCount || partFiles.Count != PartFileCount || referenceFiles.Count != ReferenceFileCount || manufacturedIndex != 214)
            {
                throw new InvalidOperationException(
                    "Synthetic package counts drifted: parts " + partTotal + ", pieces " + pieceTotal
                    + ", files " + partFiles.Count + ", references " + referenceFiles.Count + ", manufactured " + manufacturedIndex + ".");
            }

            return new Package
            {
                ManifestCsv = manifest.ToString(),
                LotsCsv = lots.ToString(),
                PartFiles = partFiles,
                ReferenceFiles = referenceFiles
            };
        }

        public static byte[] Zip()
        {
            var package = Build();
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            {
                Write(zip, "manifest.csv", package.ManifestCsv);
                Write(zip, "lots.csv", package.LotsCsv);
                foreach (var path in package.PartFiles)
                {
                    Write(zip, path, "STEP");
                }

                foreach (var path in package.ReferenceFiles)
                {
                    Write(zip, path, "PDF");
                }
            }

            return stream.ToArray();
        }

        private static List<string> FilesFor(string lotId, string partNumber, int count)
        {
            var folder = "lots/" + lotId + "/" + partNumber + "/";
            var files = new List<string> { folder + partNumber + "_a.step" };
            if (count == 3)
            {
                files.Add(folder + partNumber + "_b.step");
            }

            files.Add(folder + partNumber + ".pdf");
            return files;
        }

        private static string Material(int manufacturedIndex)
        {
            return (manufacturedIndex % 4) switch
            {
                1 => "6061-T6",
                2 => "5052-H32",
                3 => "POM",
                _ => "1018"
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
