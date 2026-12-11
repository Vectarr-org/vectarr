namespace Vectarr.Palooza.Classes.Projects
{
    /// <summary>
    /// Customer-facing part lifecycle. Rollup is the least-advanced part, so a project
    /// stays at the earliest status until every part has moved past it.
    /// </summary>
    public static class ProjectCustomerStatus
    {
        public const string Draft = "draft";
        public const string Posted = "posted";
        public const string QuestionsOpen = "questionsOpen";
        public const string BidsIn = "bidsIn";
        public const string Awarded = "awarded";
        public const string InProduction = "inProduction";
        public const string Shipped = "shipped";
        public const string Delivered = "delivered";

        public static readonly string[] Order =
        [
            Draft,
            Posted,
            QuestionsOpen,
            BidsIn,
            Awarded,
            InProduction,
            Shipped,
            Delivered
        ];

        public static int Rank(string? status)
        {
            var index = Array.IndexOf(Order, status ?? "");
            return index < 0 ? 0 : index;
        }

        public static bool IsProgress(string? status)
        {
            return status is InProduction or Shipped or Delivered;
        }

        public static string ForPart(bool published, bool questionsOpen, bool hasSubmittedBid, bool awarded, string? progress)
        {
            if (awarded)
            {
                if (IsProgress(progress))
                {
                    return progress!;
                }

                return Awarded;
            }

            if (!published)
            {
                return Draft;
            }

            if (hasSubmittedBid)
            {
                return BidsIn;
            }

            if (questionsOpen)
            {
                return QuestionsOpen;
            }

            return Posted;
        }

        public static string Rollup(IEnumerable<string> statuses)
        {
            var list = statuses.ToList();
            if (list.Count == 0)
            {
                return Draft;
            }

            return list.OrderBy(Rank).First();
        }

        public static List<ProjectStatusCount> Counts(IEnumerable<string> statuses)
        {
            var list = statuses.ToList();
            return Order
                .Select(status => new ProjectStatusCount { Status = status, Count = list.Count(item => item == status) })
                .Where(row => row.Count > 0)
                .ToList();
        }

        /// <summary>Progress only moves forward from awarded.</summary>
        public static bool CanAdvance(string? currentProgress, string next)
        {
            if (!IsProgress(next))
            {
                return false;
            }

            var currentRank = string.IsNullOrEmpty(currentProgress) ? Rank(Awarded) : Rank(currentProgress);
            return Rank(next) > currentRank;
        }
    }

    public sealed class ProjectStatusCount
    {
        public string Status { get; set; } = "";
        public int Count { get; set; }
    }
}
