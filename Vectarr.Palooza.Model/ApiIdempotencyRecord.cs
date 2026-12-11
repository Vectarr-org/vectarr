using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    [Table("Quote.ApiIdempotencyRecords")]
    public class ApiIdempotencyRecord : BaseModel
    {
        public int OwnerIdentityId { get; set; }
        public string Key { get; set; } = "";
        public string Route { get; set; } = "";
        public string RequestHash { get; set; } = "";
        /// <summary>Public ids created by the request, separated by commas.</summary>
        public string LotPublicIds { get; set; } = "";
    }
}
