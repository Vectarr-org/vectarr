using System.ComponentModel.DataAnnotations.Schema;
using Vectarr.Palooza.CoreClasses.Enums;

namespace Vectarr.Palooza.Model
{
    /// <summary>
    /// One way to supply a line (for example a material). Cost, currency, supplier, and markup stay internal.
    /// </summary>
    [Table("Project.LineOptions")]
    public class ProjectLineOption : BaseModel
    {
        public int ProjectLineId { get; set; }
        public virtual ProjectLine Line { get; set; } = null!;

        public string Label { get; set; } = null!;

        /// <summary>Internal supplier name. Never returned by the public project endpoint.</summary>
        public string? SupplierName { get; set; }

        /// <summary>Internal unit cost. Null until a cost is entered. Zero is a real cost.</summary>
        public decimal? UnitCost { get; set; }

        public ProjectCostCurrency CostCurrency { get; set; } = ProjectCostCurrency.Usd;

        /// <summary>Replaces the project's default markup for this option only. Null uses the project default.</summary>
        public decimal? MarkupPercentOverride { get; set; }

        /// <summary>Shown to the customer with this option.</summary>
        public string? CustomerNote { get; set; }

        public int SortOrder { get; set; }
    }
}
