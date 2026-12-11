namespace Vectarr.Palooza.Classes.Projects
{
    /// <summary>
    /// Field names stored on project change rows and returned as JSON.
    /// The public endpoint only emits names in <see cref="CustomerVisible"/>.
    /// </summary>
    public static class ProjectChangeFields
    {
        public const string Created = "created";
        public const string Removed = "removed";
        public const string Name = "name";
        public const string TaxLabel = "taxLabel";
        public const string PartNumber = "partNumber";
        public const string Description = "description";
        public const string Kind = "kind";
        public const string PilotQuantity = "pilotQuantity";
        public const string Status = "status";
        public const string CustomerNeed = "customerNeed";
        public const string LeadTime = "leadTime";
        public const string Shipping = "shipping";
        public const string FileLinks = "fileLinks";
        public const string OptionAdded = "optionAdded";
        public const string OptionRemoved = "optionRemoved";
        public const string OptionLabel = "optionLabel";
        public const string CustomerNote = "customerNote";
        public const string UnitPriceUsd = "unitPriceUsd";
        public const string UnitPriceInr = "unitPriceInr";
        public const string LinePriceUsd = "linePriceUsd";
        public const string LinePriceInr = "linePriceInr";
        public const string Prices = "prices";

        public const string SupplierName = "supplierName";
        public const string UnitCost = "unitCost";
        public const string CostCurrency = "costCurrency";
        public const string MarkupPercent = "markupPercent";
        public const string Notes = "notes";
        public const string CustomerDisplayName = "customerDisplayName";
        public const string UsdToInrRate = "usdToInrRate";
        public const string ExchangeRateSourceNote = "exchangeRateSourceNote";
        public const string ShareLink = "shareLink";

        public static readonly HashSet<string> CustomerVisible = new(StringComparer.Ordinal)
        {
            Created,
            Removed,
            Name,
            TaxLabel,
            PartNumber,
            Description,
            Kind,
            PilotQuantity,
            Status,
            CustomerNeed,
            LeadTime,
            Shipping,
            FileLinks,
            OptionAdded,
            OptionRemoved,
            OptionLabel,
            CustomerNote,
            UnitPriceUsd,
            UnitPriceInr,
            LinePriceUsd,
            LinePriceInr,
            Prices
        };
    }
}
