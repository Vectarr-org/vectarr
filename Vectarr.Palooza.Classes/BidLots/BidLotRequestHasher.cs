using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Vectarr.Palooza.Classes.BidLots
{
    /// <summary>
    /// Stable hash of a submit. Same manifest and same file bytes replay. A different body conflicts.
    /// </summary>
    public static class BidLotRequestHasher
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.Never
        };

        public static string Hash(IReadOnlyList<BidLotManifestDocument> documents, IEnumerable<BidLotIncomingFile> files)
        {
            var builder = new StringBuilder();
            foreach (var document in documents.OrderBy(item => item.ClientReference ?? item.Name, StringComparer.OrdinalIgnoreCase))
            {
                builder.Append(HashDocument(document));
                builder.Append('\n');
            }

            foreach (var file in files.OrderBy(file => file.RelativePath, StringComparer.OrdinalIgnoreCase))
            {
                builder.Append(file.RelativePath);
                builder.Append('\t');
                builder.Append(file.Length);
                builder.Append('\t');
                builder.Append(file.Sha256);
                builder.Append('\n');
            }

            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString()))).ToLowerInvariant();
        }

        private static string HashDocument(BidLotManifestDocument document)
        {
            var canonical = new
            {
                name = document.Name,
                clientReference = document.ClientReference,
                notes = document.Notes,
                shipTo = Ship(document.ShipTo),
                kind = document.Kind,
                process = document.Process,
                folder = document.Folder,
                bidDeadline = document.BidDeadline,
                referenceFiles = document.ReferenceFiles.OrderBy(file => file, StringComparer.OrdinalIgnoreCase).ToArray(),
                parts = document.Parts
                    .OrderBy(part => part.PartNumber, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(part => part.ClientReference, StringComparer.Ordinal)
                    .Select(part => new
                    {
                        partNumber = part.PartNumber,
                        partName = part.PartName,
                        description = part.Description,
                        quantity = part.Quantity,
                        material = part.Material,
                        process = part.Process,
                        processDetail = part.ProcessDetail,
                        thicknessMm = part.ThicknessMm,
                        sizeMm = part.SizeMm,
                        hands = part.Hands,
                        finishCode = part.FinishCode,
                        finishText = part.FinishText,
                        finishLotId = part.FinishLotId,
                        qtyPerCart = part.QtyPerCart,
                        requirements = part.Requirements,
                        notes = part.Notes,
                        clientReference = part.ClientReference,
                        bidDeadline = part.BidDeadline,
                        shipTo = Ship(part.ShipTo),
                        files = part.Files.OrderBy(file => file, StringComparer.OrdinalIgnoreCase).ToArray(),
                        referenceFiles = part.ReferenceFiles.OrderBy(file => file, StringComparer.OrdinalIgnoreCase).ToArray()
                    })
                    .ToArray()
            };

            return JsonSerializer.Serialize(canonical, JsonOptions);
        }

        private static object? Ship(BidLotShipTo? ship)
        {
            if (ship == null || ship.IsEmpty)
            {
                return null;
            }

            return new
            {
                city = ship.City,
                state = ship.State,
                postalCode = ship.PostalCode,
                country = ship.Country
            };
        }
    }
}
