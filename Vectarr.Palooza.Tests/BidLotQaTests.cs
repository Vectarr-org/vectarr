using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Vectarr.Palooza.ApiBusiness.Services.BidLotServices;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.Model;
using Xunit;

namespace Vectarr.Palooza.Tests
{
    public class BidLotQaTests
    {
        [Fact]
        public void ContactDetailsAreMasked()
        {
            Assert.True(PartConversationText.TryPrepare("Email me at buyer@example.com or visit https://shop.example/quote", out var text, out _));
            Assert.DoesNotContain("buyer@example.com", text);
            Assert.DoesNotContain("https://shop.example", text);
            Assert.Contains("[removed]", text);
            Assert.True(PartConversationText.TryPrepare("Call 512-555-0199 about the bore", out text, out _));
            Assert.DoesNotContain("512", text);
            Assert.False(PartConversationText.TryPrepare(new string('a', 2001), out _, out var error));
            Assert.Contains("2000", error);
        }

        [Fact]
        public async Task UnpublishedPartIsNotFoundForQuestions()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer@example.com");
            var partId = await SeedPart(db, owner, published: false);
            var qa = Service(db);
            var listed = await qa.ListAsync(partId, null, null, CancellationToken.None);
            var asked = await qa.AskAsync(partId, 99, 5, "What is the tolerance?", CancellationToken.None);
            Assert.Equal(404, listed.StatusCode);
            Assert.Equal(404, asked.StatusCode);
        }

        [Fact]
        public async Task ShopsAreNumberedAndTheBuyerIsNeverNamed()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer@example.com");
            var shopA = await Identity(db, "shop-a@example.com");
            var shopB = await Identity(db, "shop-b@example.com");
            var partId = await SeedPart(db, owner, published: true);
            var notes = new CaptureNotifier();
            var qa = Service(db, notes);

            var first = await qa.AskAsync(partId, shopA, 11, "What is the tolerance? Email shop-a@example.com", CancellationToken.None);
            var again = await qa.AskAsync(partId, shopA, 11, "Any coating?", CancellationToken.None);
            var second = await qa.AskAsync(partId, shopB, 12, "Can you share the drawing url https://files.example/a.pdf", CancellationToken.None);
            Assert.Equal(201, first.StatusCode);
            Assert.Equal("Shop 1", first.Question!.Author);
            Assert.Equal("Shop 1", again.Question!.Author);
            Assert.Equal("Shop 2", second.Question!.Author);
            Assert.DoesNotContain("shop-a@example.com", first.Question.Body);
            Assert.DoesNotContain("https://files.example", second.Question!.Body);
            Assert.DoesNotContain("Shop A", JsonSerializer.Serialize(first.Question));

            var stranger = await qa.AnswerAsync(partId, first.Question.Id, shopB, "I am not the buyer", CancellationToken.None);
            Assert.Equal(403, stranger.StatusCode);
            var answer = await qa.AnswerAsync(partId, first.Question.Id, owner, "Plus or minus 0.1 mm. My company is North Shop.", CancellationToken.None);
            Assert.Equal(201, answer.StatusCode);
            Assert.Equal("Buyer", answer.Question!.Answer!.Author);
            Assert.DoesNotContain("buyer@example.com", JsonSerializer.Serialize(answer.Question));
            Assert.Contains(notes.Events, row => row.IdentityId == owner && row.Type == "qa.question_posted");
            Assert.Contains(notes.Events, row => row.IdentityId == shopA && row.Type == "qa.answer_posted");
            Assert.Contains(notes.Events, row => row.IdentityId == shopB && row.Type == "qa.answer_posted");
            Assert.DoesNotContain(notes.Events, row => row.IdentityId == owner && row.Type == "qa.answer_posted");
        }

        [Fact]
        public async Task TimelineKeepsEditsInOrderAndAModeratorCanHideText()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer@example.com");
            var shop = await Identity(db, "shop@example.com");
            var partId = await SeedPart(db, owner, published: true);
            var qa = Service(db);
            var part = await db.BidLotParts.Include(row => row.BidLot).SingleAsync(row => row.PublicId == partId);
            await qa.RecordPublishedAsync(part.BidLotId, CancellationToken.None);
            var asked = await qa.AskAsync(partId, shop, 4, "First wording", CancellationToken.None);
            await qa.EditQuestionAsync(partId, asked.Question!.Id, shop, "Clearer wording", CancellationToken.None);
            await qa.AnswerAsync(partId, asked.Question.Id, owner, "First answer", CancellationToken.None);
            await qa.AnswerAsync(partId, asked.Question.Id, owner, "Revised answer", CancellationToken.None);
            var timeline = await qa.TimelineAsync(partId, null, null, CancellationToken.None);
            var types = timeline.Timeline!.Events.Select(row => row.Type).ToList();
            Assert.Equal(new[] { "partPublished", "questionAsked", "questionEdited", "answerPosted", "answerEdited" }, types);
            Assert.Equal("First wording", timeline.Timeline.Events[2].PriorBody);
            Assert.Equal("Revised answer", timeline.Timeline.Events[4].Body);
            Assert.Equal("First answer", timeline.Timeline.Events[4].PriorBody);

            Assert.True(await qa.HideQuestionAsync(asked.Question.Id, CancellationToken.None));
            var hidden = await qa.ListAsync(partId, null, null, CancellationToken.None);
            Assert.True(hidden.Questions!.Questions[0].HiddenByModerator);
            Assert.Null(hidden.Questions.Questions[0].Body);
            Assert.Null(hidden.Questions.Questions[0].Answer!.Body);
            var after = await qa.TimelineAsync(partId, null, null, CancellationToken.None);
            Assert.Contains(after.Timeline!.Events, row => row.Type == "contentHidden" && row.Body == "hidden by moderator");
            Assert.DoesNotContain(after.Timeline.Events, row => row.Body == "Clearer wording" || row.PriorBody == "First wording");
        }

        private static PartQaService Service(VectarrPostgresDBContext db, IBidLotNotifier? notifier = null)
        {
            return new PartQaService(db, NullLogger<PartQaService>.Instance, notifier);
        }

        private static async Task<Guid> SeedPart(VectarrPostgresDBContext db, int ownerId, bool published)
        {
            var lot = new BidLot
            {
                PublicId = Guid.NewGuid(),
                OwnerIdentityId = ownerId,
                ReferenceNumber = "BL-TEST",
                Name = "Example",
                Status = "open",
                PublishedAt = published ? DateTime.UtcNow : null,
                Parts =
                [
                    new BidLotPart { PublicId = Guid.NewGuid(), PartNumber = "MC-048", PartName = "Hub", Quantity = 2, Status = "open" }
                ]
            };
            db.BidLots.Add(lot);
            await db.SaveChangesAsync();
            return lot.Parts.Single().PublicId;
        }

        private static async Task<int> Identity(VectarrPostgresDBContext db, string email)
        {
            var identity = new Identity { EmailAddress = email };
            db.Add(identity);
            await db.SaveChangesAsync();
            return identity.Id;
        }

        private static VectarrPostgresDBContext NewDb()
        {
            var options = new DbContextOptionsBuilder<VectarrPostgresDBContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            return new VectarrPostgresDBContext(options);
        }

        private sealed class CaptureNotifier : IBidLotNotifier
        {
            public List<(int IdentityId, string Type)> Events { get; } = [];
            public Task PublishAsync(int ownerIdentityId, string eventType, object data, CancellationToken cancellationToken)
            {
                Events.Add((ownerIdentityId, eventType));
                return Task.CompletedTask;
            }
        }
    }
}
