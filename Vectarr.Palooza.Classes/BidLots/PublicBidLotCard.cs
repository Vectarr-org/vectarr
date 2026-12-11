namespace Vectarr.Palooza.Classes.BidLots
{
    /// <summary>
    /// Anonymous card for the instant-quote "Open for bidding" tab.
    /// One published part is one card. No customer, shop, postal code, cost, markup, or price.
    /// </summary>
    public sealed class PublicBidLotCard
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string PartNumber { get; set; } = "";
        public string Process { get; set; } = "";
        public string ProcessKind { get; set; } = BidLotProcessKind.Other;
        public string Material { get; set; } = "";
        public int Quantity { get; set; }
        public string City { get; set; } = "";
        public string State { get; set; } = "";
        public string Country { get; set; } = "";
        public string Status { get; set; } = BidLotStatuses.Open;
    }

    public sealed class PublicBidLotListResponse
    {
        public List<PublicBidLotCard> Lots { get; set; } = [];
    }
}
