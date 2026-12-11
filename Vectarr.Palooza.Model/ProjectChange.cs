using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    /// <summary>
    /// One field change on a project. CustomerVisible rows are the only ones the public page may show.
    /// Part number and option label are copied so the row still reads after a line or option is deleted.
    /// </summary>
    [Table("Project.Changes")]
    public class ProjectChange : BaseModel
    {
        public int ProjectId { get; set; }
        public virtual Project Project { get; set; } = null!;

        public int? ProjectLineId { get; set; }
        public virtual ProjectLine? Line { get; set; }

        public int? ProjectLineOptionId { get; set; }
        public virtual ProjectLineOption? Option { get; set; }

        public string? PartNumber { get; set; }
        public string? OptionLabel { get; set; }
        public string Field { get; set; } = null!;
        public string? OldValue { get; set; }
        public string? NewValue { get; set; }
        public string ChangedBy { get; set; } = null!;
        public bool CustomerVisible { get; set; }
    }
}
