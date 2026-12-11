namespace Vectarr.Palooza.Classes.Files
{
    /// <summary>
    /// Types the existing file endpoint already serves, plus the CAD types the quote flow uploads.
    /// The 30 MB cap matches the server's default request limit so current callers still fit.
    /// </summary>
    public static class UploadFileRules
    {
        public const long MaxBytes = 30_000_000;

        public static readonly string[] AllowedExtensions =
        [
            ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp",
            ".pdf", ".stp", ".step", ".iges", ".igs", ".dwg", ".dxf", ".stl"
        ];

        public static bool IsAllowed(string? fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return false;
            }

            var extension = Path.GetExtension(fileName);
            return AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
        }
    }
}
