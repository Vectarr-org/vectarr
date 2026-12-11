namespace Vectarr.Palooza.Classes.BidLots
{
    public sealed class PublicAnswerModel
    {
        public string Author { get; set; } = "Buyer";
        public string? Body { get; set; }
        public bool HiddenByModerator { get; set; }
        public string ReviewStatus { get; set; } = "published";
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public sealed class PublicQuestionModel
    {
        public Guid Id { get; set; }
        public string Author { get; set; } = "";
        public string? Body { get; set; }
        public bool HiddenByModerator { get; set; }
        public string ReviewStatus { get; set; } = "published";
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public PublicAnswerModel? Answer { get; set; }
    }

    public sealed class PublicQuestionListResponse
    {
        public List<PublicQuestionModel> Questions { get; set; } = [];
    }

    public sealed class PublicPartEventModel
    {
        public Guid Id { get; set; }
        public string Type { get; set; } = "";
        public DateTime At { get; set; }
        public string? Actor { get; set; }
        public Guid? QuestionId { get; set; }
        public string? Body { get; set; }
        public string? PriorBody { get; set; }
        public int? BidCount { get; set; }
        public DateTime? BidDeadline { get; set; }
    }

    public sealed class PublicPartTimelineResponse
    {
        public List<PublicPartEventModel> Events { get; set; } = [];
    }
}
