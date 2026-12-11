using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    /// <summary>An http or https link on a line. Files are not uploaded.</summary>
    [Table("Project.LineFiles")]
    public class ProjectLineFile : BaseModel
    {
        public int ProjectLineId { get; set; }
        public virtual ProjectLine Line { get; set; } = null!;

        public string Url { get; set; } = null!;
        public string? Label { get; set; }
        public int SortOrder { get; set; }
    }
}
