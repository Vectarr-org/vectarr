using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    /// <summary>A set of lots a shop can bid in one price. Kind "whole" means every lot currently on the project.</summary>
    [Table("Quote.BuyerProjectPackages")]
    public class BuyerProjectPackage : BaseModel
    {
        public Guid PublicId { get; set; }
        public int BuyerProjectId { get; set; }
        public virtual BuyerProject? BuyerProject { get; set; }
        public string Name { get; set; } = "";
        public string Kind { get; set; } = "set";
        public int SortOrder { get; set; }
        public virtual ICollection<BuyerProjectPackageLot> PackageLots { get; set; } = new List<BuyerProjectPackageLot>();
    }
}
