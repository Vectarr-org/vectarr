using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    [Table("Quote.BidLotPartQuestions")]
    public class BidLotPartQuestion : BaseModel
    {
        public Guid PublicId { get; set; }
        public int BidLotPartId { get; set; }
        public virtual BidLotPart? Part { get; set; }
        /// <summary>Internal. Never copied onto a public response.</summary>
        public int AskerIdentityId { get; set; }
        /// <summary>Internal shop id when the asker has a workshop. Never copied onto a public response.</summary>
        public int? WorkshopId { get; set; }
        public string AuthorLabel { get; set; } = "";
        public string Body { get; set; } = "";
        public bool HiddenByModerator { get; set; }
        public bool Reported { get; set; }
        public string ReviewStatus { get; set; } = "published";
        public virtual BidLotPartAnswer? Answer { get; set; }
    }

    [Table("Quote.BidLotPartAnswers")]
    public class BidLotPartAnswer : BaseModel
    {
        public Guid PublicId { get; set; }
        public int QuestionId { get; set; }
        public virtual BidLotPartQuestion? Question { get; set; }
        public string Body { get; set; } = "";
        public bool HiddenByModerator { get; set; }
        public string ReviewStatus { get; set; } = "published";
    }

    [Table("Quote.BidLotPartEvents")]
    public class BidLotPartEvent : BaseModel
    {
        public Guid PublicId { get; set; }
        public int BidLotPartId { get; set; }
        public virtual BidLotPart? Part { get; set; }
        public string EventType { get; set; } = "";
        public string? ActorLabel { get; set; }
        public Guid? QuestionId { get; set; }
        public string? Body { get; set; }
        public string? PriorBody { get; set; }
        public int? BidCount { get; set; }
        public DateTime? BidDeadlineUtc { get; set; }
        public DateTime OccurredAt { get; set; }
    }
}
