using System.Text.Json;

namespace Vectarr.Palooza.Classes.BidLots
{
    /// <summary>
    /// Names that must never appear on a buyer bid-lot response. Supplier identity, internal cost,
    /// and markup stay on the entity and off this contract.
    /// </summary>
    public static class BidLotBuyerJson
    {
        public static readonly string[] ForbiddenPropertyNames =
        [
            "supplierName",
            "supplier",
            "workshopId",
            "workshop",
            "workshopName",
            "unitCost",
            "shopPrice",
            "buyerAmount",
            "markup",
            "markupPercent",
            "internalNotes",
            "adminNotes",
            "keyHash",
            "secret",
            "shipping",
            "ownerIdentityId",
            "manifestHash"
        ];

        public static List<string> FindForbidden(JsonElement element)
        {
            var found = new List<string>();
            Walk(element, found);
            return found;
        }

        public static List<string> ForbiddenOnBuyerTypes()
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Collect(typeof(BidLotBuyerModel), names);
            Collect(typeof(BidLotPartBuyerModel), names);
            Collect(typeof(BidLotBidBuyerModel), names);
            Collect(typeof(BidLotFileBuyerModel), names);
            Collect(typeof(BidLotSummaryModel), names);
            Collect(typeof(BidLotListResponse), names);
            Collect(typeof(BidLotBulkResult), names);
            return names.Where(name => ForbiddenPropertyNames.Contains(name, StringComparer.OrdinalIgnoreCase)).ToList();
        }

        private static void Collect(Type type, HashSet<string> names)
        {
            if (type == typeof(string) || type.IsPrimitive || type == typeof(decimal) || type == typeof(Guid) || type == typeof(DateTime))
            {
                return;
            }

            var underlying = Nullable.GetUnderlyingType(type);
            if (underlying != null)
            {
                Collect(underlying, names);
                return;
            }

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
            {
                Collect(type.GetGenericArguments()[0], names);
                return;
            }

            foreach (var property in type.GetProperties())
            {
                var jsonName = JsonNamingPolicy.CamelCase.ConvertName(property.Name);
                names.Add(jsonName);
                if (property.PropertyType != type)
                {
                    Collect(property.PropertyType, names);
                }
            }
        }

        private static void Walk(JsonElement element, List<string> found)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in element.EnumerateObject())
                {
                    if (ForbiddenPropertyNames.Contains(property.Name, StringComparer.OrdinalIgnoreCase))
                    {
                        found.Add(property.Name);
                    }

                    Walk(property.Value, found);
                }
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in element.EnumerateArray())
                {
                    Walk(item, found);
                }
            }
        }
    }
}
