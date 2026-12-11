using Vectarr.Palooza.Classes.Projects;
using Xunit;

namespace Vectarr.Palooza.Tests
{
    public class ProjectAwardPlannerTests
    {
        [Fact]
        public void PackageAwardClosesOverlappingLotAndPartBids()
        {
            var decision = ProjectAwardPlanner.Decide("package", Bids(), new HashSet<string>());
            Assert.True(decision.Ok);
            Assert.Equal(["lot-a", "part-b"], decision.CloseBidIds);
            Assert.DoesNotContain("lot-c", decision.CloseBidIds);
            Assert.Equal(["p1", "p2"], decision.AwardPartIds);
        }

        [Fact]
        public void LotAwardClosesAPackageThatIncludesTheLot()
        {
            var decision = ProjectAwardPlanner.Decide("lot-a", Bids(), new HashSet<string>());
            Assert.True(decision.Ok);
            Assert.Equal(["package"], decision.CloseBidIds);
            Assert.DoesNotContain("lot-c", decision.CloseBidIds);
        }

        [Fact]
        public void ASecondAwardCannotReuseAPartAndAWithdrawnBidCannotWin()
        {
            var overlap = ProjectAwardPlanner.Decide("lot-c", Bids(), new HashSet<string>(["p3"]));
            Assert.False(overlap.Ok);
            Assert.Contains("already covers", overlap.Error);

            var withdrawn = ProjectAwardPlanner.Decide("old", [
                new AwardBidSnapshot { Id = "old", Status = "withdrawn", PartIds = ["p1"] }
            ], new HashSet<string>());
            Assert.False(withdrawn.Ok);
        }

        private static List<AwardBidSnapshot> Bids()
        {
            return
            [
                new AwardBidSnapshot { Id = "package", Status = "submitted", PartIds = ["p1", "p2"] },
                new AwardBidSnapshot { Id = "lot-a", Status = "submitted", PartIds = ["p1"] },
                new AwardBidSnapshot { Id = "part-b", Status = "submitted", PartIds = ["p2"] },
                new AwardBidSnapshot { Id = "lot-c", Status = "submitted", PartIds = ["p3"] }
            ];
        }
    }
}
