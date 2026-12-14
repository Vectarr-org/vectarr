namespace Vectarr.Palooza.Classes.BidLots
{
    /// <summary>An account that can hold bid lots. Vectarr admins only.</summary>
    public sealed class BidLotAccountModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Email { get; set; } = "";
        public string? Company { get; set; }
    }

    public sealed class BidLotAccountListResponse
    {
        public List<BidLotAccountModel> Accounts { get; set; } = [];
    }

    /// <summary>The lots on one account, with enough of each part to select it. Vectarr admins only.</summary>
    public sealed class AdminBidLotListResponse
    {
        public BidLotAccountModel Account { get; set; } = new();
        public List<AdminBidLotModel> Lots { get; set; } = [];
    }

    public sealed class AdminBidLotModel
    {
        public Guid Id { get; set; }
        public string ReferenceNumber { get; set; } = "";
        public string? ClientReference { get; set; }
        public string Name { get; set; } = "";
        public string Status { get; set; } = BidLotStatuses.Open;
        public DateTime? PublishedAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public int ReferenceFileCount { get; set; }
        /// <summary>Why no part of this lot can move. Null when it can.</summary>
        public string? BlockedReason { get; set; }
        public List<AdminBidLotPartModel> Parts { get; set; } = [];
    }

    public sealed class AdminBidLotPartModel
    {
        public Guid Id { get; set; }
        public string PartNumber { get; set; } = "";
        public string? PartName { get; set; }
        public int Quantity { get; set; }
        public string? Material { get; set; }
        public string? Process { get; set; }
        public string Status { get; set; } = BidLotStatuses.Open;
        public int FileCount { get; set; }
        public int BidCount { get; set; }
        /// <summary>An awarded part stays with the account that awarded it.</summary>
        public bool Awarded { get; set; }
    }

    public sealed class BidLotTransferRequest
    {
        /// <summary>The account the parts are on now. The move is refused when a part is no longer there.</summary>
        public int FromAccountId { get; set; }
        public int ToAccountId { get; set; }
        public List<Guid>? PartIds { get; set; }
    }

    public sealed class BidLotTransferResponse
    {
        public BidLotAccountModel Account { get; set; } = new();
        public int PartCount { get; set; }
        public int LotCount { get; set; }
    }
}
