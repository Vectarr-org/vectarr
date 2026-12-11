using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Classes.Jobs;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.ApiBusiness.Services.BidLotServices
{
    public sealed class PartQaResult
    {
        public int StatusCode { get; init; }
        public string? Message { get; init; }
        public string? ETag { get; init; }
        public bool NotModified { get; init; }
        public PublicQuestionModel? Question { get; init; }
        public PublicQuestionListResponse? Questions { get; init; }
        public PublicPartTimelineResponse? Timeline { get; init; }
    }

    public sealed class PartQaService
    {
        private readonly VectarrPostgresDBContext _db;
        private readonly IBidLotNotifier? _notifier;
        private readonly ILogger<PartQaService> _logger;

        public PartQaService(VectarrPostgresDBContext db, ILogger<PartQaService> logger, IBidLotNotifier? notifier = null)
        {
            _db = db;
            _notifier = notifier;
            _logger = logger;
        }

        public async Task<PartQaResult> ListAsync(Guid partId, string? ifNoneMatch, DateTime? updatedSince, CancellationToken cancellationToken)
        {
            var part = await PublishedPart(partId, cancellationToken);
            if (part == null)
            {
                return new PartQaResult { StatusCode = 404 };
            }

            var questions = await Questions(part.Id, cancellationToken);
            var updated = UpdatedAt(questions);
            var etag = BidLotEtag.Format(part.PublicId, updated);
            if (BidLotEtag.IsNotModified(ifNoneMatch, etag, updatedSince, updated))
            {
                return new PartQaResult { StatusCode = 304, ETag = etag, NotModified = true };
            }

            return new PartQaResult
            {
                StatusCode = 200,
                ETag = etag,
                Questions = new PublicQuestionListResponse { Questions = questions.Select(ToPublic).ToList() }
            };
        }

        public async Task<PartQaResult> TimelineAsync(Guid partId, string? ifNoneMatch, DateTime? updatedSince, CancellationToken cancellationToken)
        {
            var part = await PublishedPart(partId, cancellationToken);
            if (part == null)
            {
                return new PartQaResult { StatusCode = 404 };
            }

            var events = await _db.BidLotPartEvents.AsNoTracking()
                .Where(row => row.BidLotPartId == part.Id)
                .OrderBy(row => row.OccurredAt)
                .ThenBy(row => row.Id)
                .ToListAsync(cancellationToken);
            var updated = events.Count == 0 ? part.LastModified : events.Max(row => row.OccurredAt);
            var etag = BidLotEtag.Format(part.PublicId, updated);
            if (BidLotEtag.IsNotModified(ifNoneMatch, etag, updatedSince, updated))
            {
                return new PartQaResult { StatusCode = 304, ETag = etag, NotModified = true };
            }

            return new PartQaResult
            {
                StatusCode = 200,
                ETag = etag,
                Timeline = new PublicPartTimelineResponse
                {
                    Events = events.Select(row => new PublicPartEventModel
                    {
                        Id = row.PublicId,
                        Type = row.EventType,
                        At = DateTime.SpecifyKind(row.OccurredAt, DateTimeKind.Utc),
                        Actor = row.ActorLabel,
                        QuestionId = row.QuestionId,
                        Body = row.Body,
                        PriorBody = row.PriorBody,
                        BidCount = row.BidCount,
                        BidDeadline = row.BidDeadlineUtc
                    }).ToList()
                }
            };
        }

        public async Task<PartQaResult> AskAsync(Guid partId, int askerIdentityId, int? workshopId, string? body, CancellationToken cancellationToken)
        {
            var part = await OpenPublishedPart(partId, cancellationToken);
            if (part?.BidLot == null)
            {
                return new PartQaResult { StatusCode = 404 };
            }

            if (askerIdentityId == part.BidLot.OwnerIdentityId)
            {
                return new PartQaResult { StatusCode = 403, Message = "The buyer answers questions. A shop account asks them." };
            }

            workshopId ??= await WorkshopForIdentity(askerIdentityId, cancellationToken);
            if (workshopId == null)
            {
                return new PartQaResult { StatusCode = 403, Message = "A shop account is required to ask a question." };
            }

            if (!PartConversationText.TryPrepare(body, out var text, out var error))
            {
                return new PartQaResult { StatusCode = 400, Message = error };
            }

            if (await RecentCount(askerIdentityId, cancellationToken) >= PartConversationText.MaxPerHour)
            {
                return new PartQaResult { StatusCode = 429, Message = "Too many questions. Try again later." };
            }

            var label = await ShopLabel(part.Id, askerIdentityId, cancellationToken);
            var question = new BidLotPartQuestion
            {
                PublicId = Guid.NewGuid(),
                BidLotPartId = part.Id,
                AskerIdentityId = askerIdentityId,
                WorkshopId = workshopId,
                AuthorLabel = label,
                Body = text
            };
            _db.BidLotPartQuestions.Add(question);
            AddEvent(part.Id, "questionAsked", label, question.PublicId, text, null, null, null);
            await _db.SaveChangesAsync(cancellationToken);
            if (_notifier != null)
            {
                await _notifier.PublishAsync(part.BidLot.OwnerIdentityId, "qa.question_posted", new
                {
                    partId = part.PublicId,
                    questionId = question.PublicId,
                    author = label
                }, cancellationToken);
            }

            return new PartQaResult { StatusCode = 201, Question = ToPublic(question) };
        }

        public async Task<PartQaResult> EditQuestionAsync(Guid partId, Guid questionId, int askerIdentityId, string? body, CancellationToken cancellationToken)
        {
            var question = await Question(partId, questionId, cancellationToken);
            if (question?.Part?.BidLot == null || question.Part.BidLot.PublishedAt == null)
            {
                return new PartQaResult { StatusCode = 404 };
            }

            if (question.AskerIdentityId != askerIdentityId)
            {
                return new PartQaResult { StatusCode = 403, Message = "Only the shop that asked can edit this question." };
            }

            if (question.HiddenByModerator)
            {
                return new PartQaResult { StatusCode = 403, Message = "This question was hidden by a moderator." };
            }

            if (!PartConversationText.TryPrepare(body, out var text, out var error))
            {
                return new PartQaResult { StatusCode = 400, Message = error };
            }

            var prior = question.Body;
            question.Body = text;
            question.LastModified = DateTime.UtcNow;
            AddEvent(question.BidLotPartId, "questionEdited", question.AuthorLabel, question.PublicId, text, prior, null, null);
            await _db.SaveChangesAsync(cancellationToken);
            return new PartQaResult { StatusCode = 200, Question = ToPublic(question) };
        }

        public async Task<PartQaResult> AnswerAsync(Guid partId, Guid questionId, int ownerIdentityId, string? body, CancellationToken cancellationToken)
        {
            var question = await Question(partId, questionId, cancellationToken);
            if (question?.Part?.BidLot == null || question.Part.BidLot.PublishedAt == null)
            {
                return new PartQaResult { StatusCode = 404 };
            }

            if (question.Part.BidLot.OwnerIdentityId != ownerIdentityId)
            {
                return new PartQaResult { StatusCode = 403, Message = "Only the buyer who owns this part can answer." };
            }

            if (question.HiddenByModerator)
            {
                return new PartQaResult { StatusCode = 403, Message = "This question was hidden by a moderator." };
            }

            if (!PartConversationText.TryPrepare(body, out var text, out var error))
            {
                return new PartQaResult { StatusCode = 400, Message = error };
            }

            if (await RecentAnswers(ownerIdentityId, cancellationToken) >= PartConversationText.MaxPerHour)
            {
                return new PartQaResult { StatusCode = 429, Message = "Too many answers. Try again later." };
            }

            var prior = question.Answer?.Body;
            var edited = question.Answer != null;
            if (question.Answer == null)
            {
                question.Answer = new BidLotPartAnswer { PublicId = Guid.NewGuid(), Body = text };
            }
            else
            {
                question.Answer.Body = text;
                question.Answer.LastModified = DateTime.UtcNow;
            }

            question.LastModified = DateTime.UtcNow;
            AddEvent(question.BidLotPartId, edited ? "answerEdited" : "answerPosted", "Buyer", question.PublicId, text, edited ? prior : null, null, null);
            await _db.SaveChangesAsync(cancellationToken);
            await NotifyShops(question, cancellationToken);
            return new PartQaResult { StatusCode = edited ? 200 : 201, Question = ToPublic(question) };
        }

        public async Task<PartQaResult> ReportAsync(Guid partId, Guid questionId, CancellationToken cancellationToken)
        {
            var question = await Question(partId, questionId, cancellationToken);
            if (question?.Part?.BidLot == null || question.Part.BidLot.PublishedAt == null)
            {
                return new PartQaResult { StatusCode = 404 };
            }

            question.Reported = true;
            question.LastModified = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            return new PartQaResult { StatusCode = 204 };
        }

        public async Task<bool> HideQuestionAsync(Guid questionId, CancellationToken cancellationToken)
        {
            var question = await _db.BidLotPartQuestions.Include(row => row.Part)
                .FirstOrDefaultAsync(row => row.PublicId == questionId, cancellationToken);
            if (question?.Part == null)
            {
                return false;
            }

            question.HiddenByModerator = true;
            question.LastModified = DateTime.UtcNow;
            await RedactHistory(question.Part.Id, question.PublicId, cancellationToken);
            AddEvent(question.Part.Id, "contentHidden", null, question.PublicId, PartConversationText.HiddenMarker, null, null, null);
            await _db.SaveChangesAsync(cancellationToken);
            return true;
        }

        public async Task RecordPublishedAsync(int lotId, CancellationToken cancellationToken)
        {
            var parts = await _db.BidLotParts.Where(part => part.BidLotId == lotId && !part.IsRemoved).ToListAsync(cancellationToken);
            foreach (var part in parts)
            {
                var exists = await _db.BidLotPartEvents.AnyAsync(row => row.BidLotPartId == part.Id && row.EventType == "partPublished", cancellationToken);
                if (!exists)
                {
                    AddEvent(part.Id, "partPublished", null, null, null, null, null, null);
                }
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task RecordDeadlineAsync(int lotId, DateTime? deadlineUtc, CancellationToken cancellationToken)
        {
            var parts = await _db.BidLotParts.Where(part => part.BidLotId == lotId && !part.IsRemoved).Select(part => part.Id).ToListAsync(cancellationToken);
            foreach (var partId in parts)
            {
                AddEvent(partId, "deadlineChanged", "Buyer", null, null, null, null, deadlineUtc);
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task RecordBidAsync(int partId, int bidCount, CancellationToken cancellationToken)
        {
            AddEvent(partId, "bidReceived", null, null, null, null, bidCount, null);
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task RecordAwardedAsync(int partId, CancellationToken cancellationToken)
        {
            AddEvent(partId, "awarded", "Buyer", null, null, null, null, null);
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task RecordDetailsAsync(int partId, string summary, CancellationToken cancellationToken)
        {
            AddEvent(partId, "partDetailsChanged", "Buyer", null, summary, null, null, null);
            await _db.SaveChangesAsync(cancellationToken);
        }

        private async Task NotifyShops(BidLotPartQuestion question, CancellationToken cancellationToken)
        {
            if (_notifier == null || question.Part == null)
            {
                return;
            }

            var identities = await _db.BidLotPartQuestions
                .Where(row => row.BidLotPartId == question.BidLotPartId)
                .Select(row => row.AskerIdentityId)
                .Distinct()
                .ToListAsync(cancellationToken);
            var workshopIds = await _db.BidLotReceivedBids
                .Where(row => row.BidLotPartId == question.BidLotPartId && row.WorkshopId != null)
                .Select(row => row.WorkshopId!.Value)
                .Distinct()
                .ToListAsync(cancellationToken);
            if (workshopIds.Count > 0)
            {
                var userIds = await _db.Set<Workshop>().Where(row => workshopIds.Contains(row.Id)).Select(row => row.UserAccountId).ToListAsync(cancellationToken);
                var more = await _db.Users.Where(row => userIds.Contains(row.Id)).Select(row => EF.Property<int>(row, "IdentityId")).ToListAsync(cancellationToken);
                identities.AddRange(more);
            }

            foreach (var identityId in identities.Distinct())
            {
                await _notifier.PublishAsync(identityId, "qa.answer_posted", new
                {
                    partId = question.Part.PublicId,
                    questionId = question.PublicId,
                    author = "Buyer"
                }, cancellationToken);
            }
        }

        private async Task<int?> WorkshopForIdentity(int identityId, CancellationToken cancellationToken)
        {
            var userId = await _db.Users.Where(row => EF.Property<int>(row, "IdentityId") == identityId).Select(row => (int?)row.Id).FirstOrDefaultAsync(cancellationToken);
            if (userId == null)
            {
                return null;
            }

            return await _db.Set<Workshop>().Where(row => row.UserAccountId == userId).Select(row => (int?)row.Id).FirstOrDefaultAsync(cancellationToken);
        }

        private async Task<string> ShopLabel(int partId, int askerIdentityId, CancellationToken cancellationToken)
        {
            var existing = await _db.BidLotPartQuestions
                .Where(row => row.BidLotPartId == partId && row.AskerIdentityId == askerIdentityId)
                .Select(row => row.AuthorLabel)
                .FirstOrDefaultAsync(cancellationToken);
            if (!string.IsNullOrEmpty(existing))
            {
                return existing;
            }

            var count = await _db.BidLotPartQuestions.Where(row => row.BidLotPartId == partId).Select(row => row.AskerIdentityId).Distinct().CountAsync(cancellationToken);
            return "Shop " + (count + 1);
        }

        private async Task<int> RecentCount(int identityId, CancellationToken cancellationToken)
        {
            var since = DateTime.UtcNow.AddHours(-1);
            return await _db.BidLotPartQuestions.CountAsync(row => row.AskerIdentityId == identityId && row.CreatedDate >= since, cancellationToken);
        }

        private async Task<int> RecentAnswers(int ownerIdentityId, CancellationToken cancellationToken)
        {
            var since = DateTime.UtcNow.AddHours(-1);
            return await _db.BidLotPartAnswers.CountAsync(row =>
                row.Question != null && row.Question.Part != null && row.Question.Part.BidLot != null
                && row.Question.Part.BidLot.OwnerIdentityId == ownerIdentityId
                && row.LastModified >= since, cancellationToken);
        }

        private async Task RedactHistory(int partId, Guid questionId, CancellationToken cancellationToken)
        {
            var events = await _db.BidLotPartEvents.Where(row => row.BidLotPartId == partId && row.QuestionId == questionId).ToListAsync(cancellationToken);
            foreach (var row in events)
            {
                row.Body = PartConversationText.HiddenMarker;
                row.PriorBody = null;
            }
        }

        private void AddEvent(int partId, string type, string? actor, Guid? questionId, string? body, string? prior, int? bidCount, DateTime? deadline)
        {
            _db.BidLotPartEvents.Add(new BidLotPartEvent
            {
                PublicId = Guid.NewGuid(),
                BidLotPartId = partId,
                EventType = type,
                ActorLabel = actor,
                QuestionId = questionId,
                Body = body,
                PriorBody = prior,
                BidCount = bidCount,
                BidDeadlineUtc = deadline,
                OccurredAt = DateTime.UtcNow
            });
        }

        private async Task<BidLotPart?> PublishedPart(Guid partId, CancellationToken cancellationToken)
        {
            return await _db.BidLotParts.AsNoTracking().Include(row => row.BidLot)
                .FirstOrDefaultAsync(row => row.PublicId == partId && !row.IsRemoved && row.BidLot != null && !row.BidLot.IsRemoved && row.BidLot.PublishedAt != null, cancellationToken);
        }

        private async Task<BidLotPart?> OpenPublishedPart(Guid partId, CancellationToken cancellationToken)
        {
            var part = await _db.BidLotParts.Include(row => row.BidLot)
                .FirstOrDefaultAsync(row => row.PublicId == partId && !row.IsRemoved && row.BidLot != null && !row.BidLot.IsRemoved && row.BidLot.PublishedAt != null, cancellationToken);
            if (part?.BidLot == null || part.Status != BidLotStatuses.Open)
            {
                return null;
            }

            if (!BidDeadline.IsOpen(part.BidDeadlineUtc ?? part.BidLot.BidDeadlineUtc, DateTime.UtcNow))
            {
                return null;
            }

            return part;
        }

        private async Task<BidLotPartQuestion?> Question(Guid partId, Guid questionId, CancellationToken cancellationToken)
        {
            return await _db.BidLotPartQuestions.Include(row => row.Answer).Include(row => row.Part)!.ThenInclude(part => part!.BidLot)
                .FirstOrDefaultAsync(row => row.PublicId == questionId && row.Part != null && row.Part.PublicId == partId, cancellationToken);
        }

        private async Task<List<BidLotPartQuestion>> Questions(int partId, CancellationToken cancellationToken)
        {
            return await _db.BidLotPartQuestions.AsNoTracking().Include(row => row.Answer)
                .Where(row => row.BidLotPartId == partId)
                .OrderBy(row => row.CreatedDate)
                .ThenBy(row => row.Id)
                .ToListAsync(cancellationToken);
        }

        private static DateTime UpdatedAt(List<BidLotPartQuestion> questions)
        {
            if (questions.Count == 0)
            {
                return DateTime.UnixEpoch;
            }

            return questions.SelectMany(question => new[] { question.LastModified, question.Answer?.LastModified ?? question.LastModified }).Max();
        }

        private static PublicQuestionModel ToPublic(BidLotPartQuestion question)
        {
            var hidden = question.HiddenByModerator;
            var answerHidden = question.Answer?.HiddenByModerator == true;
            return new PublicQuestionModel
            {
                Id = question.PublicId,
                Author = question.AuthorLabel,
                Body = hidden ? null : question.Body,
                HiddenByModerator = hidden,
                CreatedAt = DateTime.SpecifyKind(question.CreatedDate, DateTimeKind.Utc),
                UpdatedAt = DateTime.SpecifyKind(question.LastModified, DateTimeKind.Utc),
                Answer = question.Answer == null ? null : new PublicAnswerModel
                {
                    Author = "Buyer",
                    Body = answerHidden || hidden ? null : question.Answer.Body,
                    HiddenByModerator = answerHidden || hidden,
                    CreatedAt = DateTime.SpecifyKind(question.Answer.CreatedDate, DateTimeKind.Utc),
                    UpdatedAt = DateTime.SpecifyKind(question.Answer.LastModified, DateTimeKind.Utc)
                }
            };
        }
    }
}
