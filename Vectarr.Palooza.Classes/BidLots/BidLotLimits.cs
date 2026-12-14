namespace Vectarr.Palooza.Classes.BidLots
{
    /// <summary>
    /// Size and count limits for a bid-lot upload. These are the values agents should plan for.
    /// </summary>
    public static class BidLotLimits
    {
        public const long MaxUploadBytes = 500L * 1024 * 1024;
        public const long MaxUncompressedBytes = 2L * 1024 * 1024 * 1024;
        public const long MaxFileBytes = 150L * 1024 * 1024;
        public const int MaxEntries = 2000;
        public const int MaxParts = 2000;
        public const int MaxLots = 50;
        public const int MaxPartsPerLot = 500;
        public const int MaxManifestBytes = 8 * 1024 * 1024;
        public const int MaxNameLength = 200;
        public const int MaxDescriptionLength = 2000;
        public const int MaxPartNumberLength = 80;
        public const int MaxMaterialLength = 500;
        public const int MaxProcessLength = 120;
        public const int MaxProcessDetailLength = 500;
        public const int MaxThicknessLength = 80;
        public const int MaxSizeLength = 120;
        public const int MaxHandsLength = 200;
        public const int MaxFinishCodeLength = 80;
        public const int MaxFinishLength = 500;
        public const int MaxFinishLotIdLength = 80;
        public const int MaxKindLength = 80;
        public const int MaxFolderLength = 300;
        public const int MaxNotesLength = 32000;
        public const int MaxRequirementsLength = 32000;
        public const int MaxClientReferenceLength = 120;
        public const int MaxCityLength = 80;
        public const int MaxStateLength = 80;
        public const int MaxPostalCodeLength = 20;
        public const int MaxCountryLength = 56;
        public const int MaxFileNameLength = 180;
        public const int MaxRelativePathLength = 300;
        public const int MinQuantity = 1;
        public const int MaxQuantity = 100_000;
        public const int MaxIdempotencyKeyLength = 200;
        public const int MaxApiKeyLength = 200;
        public const int MaxApiKeyNameLength = 80;

        /// <summary>Fixed window for API-key and bid-lot routes. 120 requests per minute per key or user.</summary>
        public const int RateLimitPermit = 120;

        public static readonly string[] AllowedExtensions = [".step", ".stp", ".iges", ".igs", ".stl", ".dxf", ".pdf"];

        public const string CsvHeader =
            "part_number,description,qty,material,process,file_name,ship_to_city,ship_to_state,ship_to_postal,ship_to_country,lot_id,lot_name,part_name,process_detail,thickness_mm,size_mm,hands,finish_code,finish_text,finish_lot_id,qty_per_cart,requirements,step_files,dxf_files,pdf_files,file_count,reference_files";

        public const string LotsCsvHeader =
            "lot_id,lot_name,kind,process,part_count,piece_count,parts,folder,reference_files";
    }
}
