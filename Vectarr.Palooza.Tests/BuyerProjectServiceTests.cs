using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Vectarr.Palooza.ApiBusiness.Services.BidLotServices;
using Vectarr.Palooza.ApiBusiness.Services.BuyerProjectServices;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Classes.Projects;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.Model;
using Vectarr.Palooza.WebApi.Controllers;
using Xunit;

namespace Vectarr.Palooza.Tests
{
    public class BuyerProjectServiceTests
    {
        [Fact]
        public async Task BuyerCanRegroupPartsAndCannotCollideOrMoveAnAward()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer-a@example.com");
            var other = await Identity(db, "buyer-b@example.com");
            var first = await SubmitLot(db, owner, "LOT-A", "CNC", ("BRK-001", "Bracket"), ("BRK-002", "Plate"));
            var second = await SubmitLot(db, owner, "LOT-B", "CNC", ("BRK-001", "Other bracket"));
            var projects = new BuyerProjectService(db);
            var created = await projects.CreateAsync(owner, new BuyerProjectCreateRequest
            {
                Name = "Example assembly",
                ClientReference = "PRJ-1",
                AllowSplitBidding = true,
                LotIds = [first.Id, second.Id]
            }, CancellationToken.None);
            Assert.Equal(201, created.StatusCode);
            var projectId = created.Project!.Id;
            var moved = await projects.MovePartsAsync(owner, projectId, new BuyerProjectMoveRequest
            {
                PartIds = [first.Parts.Single(part => part.PartNumber == "BRK-002").Id],
                NewLot = new BuyerProjectNewLotRequest { Name = "Sheet metal", Process = "sheet", SplitBidding = true }
            }, CancellationToken.None);
            Assert.Equal(200, moved.StatusCode);
            Assert.Equal(3, moved.Project!.Lots.Count);
            Assert.Contains(moved.Project.Lots, lot => lot.Name == "Sheet metal" && lot.Parts.Any(part => part.PartNumber == "BRK-002"));

            var clash = await projects.MovePartsAsync(owner, projectId, new BuyerProjectMoveRequest
            {
                PartIds = [first.Parts.Single(part => part.PartNumber == "BRK-001").Id],
                TargetLotId = second.Id
            }, CancellationToken.None);
            Assert.Equal(400, clash.StatusCode);
            Assert.Contains("unique", clash.Message);

            Assert.Equal(404, (await projects.MovePartsAsync(other, projectId, new BuyerProjectMoveRequest
            {
                PartIds = [first.Parts[0].Id],
                TargetLotId = second.Id
            }, CancellationToken.None)).StatusCode);

            await projects.SetPublishedAsync(projectId, true, CancellationToken.None);
            var shop = await Shop(db, "Secret Shop", "hidden-shop@example.com", "555-0199");
            var part = first.Parts.Single(row => row.PartNumber == "BRK-001");
            var bid = await projects.SubmitBidAsync(shop, projectId, new BuyerProjectBidRequest
            {
                Scope = "part",
                PartId = part.Id,
                Amount = 18m,
                LeadDays = 4
            }, CancellationToken.None);
            Assert.Equal(201, bid.StatusCode);
            var awarded = await projects.AwardAsync(projectId, bid.Bid!.Id, owner, false, owner, CancellationToken.None);
            Assert.Equal(200, awarded.StatusCode);
            var blocked = await projects.MovePartsAsync(owner, projectId, new BuyerProjectMoveRequest
            {
                PartIds = [part.Id],
                TargetLotId = second.Id
            }, CancellationToken.None);
            Assert.Equal(400, blocked.StatusCode);
            Assert.Contains("awarded", blocked.Message);
        }

        [Fact]
        public async Task OtherBuyersAreNotFoundAndShopsOnlySeePublishedProjects()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer-a@example.com");
            var other = await Identity(db, "buyer-b@example.com");
            var lot = await SubmitLot(db, owner, "LOT-A", "CNC", ("BRK-001", "Bracket"));
            var projects = new BuyerProjectService(db);
            var created = await projects.CreateAsync(owner, new BuyerProjectCreateRequest
            {
                Name = "Example assembly",
                ClientReference = "PRJ-1",
                Notes = "Ship the lot together",
                LotIds = [lot.Id]
            }, CancellationToken.None);
            var id = created.Project!.Id;
            Assert.Equal(404, (await projects.GetAsync(other, id, null, null, CancellationToken.None)).StatusCode);
            Assert.Equal(404, (await projects.CompareAsync(other, id, null, null, CancellationToken.None)).StatusCode);

            var shop = await Shop(db, "Secret Shop", "hidden-shop@example.com", "555-0199");
            Assert.Equal(404, (await projects.GetShopAsync(shop, id, null, null, CancellationToken.None)).StatusCode);
            Assert.Empty((await projects.ListShopAsync(null, null, 1, 25, CancellationToken.None)).List!.Projects);

