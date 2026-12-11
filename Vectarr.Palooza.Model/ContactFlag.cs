using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    [Table("Quote.ContactFlags")]
    public class ContactFlag : BaseModel
    {
        public Guid PublicId { get; set; }
        public string ContentType { get; set; } = "";
        public string ContentId { get; set; } = "";
        public int AuthorIdentityId { get; set; }
        public Guid? ApiKeyId { get; set; }
        public string PatternsJson { get; set; } = "[]";
        public string Snippet { get; set; } = "";
        public string FullText { get; set; } = "";
        public string Status { get; set; } = "open";
    }

    [Table("Quote.ModerationAudits")]
    public class ModerationAudit : BaseModel
    {
        public int AdminIdentityId { get; set; }
        public string Action { get; set; } = "";
        public string? TargetType { get; set; }
        public string? TargetId { get; set; }
        public string Reason { get; set; } = "";
    }

    [Table("Identity.AccountBans")]
    public class AccountBan : BaseModel
    {
        public int IdentityId { get; set; }
        public string Reason { get; set; } = "";
        public int BannedByIdentityId { get; set; }
        public DateTime BannedAt { get; set; }
        public DateTime? LiftedAt { get; set; }
        public int? LiftedByIdentityId { get; set; }
    }
}
