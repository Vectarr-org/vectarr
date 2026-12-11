using System.ComponentModel.DataAnnotations.Schema;
using Vectarr.Palooza.CoreClasses.Enums;

namespace Vectarr.Palooza.Model
{
    [Table("Project.Lines")]
    public class ProjectLine : BaseModel
    {
        public int ProjectId { get; set; }
        public virtual Project Project { get; set; } = null!;

        public string PartNumber { get; set; } = null!;
        public string Description { get; set; } = "";
        public ProjectLineKind Kind { get; set; }
        public int PilotQuantity { get; set; } = 1;
        public ProjectLineStatus Status { get; set; } = ProjectLineStatus.PendingSupplier;

        /// <summary>What the team still needs from the customer. Shown on the public page.</summary>
        public string? CustomerNeed { get; set; }

        public string? LeadTime { get; set; }
        public string? Shipping { get; set; }
        public int SortOrder { get; set; }

        public virtual ICollection<ProjectLineOption> Options { get; set; } = new List<ProjectLineOption>();
        public virtual ICollection<ProjectLineFile> FileLinks { get; set; } = new List<ProjectLineFile>();
    }
}
