using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    [Table("Quote.BuyerProjectPackageLots")]
    public class BuyerProjectPackageLot : BaseModel
    {
        public int BuyerProjectPackageId { get; set; }
        public virtual BuyerProjectPackage? Package { get; set; }
        public int BidLotId { get; set; }
        public virtual BidLot? BidLot { get; set; }
    }
}