            Assert.True(await projects.SetPublishedAsync(id, true, CancellationToken.None));
            var visible = await projects.GetShopAsync(shop, id, null, null, CancellationToken.None);
            Assert.Equal(200, visible.StatusCode);
            var json = JsonSerializer.Serialize(visible.Project);
            Assert.Contains("Example assembly", json);
            Assert.Contains("Ship the lot together", json);
            Assert.DoesNotContain("PRJ-1", json);
            Assert.DoesNotContain("78702", json);
            Assert.DoesNotContain("buyer-a@example.com", json);
            Assert.DoesNotContain("Secret Shop", json);
            Assert.Empty(BuyerProjectJson.FindForbidden(JsonDocument.Parse(json).RootElement));
            var buyer = await projects.GetAsync(owner, id, null, null, CancellationToken.None);
            Assert.Contains("78702", JsonSerializer.Serialize(buyer.Project));
            var listed = (await projects.ListShopAsync(null, null, 1, 25, CancellationToken.None)).List!.Projects.Single();
            Assert.Equal("Austin", listed.ShipToCity);
            Assert.Equal("TX", listed.ShipToState);
            Assert.Equal("US", listed.ShipToCountry);
            var listJson = JsonSerializer.Serialize(listed);
            Assert.DoesNotContain("78702", listJson);
            Assert.DoesNotContain("postalCode", listJson);
        }

        [Fact]
        public async Task LotBidsMayBePartialAndPackageBidsMustCoverEveryPart()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer-a@example.com");
            var seeded = await Seed(db, owner);
            var projects = new BuyerProjectService(db);
            var shop = await Shop(db, "Secret Shop", "hidden-shop@example.com", "555-0199");
            var partialPackage = await projects.SubmitBidAsync(shop, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "package",
                PackageId = seeded.PackageId,
                PartIds = [seeded.PartA1],
                Amount = 10m,
                LeadDays = 3
            }, CancellationToken.None);
            Assert.Equal(400, partialPackage.StatusCode);
            Assert.Contains("Leave partIds", partialPackage.Message);

            var badBreakdown = await projects.SubmitBidAsync(shop, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "package",
                PackageId = seeded.PackageId,
                Amount = 90m,
                LeadDays = 12,
                LotBreakdown = [new BuyerProjectLotAmountModel { LotId = seeded.LotA, Amount = 10m }]
            }, CancellationToken.None);
            Assert.Equal(400, badBreakdown.StatusCode);

            var package = await projects.SubmitBidAsync(shop, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "package",
                PackageId = seeded.PackageId,
                Amount = 90m,
                Currency = "USD",
                LeadDays = 12,
                Notes = "Whole product",
                LotBreakdown =
                [
                    new BuyerProjectLotAmountModel { LotId = seeded.LotA, Amount = 60m },
                    new BuyerProjectLotAmountModel { LotId = seeded.LotB, Amount = 30m }
                ]
            }, CancellationToken.None);
            Assert.Equal(201, package.StatusCode);
            Assert.Equal(3, package.Bid!.CoveredPartIds.Count);
            Assert.Equal(60m, package.Bid.LotBreakdown.Single(row => row.LotId == seeded.LotA).Amount);

            var partialLot = await projects.SubmitBidAsync(shop, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "lot",
                LotId = seeded.LotA,
                PartIds = [seeded.PartA1],
                Amount = 25m,
                LeadDays = 6
            }, CancellationToken.None);
            Assert.Equal(201, partialLot.StatusCode);
            Assert.Equal([seeded.PartA1], partialLot.Bid!.CoveredPartIds);

            var duplicate = await projects.SubmitBidAsync(shop, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "lot",
                LotId = seeded.LotA,
                PartIds = [seeded.PartA1, seeded.PartA2],
                Amount = 40m,
                LeadDays = 6
            }, CancellationToken.None);
            Assert.Equal(409, duplicate.StatusCode);

            await projects.SetLotSplitAsync(owner, seeded.ProjectId, seeded.LotB, false, CancellationToken.None);
            var blocked = await projects.SubmitBidAsync(shop, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "lot",
                LotId = seeded.LotB,
                PartIds = [seeded.PartB],
                Amount = 15m,
                LeadDays = 2
            }, CancellationToken.None);
            Assert.Equal(400, blocked.StatusCode);
            Assert.Contains("split bidding", blocked.Message);

            var otherShop = await Shop(db, "Other Shop", "other-shop@example.com", "555-0101");
            Assert.Equal(404, (await projects.WithdrawBidAsync(otherShop, seeded.ProjectId, package.Bid.Id, CancellationToken.None)).StatusCode);
        }

        [Fact]
        public async Task ComparisonPicksThePackageAndAwardingItClosesLotBids()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer-a@example.com");
            var other = await Identity(db, "buyer-b@example.com");
            var seeded = await Seed(db, owner);
            var projects = new BuyerProjectService(db);
            var low = await Shop(db, "Low Shop", "low@example.com", "555-0102");
            var high = await Shop(db, "High Shop", "high@example.com", "555-0103");
            Assert.True(low < high || high < low);
            await projects.SubmitBidAsync(low, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "lot",
                LotId = seeded.LotA,
                PartIds = [seeded.PartA1, seeded.PartA2],
                Amount = 100m,
                LeadDays = 10
            }, CancellationToken.None);
            var lotB = await projects.SubmitBidAsync(high, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "lot",
                LotId = seeded.LotB,
                PartIds = [seeded.PartB],
                Amount = 40m,
                LeadDays = 21
            }, CancellationToken.None);
            var package = await projects.SubmitBidAsync(high, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "package",
                PackageId = seeded.PackageId,
                Amount = 120m,
                LeadDays = 14
            }, CancellationToken.None);
            var comparison = await projects.CompareAsync(owner, seeded.ProjectId, null, null, CancellationToken.None);
            Assert.Equal(182m, comparison.Comparison!.Split.Amount);
            Assert.Equal(21, comparison.Comparison.Split.LeadDays);
            Assert.True(comparison.Comparison.Split.CoversAllParts);
            Assert.Equal(156m, comparison.Comparison.BestPackage!.Amount);
            Assert.Equal("package", comparison.Comparison.LowerOption);
            Assert.DoesNotContain("Low Shop", JsonSerializer.Serialize(comparison.Comparison));
            Assert.DoesNotContain("High Shop", JsonSerializer.Serialize(comparison.Comparison));
            Assert.Empty(BuyerProjectJson.FindForbidden(JsonDocument.Parse(JsonSerializer.Serialize(comparison.Comparison)).RootElement));

            Assert.Equal(404, (await projects.AwardAsync(seeded.ProjectId, package.Bid!.Id, other, false, other, CancellationToken.None)).StatusCode);
            var awarded = await projects.AwardAsync(seeded.ProjectId, package.Bid.Id, owner, false, owner, CancellationToken.None);
            Assert.Equal(200, awarded.StatusCode);
            Assert.Equal("awarded", awarded.Project!.Status);
            Assert.All(awarded.Project.Lots.SelectMany(lot => lot.Parts), part => Assert.Equal("awarded", part.Status));
            Assert.Contains(awarded.Project.Bids, bid => bid.Id == lotB.Bid!.Id && bid.Status == "closed");
            Assert.Contains(awarded.Project.Bids, bid => bid.Id == package.Bid.Id && bid.Status == "awarded");
            var again = await projects.AwardAsync(seeded.ProjectId, lotB.Bid.Id, owner, false, owner, CancellationToken.None);
            Assert.Equal(400, again.StatusCode);

            var admin = await projects.GetAdminAsync(seeded.ProjectId, null, null, CancellationToken.None);
            Assert.Contains("High Shop", JsonSerializer.Serialize(admin.Project));
            Assert.DoesNotContain("555-0103", JsonSerializer.Serialize(admin.Project));
        }

        [Fact]
        public async Task AwardingALotClosesThePackageAndTheBuyerSeesTheShopOnlyThen()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer-a@example.com");
            var seeded = await Seed(db, owner);
            var projects = new BuyerProjectService(db);
            var shop = await Shop(db, "Secret Shop", "hidden-shop@example.com", "555-0199");
            var lotBid = await projects.SubmitBidAsync(shop, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "lot",
                LotId = seeded.LotA,
                PartIds = [seeded.PartA1, seeded.PartA2],
                Amount = 80m,
                LeadDays = 9,
                Notes = "CNC only"
            }, CancellationToken.None);
            var package = await projects.SubmitBidAsync(shop, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "package",
                PackageId = seeded.PackageId,
                Amount = 200m,
                LeadDays = 20
            }, CancellationToken.None);
            var beforeProject = (await projects.GetAsync(owner, seeded.ProjectId, null, null, CancellationToken.None)).Project;
            Assert.Contains(beforeProject!.Bids, bid => bid.Amount == 104m && bid.Notes == "CNC only");
            var before = JsonSerializer.Serialize(beforeProject);
            Assert.DoesNotContain("Secret Shop", before);
            Assert.DoesNotContain("Denver", before);
            Assert.DoesNotContain("555-0199", before);
            Assert.DoesNotContain("hidden-shop@example.com", before);
            Assert.DoesNotContain("80202", before);
            Assert.DoesNotContain("9 Hidden Ave", before);
            Assert.Empty(BuyerProjectJson.FindForbidden(JsonDocument.Parse(before).RootElement));

            var adminBefore = JsonSerializer.Serialize((await projects.GetAdminAsync(seeded.ProjectId, null, null, CancellationToken.None)).Project);
            Assert.Contains("Secret Shop", adminBefore);
            Assert.Contains("Denver", adminBefore);
            Assert.DoesNotContain("555-0199", adminBefore);
            Assert.DoesNotContain("80202", adminBefore);
            Assert.Empty(BuyerProjectJson.FindForbidden(JsonDocument.Parse(adminBefore).RootElement));

            var awarded = await projects.AwardAsync(seeded.ProjectId, lotBid.Bid!.Id, owner, false, owner, CancellationToken.None);
            Assert.Equal("closed", awarded.Project!.Bids.Single(bid => bid.Id == package.Bid!.Id).Status);
            var after = JsonSerializer.Serialize(awarded.Project);
            Assert.DoesNotContain("Secret Shop", after);
            Assert.DoesNotContain("Denver", after);
            Assert.Null(awarded.Project.Bids.Single(bid => bid.Status == "awarded").AwardedSupplier);
            Assert.DoesNotContain("555-0199", after);
            Assert.DoesNotContain("hidden-shop@example.com", after);
            Assert.DoesNotContain("80202", after);
            Assert.DoesNotContain("9 Hidden Ave", after);
            Assert.Empty(BuyerProjectJson.FindForbidden(JsonDocument.Parse(after).RootElement));
            Assert.Equal(400, (await projects.AwardAsync(seeded.ProjectId, package.Bid.Id, owner, false, owner, CancellationToken.None)).StatusCode);
        }

        [Fact]
        public async Task StatusRollsUpAndTheCustomerPageCanPollWithEtag()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer-a@example.com");
            var lot = await SubmitLot(db, owner, "LOT-A", "CNC", ("BRK-001", "Bracket"));
            var projects = new BuyerProjectService(db);
            var created = await projects.CreateAsync(owner, new BuyerProjectCreateRequest
            {
                Name = "Example assembly",
                LotIds = [lot.Id]
            }, CancellationToken.None);
            var id = created.Project!.Id;
            var partId = lot.Parts[0].Id;
            Assert.Equal("draft", created.Project.Status);
            Assert.Equal(["draft"], created.Project.Lots[0].Parts[0].Timeline.Select(row => row.Status).ToArray());

            Assert.True(await projects.SetPublishedAsync(id, true, CancellationToken.None));
            var posted = await projects.StatusAsync(owner, id, null, null, CancellationToken.None);
            Assert.Equal("posted", posted.Status!.Status);
            Assert.Contains("posted", posted.Status.Lots[0].Parts[0].Timeline.Select(row => row.Status));

            var questions = await projects.SetQuestionsAsync(id, partId, true, owner, false, CancellationToken.None);
            Assert.Equal("questionsOpen", questions.Project!.Lots[0].Parts[0].Status);
            Assert.True(questions.Project.Lots[0].Parts[0].QuestionsOpen);

            var shop = await Shop(db, "Secret Shop", "hidden-shop@example.com", "555-0199");
            var bid = await projects.SubmitBidAsync(shop, id, new BuyerProjectBidRequest
            {
                Scope = "part",
                PartId = partId,
                Amount = 12m,
                LeadDays = 3
            }, CancellationToken.None);
            var withBids = await projects.GetAsync(owner, id, null, null, CancellationToken.None);
            Assert.Equal("bidsIn", withBids.Project!.Status);
            Assert.Equal(400, (await projects.SetProgressAsync(id, partId, "inProduction", owner, null, false, CancellationToken.None)).StatusCode);
            var cached = await projects.GetAsync(owner, id, withBids.ETag, null, CancellationToken.None);
            Assert.True(cached.NotModified);
            var since = await projects.StatusAsync(owner, id, null, withBids.Project.UpdatedAt, CancellationToken.None);
            Assert.True(since.NotModified);

            await projects.AwardAsync(id, bid.Bid!.Id, owner, false, owner, CancellationToken.None);
            var payable = await db.BuyerProjectOrders.SingleAsync();
            Assert.Equal(200, (await new BuyerProjectOrderService(db, new ProjectOrderOptions { Enabled = true }).MarkPaidAsync(owner, true, id, payable.PublicId, new BuyerProjectMarkPaidRequest { Method = "wire", Reference = "W-1", Amount = payable.AmountDue }, CancellationToken.None)).StatusCode);
            var awarded = await projects.GetAsync(owner, id, withBids.ETag, null, CancellationToken.None);
            Assert.False(awarded.NotModified);
            Assert.Equal("awarded", awarded.Project!.Status);
            var shipped = await projects.SetProgressAsync(id, partId, "shipped", owner, null, false, CancellationToken.None);
            Assert.Equal("shipped", shipped.Project!.Status);
            Assert.Equal(400, (await projects.SetProgressAsync(id, partId, "inProduction", owner, null, false, CancellationToken.None)).StatusCode);
            var delivered = await projects.SetProgressAsync(id, partId, "delivered", null, shop, false, CancellationToken.None);
            Assert.Equal("delivered", delivered.Project!.Lots[0].Parts[0].Status);
            Assert.Equal(
                ["draft", "posted", "questionsOpen", "bidsIn", "awarded", "shipped", "delivered"],
                delivered.Project.Lots[0].Parts[0].Timeline.Select(row => row.Status).ToArray());
        }

        [Fact]
        public async Task ProjectOrdersStayOffUnlessTheFlagIsOnAndNeverCharge()
        {
            var source = File.ReadAllText(RepoFile("Vectarr.Palooza.ApiBusiness/Services/BuyerProjectServices/BuyerProjectOrderService.cs"));
            Assert.DoesNotContain("PaymentIntent", source);
            Assert.DoesNotContain("QuoteRequest", source);
            Assert.DoesNotContain("dueToday", source);
            Assert.DoesNotContain("RateCard", source);
            Assert.DoesNotContain("Bid.Shipping", source);

            await using var db = NewDb();
            var owner = await Identity(db, "buyer-a@example.com");
            var other = await Identity(db, "buyer-b@example.com");
            var seeded = await Seed(db, owner);
            var projects = new BuyerProjectService(db);
            var shopA = await Shop(db, "Secret Shop", "hidden-shop@example.com", "555-0199");
            var shopB = await Shop(db, "Other Shop", "other-shop@example.com", "555-0101");
            var bidA = await projects.SubmitBidAsync(shopA, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "lot",
                LotId = seeded.LotA,
                PartIds = [seeded.PartA1, seeded.PartA2],
                Amount = 80m,
                LeadDays = 8
            }, CancellationToken.None);
            var bidB = await projects.SubmitBidAsync(shopB, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "lot",
                LotId = seeded.LotB,
                PartIds = [seeded.PartB],
                Amount = 45m,
                LeadDays = 15
            }, CancellationToken.None);
            await projects.AwardAsync(seeded.ProjectId, bidA.Bid!.Id, owner, false, owner, CancellationToken.None);
            await projects.AwardAsync(seeded.ProjectId, bidB.Bid!.Id, owner, false, owner, CancellationToken.None);

            var disabled = new BuyerProjectOrderService(db, new ProjectOrderOptions { Enabled = false });
            var hidden = await disabled.CreateAsync(owner, seeded.ProjectId, CancellationToken.None);
            Assert.Equal(404, hidden.StatusCode);
            Assert.Equal(ProjectOrderCharge.DisabledMessage, hidden.Message);
            Assert.Single(await db.BuyerProjectOrders.ToListAsync());

            var orders = new BuyerProjectOrderService(db, new ProjectOrderOptions { Enabled = true });
            Assert.Equal(404, (await orders.CreateAsync(other, seeded.ProjectId, CancellationToken.None)).StatusCode);
            var created = await orders.CreateAsync(owner, seeded.ProjectId, CancellationToken.None);
            Assert.True(created.Order!.Replayed);
            Assert.Equal(162.50m, created.Order.Total);
            Assert.Equal(162.50m, created.Order.AmountDue);
            Assert.Equal("notCharged", created.Order.ChargeStatus);
            Assert.Equal(ProjectPaymentStatus.AwaitingPayment, created.Order.PaymentStatus);
            Assert.Contains("Nothing was charged", created.Order.ChargeMessage);
            Assert.Equal(2, created.Order.Lines.Count);
            var orderJson = JsonSerializer.Serialize(created.Order);
            Assert.DoesNotContain("Secret Shop", orderJson);
            Assert.DoesNotContain("Denver", orderJson);
            Assert.DoesNotContain("555-0199", orderJson);
            Assert.DoesNotContain("hidden-shop@example.com", orderJson);
            Assert.DoesNotContain("80202", orderJson);
            Assert.Empty(BuyerProjectJson.FindForbidden(JsonDocument.Parse(orderJson).RootElement));

            var replay = await orders.CreateAsync(owner, seeded.ProjectId, CancellationToken.None);
            Assert.True(replay.Order!.Replayed);
            Assert.Equal(created.Order.Id, replay.Order.Id);
            Assert.Equal(1, await db.BuyerProjectOrders.CountAsync());

            var charged = await orders.ChargeAsync(owner, seeded.ProjectId, created.Order.Id, CancellationToken.None);
            Assert.Equal("notCharged", charged.Order!.ChargeStatus);
            Assert.Equal(162.50m, charged.Order.Total);
            Assert.Equal(ProjectPaymentStatus.AwaitingPayment, charged.Order.PaymentStatus);
            Assert.Contains("Nothing was charged", charged.Order.ChargeMessage);
        }

        [Fact]
        public async Task EstimatedShippingStaysSeparateAndIsChargedAtCost()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer-a@example.com");
            var seeded = await Seed(db, owner);
            var projects = new BuyerProjectService(db);
            var shop = await Shop(db, "Secret Shop", "hidden-shop@example.com", "555-0199");
            var other = await Shop(db, "Other Shop", "other-shop@example.com", "555-0101");

            var part = await projects.SubmitBidAsync(shop, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "part",
                PartId = seeded.PartA1,
                Amount = 18m,
                EstimatedShipping = 4.50m,
                LeadDays = 3
            }, CancellationToken.None);
            Assert.Equal(201, part.StatusCode);
            Assert.Equal(18m, part.Bid!.Amount);
            Assert.Equal(4.50m, part.Bid.EstimatedShipping);
            Assert.Equal(200, (await projects.WithdrawBidAsync(shop, seeded.ProjectId, part.Bid.Id, CancellationToken.None)).StatusCode);

            var rejected = await projects.SubmitBidAsync(other, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "part",
                PartId = seeded.PartA2,
                Amount = 10m,
                EstimatedShipping = -1m,
                LeadDays = 2
            }, CancellationToken.None);
            Assert.Equal(400, rejected.StatusCode);

            var lot = await projects.SubmitBidAsync(shop, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "lot",
                LotId = seeded.LotA,
                PartIds = [seeded.PartA1, seeded.PartA2],
                Amount = 80m,
                EstimatedShipping = 15m,
                LeadDays = 8
            }, CancellationToken.None);
            var package = await projects.SubmitBidAsync(other, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "package",
                PackageId = seeded.PackageId,
                Amount = 200m,
                EstimatedShipping = 20m,
                LeadDays = 14
            }, CancellationToken.None);
            Assert.Equal(15m, lot.Bid!.EstimatedShipping);
            Assert.Equal(80m, lot.Bid.Amount);
            Assert.Equal(20m, package.Bid!.EstimatedShipping);
            Assert.Equal(200m, package.Bid.Amount);

            var lotB = await projects.SubmitBidAsync(other, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "lot",
                LotId = seeded.LotB,
                PartIds = [seeded.PartB],
                Amount = 45m,
                LeadDays = 6
            }, CancellationToken.None);

            var comparison = await projects.CompareAsync(owner, seeded.ProjectId, null, null, CancellationToken.None);
            Assert.Equal(104m, comparison.Comparison!.Lots.Single(row => row.Id == seeded.LotA.ToString("D")).Best!.Amount);
            Assert.Equal(15m, comparison.Comparison.Lots.Single(row => row.Id == seeded.LotA.ToString("D")).Best!.EstimatedShipping);
            Assert.Equal(119m, comparison.Comparison.Lots.Single(row => row.Id == seeded.LotA.ToString("D")).Best!.EstimatedAllIn);
            Assert.Equal(162.50m, comparison.Comparison.Split.Amount);
            Assert.Null(comparison.Comparison.Split.EstimatedShipping);
            Assert.Null(comparison.Comparison.Split.EstimatedAllIn);
            Assert.Equal(8, comparison.Comparison.Split.LeadDays);
            Assert.Equal(260m, comparison.Comparison.BestPackage!.Amount);
            Assert.Equal(20m, comparison.Comparison.BestPackage.EstimatedShipping);
            Assert.Equal(280m, comparison.Comparison.BestPackage.EstimatedAllIn);
            Assert.Equal("split", comparison.Comparison.LowerOption);

            await projects.AwardAsync(seeded.ProjectId, lot.Bid.Id, owner, false, owner, CancellationToken.None);
            await projects.AwardAsync(seeded.ProjectId, lotB.Bid!.Id, owner, false, owner, CancellationToken.None);
            var json = JsonSerializer.Serialize(comparison.Comparison);
            Assert.Contains("estimatedShipping", json);
            Assert.Contains("estimatedAllIn", json);
            Assert.Contains(ProjectShippingEstimate.AllInLabel, json);
            Assert.Empty(BuyerProjectJson.FindForbidden(JsonDocument.Parse(json).RootElement));

            var orders = new BuyerProjectOrderService(db, new ProjectOrderOptions { Enabled = true });
            var created = await orders.CreateAsync(owner, seeded.ProjectId, CancellationToken.None);
            Assert.Equal(177.50m, created.Order!.Total);
            Assert.Equal(177.50m, created.Order.AmountDue);
            Assert.Equal(15m, created.Order.Shipping);
            Assert.Equal(BuyerOrderTotal.ShippingNotIncluded, created.Order.ShippingNote);
            Assert.Null(created.Order.EstimatedAllIn);
            Assert.Equal(104m, created.Order.Lines.Single(line => line.BidId == lot.Bid.Id).Amount);
            Assert.Equal(15m, created.Order.Lines.Single(line => line.BidId == lot.Bid.Id).EstimatedShipping);
            Assert.Null(created.Order.Lines.Single(line => line.BidId == lot.Bid.Id).ShippingNote);
            Assert.Equal(58.50m, created.Order.Lines.Single(line => line.BidId == lotB.Bid.Id).Amount);
            Assert.Null(created.Order.Lines.Single(line => line.BidId == lotB.Bid.Id).EstimatedShipping);
            Assert.Equal(BuyerOrderTotal.ShippingNotIncluded, created.Order.Lines.Single(line => line.BidId == lotB.Bid.Id).ShippingNote);
            var loaded = await orders.GetAsync(owner, seeded.ProjectId, created.Order.Id, CancellationToken.None);
            Assert.Equal(created.Order.Id, loaded.Order!.Id);
            Assert.Equal(177.50m, loaded.Order.Total);
            var stranger = await Identity(db, "buyer-b@example.com");
            Assert.Equal(404, (await orders.GetAsync(stranger, seeded.ProjectId, null, CancellationToken.None)).StatusCode);
            var disabled = new BuyerProjectOrderService(db, new ProjectOrderOptions { Enabled = false });
            Assert.Equal(404, (await disabled.GetAsync(owner, seeded.ProjectId, null, CancellationToken.None)).StatusCode);
            Assert.Equal(ProjectOrderCharge.DisabledMessage, (await disabled.GetAsync(owner, seeded.ProjectId, null, CancellationToken.None)).Message);
            var charged = await orders.ChargeAsync(owner, seeded.ProjectId, created.Order.Id, CancellationToken.None);
            Assert.Equal(177.50m, charged.Order!.Total);
            Assert.Equal("notCharged", charged.Order.ChargeStatus);
            Assert.Equal(ProjectPaymentStatus.AwaitingPayment, charged.Order.PaymentStatus);
        }

        [Fact]
        public async Task FeatureFlagIsReadableWithoutCallingTheOrderRouteAndBidsNotifyTheBuyer()
        {
            await using var db = NewDb();
            Assert.False(new BuyerProjectService(db).Features().ProjectOrdersEnabled);
            Assert.True(new BuyerProjectService(db, orders: new ProjectOrderOptions { Enabled = true }).Features().ProjectOrdersEnabled);

            var owner = await Identity(db, "buyer-a@example.com");
            var seeded = await Seed(db, owner);
            var notifier = new RecordingNotifier();
            var projects = new BuyerProjectService(db, notifier, new ProjectOrderOptions { Enabled = true });
            var shop = await Shop(db, "Secret Shop", "hidden-shop@example.com", "555-0199");
            var detail = await projects.GetAsync(owner, seeded.ProjectId, null, null, CancellationToken.None);
            Assert.True(detail.Project!.ProjectOrdersEnabled);

            var bid = await projects.SubmitBidAsync(shop, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "part",
                PartId = seeded.PartA1,
                Amount = 18m,
                EstimatedShipping = 4m,
                LeadTimeDays = 7
            }, CancellationToken.None);
            Assert.Equal(201, bid.StatusCode);
            Assert.Equal(7, bid.Bid!.LeadTimeDays);
            Assert.Equal(7, bid.Bid.LeadDays);
            await projects.AwardAsync(seeded.ProjectId, bid.Bid.Id, owner, false, owner, CancellationToken.None);

            Assert.Equal(["project.bid_received", "project.awarded"], notifier.Events.Select(row => row.Type).ToArray());
            var received = notifier.Events[0].Json;
            Assert.Contains("\"estimatedShipping\":4", received);
            Assert.Contains("23.4", received);
            Assert.DoesNotContain("\"amount\":18", received);
            Assert.Contains("\"leadTimeDays\":7", received);
            Assert.DoesNotContain("Secret Shop", received);
            Assert.DoesNotContain("555-0199", received);
            Assert.DoesNotContain("hidden-shop@example.com", received);
            var awarded = notifier.Events[1].Json;
            Assert.DoesNotContain("Secret Shop", awarded);
            Assert.DoesNotContain("Denver", awarded);
            Assert.Contains("\"estimatedShipping\":4", awarded);
            Assert.DoesNotContain("555-0199", awarded);
            Assert.DoesNotContain("hidden-shop@example.com", awarded);
        }

        [Fact]
        public void FeaturesRouteDoesNotUseTheOrderPath()
        {
            var method = typeof(BuyerProjectsController).GetMethod(nameof(BuyerProjectsController.Features));
            Assert.NotNull(method);
            Assert.Equal("features", method!.GetCustomAttributes(typeof(HttpGetAttribute), inherit: true).Cast<HttpGetAttribute>().Single().Template);
            Assert.NotEmpty(method.GetCustomAttributes(typeof(AllowAnonymousAttribute), inherit: true));
            Assert.DoesNotContain("orders", method.GetCustomAttributes(typeof(HttpGetAttribute), inherit: true).Cast<HttpGetAttribute>().Single().Template);
        }

        [Fact]
        public void BuyerProjectRoutesUseTheBidLotApiKeyPolicy()
        {
            var authorize = typeof(BuyerProjectsController)
                .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
                .Cast<AuthorizeAttribute>()
                .Single();
            Assert.Equal(BidLotRoutes.BuyerPolicy, authorize.Policy);
            Assert.Contains(
                typeof(BuyerProjectsController).GetCustomAttributes(typeof(EnableRateLimitingAttribute), inherit: true).Cast<EnableRateLimitingAttribute>(),
                attribute => attribute.PolicyName == BidLotRoutes.RateLimitPolicy);
        }

        private static async Task<Seeded> Seed(VectarrPostgresDBContext db, int owner)
        {
            var lotA = await SubmitLot(db, owner, "LOT-A", "CNC", ("BRK-001", "Bracket"), ("BRK-002", "Plate"));
            var lotB = await SubmitLot(db, owner, "LOT-B", "tube", ("TB-001", "Rail"));
            var projects = new BuyerProjectService(db);
            var created = await projects.CreateAsync(owner, new BuyerProjectCreateRequest
            {
                Name = "Example assembly",
                ClientReference = "PRJ-1",
                AllowSplitBidding = true,
                OfferWholePackage = true,
                Currency = "usd",
                LotIds = [lotA.Id, lotB.Id]
            }, CancellationToken.None);
            Assert.Equal(201, created.StatusCode);
            await projects.SetPublishedAsync(created.Project!.Id, true, CancellationToken.None);
            return new Seeded
            {
                ProjectId = created.Project.Id,
                PackageId = created.Project.Packages.Single(row => row.Kind == "whole").Id,
                LotA = lotA.Id,
                LotB = lotB.Id,
                PartA1 = lotA.Parts.Single(part => part.PartNumber == "BRK-001").Id,
                PartA2 = lotA.Parts.Single(part => part.PartNumber == "BRK-002").Id,
                PartB = lotB.Parts.Single().Id
            };
        }

        private static async Task<BidLotBuyerModel> SubmitLot(
            VectarrPostgresDBContext db,
            int owner,
            string reference,
            string process,
            params (string Number, string Name)[] parts)
        {
            var partJson = string.Join(",", parts.Select(part =>
                $$"""{ "partNumber": "{{part.Number}}", "partName": "{{part.Name}}", "quantity": 4, "material": "6061-T6", "process": "{{process}}" }"""));
            var json = $$"""
                {
                  "clientReference": "{{reference}}",
                  "name": "{{reference}}",
                  "process": "{{process}}",
                  "shipTo": { "city": "Austin", "state": "TX", "postalCode": "78702", "country": "US" },
                  "parts": [ {{partJson}} ]
                }
                """;
            var created = await new BidLotService(db, new MemoryFileStore(), NullLogger<BidLotService>.Instance)
                .SubmitAsync(new BidLotSubmitRequest
                {
                    OwnerIdentityId = owner,
                    ManifestText = json,
                    ManifestFormat = "json",
                    Route = "POST /api/bid-lots"
                }, CancellationToken.None);
            Assert.Equal(201, created.StatusCode);
            return created.Bulk!.Lots[0];
        }

        private static async Task<int> Identity(VectarrPostgresDBContext db, string email)
        {
            var identity = new Identity { EmailAddress = email };
            db.Add(identity);
            await db.SaveChangesAsync();
            return identity.Id;
        }

        private static async Task<int> Shop(VectarrPostgresDBContext db, string name, string email, string phone)
        {
            var workshop = new Workshop
            {
                Name = name,
                Email = email,
                PhoneNumber = phone,
                UserAccount = new UserAccount
                {
                    UserName = email,
                    Email = email,
                    Identity = new Identity { EmailAddress = email }
                },
                Address = new Address
                {
                    City = "Denver",
                    State = "CO",
                    PostalCode = "80202",
                    Street1 = "9 Hidden Ave"
                }
            };
            db.Add(workshop);
            await db.SaveChangesAsync();
            return workshop.Id;
        }

        private static VectarrPostgresDBContext NewDb()
        {
            var options = new DbContextOptionsBuilder<VectarrPostgresDBContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            return new VectarrPostgresDBContext(options);
        }

        private static string RepoFile(string relative)
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Vectarr.Palooza.WebApi.sln")))
            {
                dir = dir.Parent;
            }

            if (dir == null)
            {
                throw new DirectoryNotFoundException("Could not find the repository root.");
            }

            return Path.Combine(dir.FullName, relative);
        }

        private sealed class Seeded
        {
            public Guid ProjectId { get; init; }
            public Guid PackageId { get; init; }
            public Guid LotA { get; init; }
            public Guid LotB { get; init; }
            public Guid PartA1 { get; init; }
            public Guid PartA2 { get; init; }
            public Guid PartB { get; init; }
        }

        private sealed class RecordingNotifier : IBidLotNotifier
        {
            public List<(int IdentityId, string Type, string Json)> Events { get; } = [];

            public Task PublishAsync(int ownerIdentityId, string eventType, object data, CancellationToken cancellationToken)
            {
                Events.Add((ownerIdentityId, eventType, JsonSerializer.Serialize(data)));
                return Task.CompletedTask;
            }
        }

        private sealed class MemoryFileStore : IBidLotFileStore
        {
            public Task<StoredBidLotFile> SaveAsync(string originalFileName, Stream content, CancellationToken cancellationToken)
            {
                return Task.FromResult(new StoredBidLotFile(Guid.NewGuid().ToString("N"), 1, "application/octet-stream"));
            }

            public Stream OpenRead(string storedFileName) => throw new FileNotFoundException();
        }
    }
}
