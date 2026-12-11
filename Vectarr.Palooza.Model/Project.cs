using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    /// <summary>
    /// A multi-part project (a bill of materials) shared with one customer through a private link.
    /// The share token itself is never stored — only its SHA-256 hash.
    /// </summary>
    [Table("Project.Projects")]
    public class Project : BaseModel
    {
        public string Name { get; set; } = null!;

        /// <summary>Who the package is for. Admin-only; not copied to the public project response.</summary>
        public string? CustomerDisplayName { get; set; }

        /// <summary>Internal notes. Never returned by the public project endpoint.</summary>
        public string? Notes { get; set; }

        /// <summary>Percent added to an option's unit cost when that option has no override. Default 30.</summary>
        public decimal DefaultMarkupPercent { get; set; } = 30m;

        /// <summary>How many INR one USD buys. Null until the team records a rate. Internal.</summary>
        public decimal? UsdToInrRate { get; set; }

        /// <summary>Free-text note of where the USD to INR rate came from. Internal.</summary>
        public string? ExchangeRateSourceNote { get; set; }

        /// <summary>Customer-facing tax label, for example a GST note. Not a rate and not added into the price.</summary>
        public string? TaxLabel { get; set; }

        /// <summary>Lowercase hex SHA-256 of the current share token. Null until a link is created.</summary>
        public string? ShareTokenHash { get; set; }

        public DateTime? ShareTokenCreatedAt { get; set; }

        /// <summary>Set when the current hash must not open the public page. The hash is kept so the old token still resolves as revoked.</summary>
        public DateTime? ShareTokenRevokedAt { get; set; }

        public virtual ICollection<ProjectLine> Lines { get; set; } = new List<ProjectLine>();
        public virtual ICollection<ProjectChange> Changes { get; set; } = new List<ProjectChange>();
    }
}
