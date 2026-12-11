namespace Vectarr.Palooza.Classes.BidLots
{
    /// <summary>
    /// Synthetic template in the shape of a multi-lot shop manifest.
    /// Part numbers, the Austin address, and file paths are examples, not customer data.
    /// </summary>
    public static class BidLotManifestTemplate
    {
        private static readonly string[] PartColumns =
        [
            "part_number", "description", "qty", "material", "process", "file_name",
            "ship_to_city", "ship_to_state", "ship_to_postal", "ship_to_country",
            "lot_id", "lot_name", "part_name", "process_detail", "thickness_mm", "size_mm",
            "hands", "finish_code", "finish_text", "finish_lot_id", "qty_per_cart",
            "requirements", "step_files", "dxf_files", "pdf_files", "file_count",
            "reference_files", "paint_note"
        ];

        public static string Csv { get; } = Table(PartColumns,
        [
            Row("MC-048", "Turned hub", "10", "6061-T6", "CNC",
                "lots/LOT-04_example/MC-048/MC-048_a.step;lots/LOT-04_example/MC-048/MC-048_b_LH.step",
                "Austin", "TX", "78702", "US", "LOT-04", "Example turned lot", "Hub", "",
                "12", "40 x 20", "LH", "", "", "", "",
                "Deburr the bore.\nKeep the face square.",
                "lots/LOT-04_example/MC-048/MC-048_a.step;lots/LOT-04_example/MC-048/MC-048_b_LH.step",
                "", "lots/LOT-04_example/MC-048/MC-048.pdf", "3", "", "matte"),
            Row("MC-049", "Cover plate", "4", "5052-H32", "sheet",
                "lots/LOT-04_example/MC-049/MC-049.dxf",
                "Austin", "TX", "78702", "US", "LOT-04", "Example turned lot", "Cover", "",
                "1.5", "120 x 40", "", "", "", "", "",
                "Break the edges.",
                "", "lots/LOT-04_example/MC-049/MC-049.dxf", "", "1", "", ""),
            Row("FN-001", "Finish pin", "6", "1018", "tube",
                "", "", "", "", "", "LOT-09", "Example finish lot", "Pin", "cope and bend",
                "", "", "", "", "zinc", "", "",
                "Mask the threads.\nQuote finish only.",
                "", "", "", "0", "", "")
        ]);

        public static string LotsCsv { get; } = Table(
            BidLotLimits.LotsCsvHeader.Split(','),
            [
                Row("LOT-04", "Example turned lot", "manufactured", "CNC", "2", "14", "MC-048;MC-049", "lots/LOT-04_example", "_reference/LOT-04-notes.pdf"),
                Row("LOT-09", "Example finish lot", "finishing", "tube", "1", "6", "FN-001", "lots/LOT-09_example", "")
            ]);

        public const string Json =
            """
            {
              "name": "Pilot bracket set",
              "clientReference": "agent-run-example",
              "notes": "Quote each part. No finish specified.",
              "shipTo": {
                "city": "Austin",
                "state": "TX",
                "postalCode": "78702",
                "country": "US"
              },
              "parts": [
                {
                  "partNumber": "BRK-001",
                  "partName": "Bracket",
                  "quantity": 10,
                  "material": "6061-T6",
                  "process": "CNC milling",
                  "notes": "Deburr edges",
                  "files": ["BRK-001.step", "BRK-001.pdf"],
                  "clientReference": "line-1"
                },
                {
                  "partNumber": "PLT-002",
                  "partName": "Plate",
                  "quantity": 4,
                  "material": "5052-H32",
                  "process": "sheet",
                  "files": ["PLT-002.dxf"],
                  "clientReference": "line-2"
                }
              ]
            }
            """;

        private static string[] Row(params string[] cells) => cells;

        private static string Table(IReadOnlyList<string> header, IEnumerable<string[]> rows)
        {
            var lines = new List<string> { string.Join(",", header) };
            foreach (var row in rows)
            {
                if (row.Length != header.Count)
                {
                    throw new InvalidOperationException("Template row has " + row.Length + " cells and the header has " + header.Count + ".");
                }

                lines.Add(string.Join(",", row.Select(Quote)));
            }

            return string.Join("\n", lines) + "\n";
        }

        private static string Quote(string value)
        {
            if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
            {
                return "\"" + value.Replace("\"", "\"\"") + "\"";
            }

            return value;
        }
    }
}
