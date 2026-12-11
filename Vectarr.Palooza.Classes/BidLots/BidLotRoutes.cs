namespace Vectarr.Palooza.Classes.BidLots
{
    public static class BidLotRoutes
    {
        public const string Lots = "api/bid-lots";
        public const string Bulk = "api/bid-lots/bulk";
        public const string Validate = "api/bid-lots/validate";
        public const string TemplateCsv = "api/bid-lots/manifest-template.csv";
        public const string TemplateJson = "api/bid-lots/manifest-template.json";
        public const string OpenApi = "api/bid-lots/openapi.json";
        public const string Keys = "api/buyer/api-keys";
        public const string PublicLots = "api/public/bid-lots";
        public const string AdminLots = "api/admin/bid-lots";
        public const string PackageUploads = "api/package-uploads";
        public const string AdminPackageUploads = "api/admin/package-uploads";
        public const string AdminPackageAlerts = "api/admin/package-upload-alerts";
        public const string BuyerPolicy = "BuyerRfq";
        public const string RateLimitPolicy = "BuyerApi";
    }
}
