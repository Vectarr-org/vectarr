using System.Text.Json;

namespace Vectarr.Palooza.Classes.Projects
{
    /// <summary>
    /// Names that must not appear on a customer project payload. Supplier identity before award
    /// is a value check (the shop name). These names are the internal cost and contact fields.
    /// </summary>
    public static class BuyerProjectJson
    {
        public static readonly string[] ForbiddenPropertyNames =
        [
            "supplierName",
            "supplier",
            "workshopId",
            "workshop",
            "workshopName",
            "unitCost",
            "internalCost",
            "shopPrice",
            "buyerAmount",
            "markup",
            "markupPercent",
            "internalNotes",
            "adminNotes",
            "phoneNumber",
            "phone",
            "email",
            "emailAddress",
            "street1",
            "street2",
            "keyHash",
            "secret",
            "ownerIdentityId"
        ];

        public static List<string> FindForbidden(JsonElement element)
        {
            var found = new List<string>();
            Walk(element, found);
            return found;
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
