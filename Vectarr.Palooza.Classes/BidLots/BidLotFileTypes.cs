namespace Vectarr.Palooza.Classes.BidLots
{
    public static class BidLotFileTypes
    {
        public static bool IsAllowed(string fileName)
        {
            var extension = Path.GetExtension(fileName);
            return BidLotLimits.AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
        }

        public static bool IsIgnoredCompanion(string fileName)
        {
            var extension = Path.GetExtension(fileName);
            return extension.Equals(".json", StringComparison.OrdinalIgnoreCase)
                || extension.Equals(".csv", StringComparison.OrdinalIgnoreCase);
        }

        public static string ContentType(string fileName)
        {
            return Path.GetExtension(fileName).ToLowerInvariant() switch
            {
                ".step" or ".stp" => "application/step",
                ".iges" or ".igs" => "model/iges",
                ".stl" => "model/stl",
                ".dxf" => "image/vnd.dxf",
                ".pdf" => "application/pdf",
                _ => "application/octet-stream"
            };
        }

        public static string Stem(string fileName)
        {
            return Path.GetFileNameWithoutExtension(fileName);
        }
    }
}
