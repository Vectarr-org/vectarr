using Vectarr.Palooza.Classes.Projects;
using Xunit;

namespace Vectarr.Palooza.Tests
{
    public class ProjectComparisonTests
    {
        private static readonly DateTime At = new(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void BestSplitSumsLowestLotBidsAndFlagsUncoveredParts()
        {
            var result = ProjectComparison.Compare(new ProjectComparisonInput
            {
                AllowSplitBidding = true,
                Lots =
                [
                    Lot("lot-a", "CNC", true, ("p1", "BRK-001"), ("p2", "BRK-002")),
                    Lot("lot-b", "Tube", true, ("p3", "TB-001"))
                ],
                Bids =
                [
                    LotBid("cheap-partial", "lot-a", "Supplier A", 30m, 5, "p1"),
                    LotBid("full", "lot-a", "Supplier B", 80m, 4, "p1", "p2"),
                    LotBid("tube", "lot-b", "Supplier B", 40m, 12, "p3")
                ]
            }, At);

            var cnc = result.Lots.Single(lot => lot.Id == "lot-a");
            Assert.Equal("cheap-partial", cnc.Best!.BidId);
            Assert.Equal(30m, cnc.Best.Amount);
            Assert.Equal(["p2"], cnc.Best.UncoveredParts.Select(part => part.Id).ToArray());
            Assert.Equal(70m, result.Split.Amount);
            Assert.Equal(12, result.Split.LeadDays);
            Assert.False(result.Split.CoversAllParts);
            Assert.Equal("p2", result.Split.UncoveredParts.Single().Id);
            Assert.Equal("BRK-002", result.Split.UncoveredParts.Single().PartNumber);
            Assert.Equal(["Supplier A", "Supplier B"], result.Split.SupplierLabels);
        }

        [Fact]
        public void TieBreaksAreCoverageThenLeadTimeThenBidId()
        {
            var sameMoney = ProjectComparison.Compare(Input(
                Lot("lot-a", "CNC", true, ("p1", "A"), ("p2", "B")),
                LotBid("partial", "lot-a", "Supplier A", 10m, 3, "p1"),
                LotBid("full-slow", "lot-a", "Supplier B", 10m, 9, "p1", "p2"),
                LotBid("full-fast-b", "lot-a", "Supplier C", 10m, 4, "p1", "p2"),
                LotBid("full-fast-a", "lot-a", "Supplier D", 10m, 4, "p1", "p2")), At);
            Assert.Equal("full-fast-a", sameMoney.Lots[0].Best!.BidId);

            var lead = ProjectComparison.Compare(Input(
                Lot("lot-a", "CNC", true, ("p1", "A")),
                LotBid("slow", "lot-a", "Supplier A", 10m, 9, "p1"),
                LotBid("fast", "lot-a", "Supplier B", 10m, 2, "p1")), At);
            Assert.Equal("fast", lead.Lots[0].Best!.BidId);
        }

        [Fact]
        public void PartCompositeCompetesAndLosesATieToOneLotBid()
        {
            var cheaper = ProjectComparison.Compare(Input(
                Lot("lot-a", "CNC", true, ("p1", "A"), ("p2", "B")),
                LotBid("lot", "lot-a", "Supplier A", 100m, 8, "p1", "p2"),
                PartBid("part-1", "Supplier B", 20m, 3, "p1"),
                PartBid("part-2", "Supplier C", 25m, 6, "p2")), At);
            Assert.Equal("partComposite", cheaper.Lots[0].Best!.Kind);
            Assert.Equal(45m, cheaper.Lots[0].Best.Amount);
            Assert.Equal(6, cheaper.Lots[0].Best.LeadDays);
            Assert.Equal(["part-1", "part-2"], cheaper.Lots[0].Best.BidIds);
            Assert.Empty(cheaper.Lots[0].Best.UncoveredParts);

            var tie = ProjectComparison.Compare(Input(
                Lot("lot-a", "CNC", true, ("p1", "A"), ("p2", "B")),
                LotBid("lot", "lot-a", "Supplier A", 45m, 6, "p1", "p2"),
                PartBid("part-1", "Supplier B", 20m, 3, "p1"),
                PartBid("part-2", "Supplier C", 25m, 6, "p2")), At);
            Assert.Equal("lotBid", tie.Lots[0].Best!.Kind);
            Assert.Equal("lot", tie.Lots[0].Best.BidId);
        }

        [Fact]
        public void PackageMustCoverEveryCurrentPartAndLowerOptionIgnoresPartialSplits()
        {
            var lots = new List<ComparisonLot>
            {
                Lot("lot-a", "CNC", true, ("p1", "A"), ("p2", "B")),
                Lot("lot-b", "Tube", true, ("p3", "C"))
            };
            var result = ProjectComparison.Compare(new ProjectComparisonInput
            {
                AllowSplitBidding = true,
                Lots = lots,
                Packages = [new ComparisonPackage { Id = "pkg", Name = "Whole package", Kind = "whole", LotIds = ["lot-a", "lot-b"] }],
                Bids =
                [
                    LotBid("a", "lot-a", "Supplier A", 50m, 5, "p1", "p2"),
                    LotBid("b", "lot-b", "Supplier B", 50m, 11, "p3"),
                    PackageBid("short", "pkg", "Supplier C", 90m, 7, "p1", "p2"),
                    PackageBid("full", "pkg", "Supplier D", 120m, 9, "p1", "p2", "p3")
                ]
            }, At);

            Assert.Equal("full", result.Packages[0].Best!.BidId);
            Assert.False(result.Packages[0].Bids.Single(bid => bid.Id == "short").CoversCurrentPackage);
            Assert.Equal(["p3"], result.Packages[0].Bids.Single(bid => bid.Id == "short").MissingParts.Select(part => part.Id).ToArray());
            Assert.Equal(100m, result.Split.Amount);
            Assert.Equal(11, result.Split.LeadDays);
            Assert.True(result.Split.CoversAllParts);
            Assert.Equal("split", result.LowerOption);
            Assert.Equal(120m, result.BestPackage!.Amount);

            var packageCheaper = ProjectComparison.Compare(new ProjectComparisonInput
            {
                AllowSplitBidding = true,
                Lots = lots,
                Packages = [new ComparisonPackage { Id = "pkg", Name = "Whole package", Kind = "whole", LotIds = ["lot-a", "lot-b"] }],
                Bids =
                [
                    LotBid("partial", "lot-a", "Supplier A", 10m, 2, "p1"),
                    PackageBid("full", "pkg", "Supplier D", 50m, 9, "p1", "p2", "p3")
                ]
            }, At);
            Assert.False(packageCheaper.Split.CoversAllParts);
            Assert.Equal(10m, packageCheaper.Split.Amount);
            Assert.Equal("package", packageCheaper.LowerOption);

            var tie = ProjectComparison.Compare(new ProjectComparisonInput
            {
                AllowSplitBidding = true,
                Lots = [Lot("lot-a", "CNC", true, ("p1", "A"))],
                Packages = [new ComparisonPackage { Id = "pkg", Name = "Whole package", Kind = "whole", LotIds = ["lot-a"] }],
                Bids =
                [
                    LotBid("lot", "lot-a", "Supplier A", 40m, 3, "p1"),
                    PackageBid("pkg-bid", "pkg", "Supplier B", 40m, 8, "p1")
                ]
            }, At);
            Assert.Equal("tie", tie.LowerOption);
        }

        [Fact]
        public void InactiveAndForeignCurrencyBidsAreExcludedAndTheResultIsStable()
        {
            var input = Input(
                Lot("lot-a", "CNC", true, ("p1", "A")),
                LotBid("open", "lot-a", "Supplier A", 20m, 4, "p1"),
                new ComparisonBid
                {
                    Id = "closed",
                    Scope = "lot",
                    LotId = "lot-a",
                    SupplierLabel = "Supplier B",
                    Amount = 1m,
                    LeadDays = 1,
                    Currency = "usd",
                    Status = "closed",
                    PartIds = ["p1"]
                },
                new ComparisonBid
                {
                    Id = "gone",
                    Scope = "lot",
                    LotId = "lot-a",
                    SupplierLabel = "Supplier C",
                    Amount = 1m,
                    LeadDays = 1,
                    Currency = "usd",
                    Status = "withdrawn",
                    PartIds = ["p1"]
                },
                new ComparisonBid
                {
                    Id = "eur",
                    Scope = "lot",
                    LotId = "lot-a",
                    SupplierLabel = "Supplier D",
                    Amount = 1m,
                    LeadDays = 1,
                    Currency = "EUR",
                    Status = "submitted",
                    PartIds = ["p1"]
                });
            var first = ProjectComparison.Compare(input, At);
            var second = ProjectComparison.Compare(input, At);
            Assert.Equal("open", first.Lots[0].Best!.BidId);
            Assert.Equal(["currency", "inactive"], first.ExcludedBids.Select(row => row.Reason).ToArray());
            Assert.Equal(first.Split.Amount, second.Split.Amount);
            Assert.Equal(first.Lots[0].Best!.BidId, second.Lots[0].Best!.BidId);
            Assert.Equal(At, first.GeneratedAt);
        }

        [Fact]
        public void LotsClosedToSplitBiddingStayUncovered()
        {
            var result = ProjectComparison.Compare(new ProjectComparisonInput
            {
                AllowSplitBidding = false,
                Lots = [Lot("lot-a", "CNC", true, ("p1", "A"))],
                Bids = [LotBid("lot", "lot-a", "Supplier A", 15m, 2, "p1")]
            }, At);
            Assert.True(result.Lots[0].ExcludedFromSplit);
            Assert.Null(result.Lots[0].Best);
            Assert.Single(result.Lots[0].Bids);
            Assert.False(result.Split.CoversAllParts);
            Assert.Equal("neither", result.LowerOption);
        }

        [Fact]
        public void ShippingStaysOutOfThePriceAndTheAllInFigureIsOnlyAnEstimate()
        {
            var result = ProjectComparison.Compare(new ProjectComparisonInput
            {
                AllowSplitBidding = true,
                Lots =
                [
                    Lot("lot-a", "CNC", true, ("p1", "A")),
                    Lot("lot-b", "Tube", true, ("p2", "B"))
                ],
                Packages = [new ComparisonPackage { Id = "pkg", Name = "Whole package", Kind = "whole", LotIds = ["lot-a", "lot-b"] }],
                Bids =
                [
                    WithShipping(LotBid("cheap", "lot-a", "Supplier A", 40m, 5, "p1"), 30m),
                    WithShipping(LotBid("dear", "lot-b", "Supplier B", 70m, 8, "p2"), 5m),
                    WithShipping(PackageBid("pkg-bid", "pkg", "Supplier C", 120m, 6, "p1", "p2"), 0m)
                ]
            }, At);

            Assert.Equal("cheap", result.Lots.Single(lot => lot.Id == "lot-a").Best!.BidId);
            Assert.Equal(40m, result.Lots.Single(lot => lot.Id == "lot-a").Best!.Amount);
            Assert.Equal(30m, result.Lots.Single(lot => lot.Id == "lot-a").Best!.EstimatedShipping);
            Assert.Equal(70m, result.Lots.Single(lot => lot.Id == "lot-a").Best!.EstimatedAllIn);
            Assert.Equal(110m, result.Split.Amount);
            Assert.Equal(35m, result.Split.EstimatedShipping);
            Assert.Equal(145m, result.Split.EstimatedAllIn);
            Assert.Equal(8, result.Split.LeadDays);
            Assert.Equal(120m, result.BestPackage!.Amount);
            Assert.Equal(0m, result.BestPackage.EstimatedShipping);
            Assert.Equal(120m, result.BestPackage.EstimatedAllIn);
            Assert.Equal("split", result.LowerOption);
            Assert.Equal(ProjectShippingEstimate.AllInLabel, result.EstimatedAllInLabel);

            var missing = ProjectComparison.Compare(Input(
                Lot("lot-a", "CNC", true, ("p1", "A")),
                WithShipping(LotBid("open", "lot-a", "Supplier A", 10m, 3, "p1"), null)), At);
            Assert.Equal(10m, missing.Split.Amount);
            Assert.Null(missing.Split.EstimatedShipping);
            Assert.Null(missing.Split.EstimatedAllIn);

            var both = ProjectComparison.Compare(Input(
                Lot("lot-a", "CNC", true, ("p1", "A"), ("p2", "B")),
                WithShipping(PartBid("part-1", "Supplier A", 10m, 2, "p1"), 4m),
                WithShipping(PartBid("part-2", "Supplier B", 12m, 9, "p2"), 6m)), At);
            Assert.Equal(22m, both.Lots[0].Best!.Amount);
            Assert.Equal(10m, both.Lots[0].Best.EstimatedShipping);
            Assert.Equal(32m, both.Lots[0].Best.EstimatedAllIn);
            Assert.Equal(9, both.Lots[0].Best.LeadDays);
        }

        [Fact]
        public void SupplierLabelsFollowWorkshopIdOrder()
        {
            Assert.Equal("Supplier A", ProjectSupplierLabels.For(2, [10, 2]));
            Assert.Equal("Supplier B", ProjectSupplierLabels.For(10, [10, 2]));
            Assert.Equal("AA", ProjectSupplierLabels.Letters(26));
        }

        private static ProjectComparisonInput Input(ComparisonLot lot, params ComparisonBid[] bids)
        {
            return new ProjectComparisonInput { AllowSplitBidding = true, Lots = [lot], Bids = bids.ToList() };
        }

        private static ComparisonLot Lot(string id, string name, bool split, params (string Id, string Number)[] parts)
        {
            return new ComparisonLot
            {
                Id = id,
                Name = name,
                SplitBidding = split,
                Parts = parts.Select(part => new ComparisonPart { Id = part.Id, PartNumber = part.Number }).ToList()
            };
        }

        private static ComparisonBid LotBid(string id, string lotId, string label, decimal amount, int lead, params string[] parts)
        {
            return new ComparisonBid
            {
                Id = id,
                Scope = "lot",
                LotId = lotId,
                SupplierLabel = label,
                Amount = amount,
                LeadDays = lead,
                Currency = "usd",
                Status = "submitted",
                PartIds = parts.ToList()
            };
        }

        private static ComparisonBid PartBid(string id, string label, decimal amount, int lead, string partId)
        {
            return new ComparisonBid
            {
                Id = id,
                Scope = "part",
                SupplierLabel = label,
                Amount = amount,
                LeadDays = lead,
                Currency = "usd",
                Status = "submitted",
                PartIds = [partId]
            };
        }

        private static ComparisonBid WithShipping(ComparisonBid bid, decimal? estimatedShipping)
        {
            bid.EstimatedShipping = estimatedShipping;
            return bid;
        }

        private static ComparisonBid PackageBid(string id, string packageId, string label, decimal amount, int lead, params string[] parts)
        {
            return new ComparisonBid
            {
                Id = id,
                Scope = "package",
                PackageId = packageId,
                SupplierLabel = label,
                Amount = amount,
                LeadDays = lead,
                Currency = "usd",
                Status = "submitted",
                PartIds = parts.ToList()
            };
        }
    }
}
