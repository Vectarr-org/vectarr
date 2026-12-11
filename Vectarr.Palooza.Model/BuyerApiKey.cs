using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    /// <summary>
    /// A buyer API key. KeyHash is SHA-256 hex of the secret. The secret is never stored.
    /// </summary>
    [Table("Identity.BuyerApiKeys")]
    public class BuyerApiKey : BaseModel
    {
        public Guid PublicId { get; set; }
        public int OwnerIdentityId { get; set; }
        public virtual Identity? Owner { get; set; }
        public int OwnerUserId { get; set; }
        public string Name { get; set; } = "";
        public string KeyPrefix { get; set; } = "";
        public string KeyHash { get; set; } = "";
        public DateTime? LastUsedAt { get; set; }
        public DateTime? RevokedAt { get; set; }
        public DateTime? BannedAt { get; set; }
        public string? BanReason { get; set; }
    }
}
