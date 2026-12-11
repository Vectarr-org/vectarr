namespace Vectarr.Palooza.Classes.Projects
{
    public sealed class ComparisonPart
    {
        public string Id { get; set; } = "";
        public string PartNumber { get; set; } = "";
    }

    public sealed class ComparisonLot
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public int SortOrder { get; set; }
        public bool SplitBidding { get; set; } = true;
        public List<ComparisonPart> Parts { get; set; } = [];
    }

    public sealed class ComparisonPackage
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Kind { get; set; } = BuyerProjectPackageKinds.Set;
        public int SortOrder { get; set; }
        public List<string> LotIds { get; set; } = [];
    }

    public sealed class ComparisonLotAmount
    {
        public string LotId { get; set; } = "";
        public decimal Amount { get; set; }
    }

    public sealed class ComparisonBid
    {
        public string Id { get; set; } = "";
        public string Scope { get; set; } = "";
        public string? LotId { get; set; }
        public string? PackageId { get; set; }
        public string SupplierLabel { get; set; } = "";
        public decimal Amount { get; set; }
        public decimal? EstimatedShipping { get; set; }
        public int LeadDays { get; set; }
        public string Currency { get; set; } = "usd";
        public string Status { get; set; } = BuyerProjectBidStatuses.Submitted;
        public string? Notes { get; set; }
        public List<string> PartIds { get; set; } = [];
        public List<ComparisonLotAmount> LotBreakdown { get; set; } = [];
    }

    public sealed class ProjectComparisonInput
    {
        public string Currency { get; set; } = "usd";
        public bool AllowSplitBidding { get; set; } = true;
        public List<ComparisonLot> Lots { get; set; } = [];
        public List<ComparisonPackage> Packages { get; set; } = [];
        public List<ComparisonBid> Bids { get; set; } = [];
    }

    public sealed class ComparisonPartRef
    {
        public string Id { get; set; } = "";
        public string PartNumber { get; set; } = "";
    }

    public sealed class ComparisonBidView
    {
        public string Id { get; set; } = "";
        public string Scope { get; set; } = "";
        public string Status { get; set; } = "";
        public string SupplierLabel { get; set; } = "";
        public decimal Amount { get; set; }
        public decimal? EstimatedShipping { get; set; }
        public decimal? EstimatedAllIn { get; set; }
        public string Currency { get; set; } = "";
        public int LeadDays { get; set; }
        public int LeadTimeDays
        {
            get => LeadDays;
            set => LeadDays = value;
        }
        public string? Notes { get; set; }
        public List<string> CoveredPartIds { get; set; } = [];
        public List<ComparisonPartRef> UncoveredParts { get; set; } = [];
        public bool CoverageComplete { get; set; }
        public List<ComparisonLotAmount> LotBreakdown { get; set; } = [];
    }

    public sealed class SplitChoice
    {
        public string Kind { get; set; } = "";
        public string? BidId { get; set; }
        public List<string> BidIds { get; set; } = [];
        public List<string> SupplierLabels { get; set; } = [];
        public decimal Amount { get; set; }
        public decimal? EstimatedShipping { get; set; }
        public decimal? EstimatedAllIn { get; set; }
        public int LeadDays { get; set; }
        public int LeadTimeDays
        {
            get => LeadDays;
            set => LeadDays = value;
        }
        public List<string> CoveredPartIds { get; set; } = [];
        public List<ComparisonPartRef> UncoveredParts { get; set; } = [];
    }

    public sealed class LotComparison
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public bool SplitBidding { get; set; }
        public bool ExcludedFromSplit { get; set; }
        public List<ComparisonPartRef> Parts { get; set; } = [];
        public List<ComparisonBidView> Bids { get; set; } = [];
        public SplitChoice? Best { get; set; }
    }

    public sealed class SplitPlan
    {
        public decimal? Amount { get; set; }
        public decimal? EstimatedShipping { get; set; }
        public decimal? EstimatedAllIn { get; set; }
        public int? LeadDays { get; set; }
        public int? LeadTimeDays
        {
            get => LeadDays;
            set => LeadDays = value;
        }
        public bool CoversAllParts { get; set; }
        public List<string> SupplierLabels { get; set; } = [];
        public List<ComparisonPartRef> UncoveredParts { get; set; } = [];
    }

    public sealed class PackageBidView
    {
        public string Id { get; set; } = "";
        public string Status { get; set; } = "";
        public string SupplierLabel { get; set; } = "";
        public decimal Amount { get; set; }
        public decimal? EstimatedShipping { get; set; }
        public decimal? EstimatedAllIn { get; set; }
        public string Currency { get; set; } = "";
        public int LeadDays { get; set; }
        public int LeadTimeDays
        {
            get => LeadDays;
            set => LeadDays = value;
        }
        public string? Notes { get; set; }
        public bool CoversCurrentPackage { get; set; }
        public List<string> CoveredPartIds { get; set; } = [];
        public List<ComparisonPartRef> MissingParts { get; set; } = [];
        public List<ComparisonLotAmount> LotBreakdown { get; set; } = [];
    }

    public sealed class PackageChoice
    {
        public string BidId { get; set; } = "";
        public string SupplierLabel { get; set; } = "";
        public decimal Amount { get; set; }
        public decimal? EstimatedShipping { get; set; }
        public decimal? EstimatedAllIn { get; set; }
        public int LeadDays { get; set; }
        public int LeadTimeDays
        {
            get => LeadDays;
            set => LeadDays = value;
        }
    }

    public sealed class PackageComparison
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Kind { get; set; } = "";
        public List<string> LotIds { get; set; } = [];
        public List<ComparisonPartRef> Parts { get; set; } = [];
        public List<PackageBidView> Bids { get; set; } = [];
        public PackageChoice? Best { get; set; }
    }

    public sealed class BestPackage
    {
        public string PackageId { get; set; } = "";
        public string BidId { get; set; } = "";
        public string SupplierLabel { get; set; } = "";
        public decimal Amount { get; set; }
        public decimal? EstimatedShipping { get; set; }
        public decimal? EstimatedAllIn { get; set; }
        public int LeadDays { get; set; }
        public int LeadTimeDays
        {
            get => LeadDays;
            set => LeadDays = value;
        }
    }

    public sealed class ExcludedBid
    {
        public string Id { get; set; } = "";
        public string Reason { get; set; } = "";
    }

    public sealed class ProjectComparisonResult
    {
        public const string Basis =
            "Best split picks, per lot, the lowest submitted price, then the bid that covers more parts, then the shorter lead time, then the bid id. estimatedShipping is reported separately and is not part of that price. estimatedAllIn adds them only as a labeled estimate. A part-by-part total competes with lot bids. Equal price and coverage prefer one lot bid. Lead time for a plan is the longest chosen lead time. A package bid counts only when it covers every current part in that package. lowerOption compares complete prices only, not the shipping estimate.";

        public string Currency { get; set; } = "usd";
        public DateTime GeneratedAt { get; set; }
        public string Rule { get; set; } = Basis;
        public string EstimatedAllInLabel { get; set; } = ProjectShippingEstimate.AllInLabel;
        public List<LotComparison> Lots { get; set; } = [];
        public SplitPlan Split { get; set; } = new();
        public List<PackageComparison> Packages { get; set; } = [];
        public BestPackage? BestPackage { get; set; }
        /// <summary>split, package, tie, or neither. Neither means no plan covers every part.</summary>
        public string LowerOption { get; set; } = "neither";
        public List<ExcludedBid> ExcludedBids { get; set; } = [];
    }

    /// <summary>Pure, deterministic comparison. It does not read a clock or a database.</summary>
    public static class ProjectComparison
    {
        private const string CompositeKey = "~composite";

        public static ProjectComparisonResult Compare(ProjectComparisonInput input, DateTime generatedAtUtc)
        {
            var currency = NormalizeCurrency(input.Currency);
            var lots = input.Lots
                .OrderBy(lot => lot.SortOrder)
                .ThenBy(lot => lot.Id, StringComparer.Ordinal)
                .ToList();
            var partLookup = lots
                .SelectMany(lot => lot.Parts)
                .GroupBy(part => part.Id, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First().PartNumber, StringComparer.Ordinal);

            var excluded = new List<ExcludedBid>();
            var visible = new List<ComparisonBid>();
            foreach (var bid in input.Bids.OrderBy(bid => bid.Id, StringComparer.Ordinal))
            {
                if (!MatchesCurrency(bid, currency))
                {
                    excluded.Add(new ExcludedBid { Id = bid.Id, Reason = "currency" });
                    continue;
                }

                if (string.Equals(bid.Status, BuyerProjectBidStatuses.Declined, StringComparison.Ordinal))
                {
                    excluded.Add(new ExcludedBid { Id = bid.Id, Reason = "declined" });
                    continue;
                }

                if (bid.Status is BuyerProjectBidStatuses.Submitted or BuyerProjectBidStatuses.Awarded or BuyerProjectBidStatuses.Closed)
                {
                    visible.Add(bid);
                    continue;
                }

                excluded.Add(new ExcludedBid { Id = bid.Id, Reason = "inactive" });
            }

            var submitted = visible.Where(bid => bid.Status == BuyerProjectBidStatuses.Submitted).ToList();
            var lotResults = new List<LotComparison>();
            var chosen = new List<Candidate>();

            foreach (var lot in lots)
            {
                var partIds = lot.Parts.Select(part => part.Id).ToHashSet(StringComparer.Ordinal);
                var excludedFromSplit = !input.AllowSplitBidding || !lot.SplitBidding;
                var best = excludedFromSplit ? null : ChooseLot(lot, submitted, partIds);
                if (best != null)
                {
                    chosen.Add(best);
                }

                lotResults.Add(new LotComparison
                {
                    Id = lot.Id,
                    Name = lot.Name,
                    SplitBidding = lot.SplitBidding && input.AllowSplitBidding,
                    ExcludedFromSplit = excludedFromSplit,
                    Parts = Refs(lot.Parts),
                    Bids = LotBidViews(lot, visible, partIds, partLookup),
                    Best = best == null ? null : ToChoice(best, partIds, partLookup)
                });
            }

            var coveredBySplit = chosen.SelectMany(candidate => candidate.Covered).ToHashSet(StringComparer.Ordinal);
            var allParts = lots.SelectMany(lot => lot.Parts).ToList();
            var uncovered = allParts.Where(part => !coveredBySplit.Contains(part.Id)).ToList();
            var splitShipping = chosen.Count == 0 ? null : ProjectShippingEstimate.Sum(chosen.Select(candidate => candidate.EstimatedShipping));
            var splitAmount = chosen.Count == 0 ? (decimal?)null : chosen.Sum(candidate => candidate.Amount);
            var split = new SplitPlan
            {
                Amount = splitAmount,
                EstimatedShipping = splitShipping,
                EstimatedAllIn = splitAmount.HasValue ? ProjectShippingEstimate.AllIn(splitAmount.Value, splitShipping) : null,
                LeadDays = chosen.Count == 0 ? null : chosen.Max(candidate => candidate.LeadDays),
                CoversAllParts = allParts.Count > 0 && uncovered.Count == 0,
                SupplierLabels = chosen.SelectMany(candidate => candidate.Labels).Distinct(StringComparer.Ordinal).OrderBy(label => label, StringComparer.Ordinal).ToList(),
                UncoveredParts = Refs(uncovered)
            };

            var packageResults = new List<PackageComparison>();
            var packageBests = new List<(PackageComparison Package, PackageBidView Bid)>();
            foreach (var package in input.Packages.OrderBy(package => package.SortOrder).ThenBy(package => package.Id, StringComparer.Ordinal))
            {
                var packageLots = package.LotIds
                    .Distinct(StringComparer.Ordinal)
                    .Select(id => lots.FirstOrDefault(lot => string.Equals(lot.Id, id, StringComparison.Ordinal)))
                    .Where(lot => lot != null)
                    .Cast<ComparisonLot>()
                    .ToList();
                var packageParts = packageLots.SelectMany(lot => lot.Parts).ToList();
                var packagePartIds = packageParts.Select(part => part.Id).ToHashSet(StringComparer.Ordinal);
                var bids = visible
                    .Where(bid => bid.Scope == BuyerProjectBidScopes.Package && string.Equals(bid.PackageId, package.Id, StringComparison.Ordinal))
                    .OrderBy(bid => bid.Amount)
                    .ThenBy(bid => bid.LeadDays)
                    .ThenBy(bid => bid.Id, StringComparer.Ordinal)
                    .Select(bid => PackageView(bid, packageParts, packagePartIds, partLookup))
                    .ToList();
                var bestBid = bids
                    .Where(bid => bid.CoversCurrentPackage && bid.Status == BuyerProjectBidStatuses.Submitted)
                    .OrderBy(bid => bid.Amount)
                    .ThenBy(bid => bid.LeadDays)
                    .ThenBy(bid => bid.Id, StringComparer.Ordinal)
                    .FirstOrDefault();
                var mapped = new PackageComparison
                {
                    Id = package.Id,
                    Name = package.Name,
                    Kind = package.Kind,
                    LotIds = packageLots.Select(lot => lot.Id).ToList(),
                    Parts = Refs(packageParts),
                    Bids = bids,
                    Best = bestBid == null
                        ? null
                        : new PackageChoice
                        {
                            BidId = bestBid.Id,
                            SupplierLabel = bestBid.SupplierLabel,
                            Amount = bestBid.Amount,
                            EstimatedShipping = bestBid.EstimatedShipping,
                            EstimatedAllIn = bestBid.EstimatedAllIn,
                            LeadDays = bestBid.LeadDays
                        }
                };
                packageResults.Add(mapped);
                if (bestBid != null)
                {
                    packageBests.Add((mapped, bestBid));
                }
            }

            BestPackage? bestPackage = null;
            if (packageBests.Count > 0)
            {
                var winner = packageBests
                    .OrderBy(row => row.Bid.Amount)
                    .ThenBy(row => row.Bid.LeadDays)
                    .ThenBy(row => row.Package.Id, StringComparer.Ordinal)
                    .ThenBy(row => row.Bid.Id, StringComparer.Ordinal)
                    .First();
                bestPackage = new BestPackage
                {
                    PackageId = winner.Package.Id,
                    BidId = winner.Bid.Id,
                    SupplierLabel = winner.Bid.SupplierLabel,
                    Amount = winner.Bid.Amount,
                    EstimatedShipping = winner.Bid.EstimatedShipping,
                    EstimatedAllIn = winner.Bid.EstimatedAllIn,
                    LeadDays = winner.Bid.LeadDays
                };
            }

            return new ProjectComparisonResult
            {
                Currency = currency,
                GeneratedAt = DateTime.SpecifyKind(generatedAtUtc, DateTimeKind.Utc),
                Lots = lotResults,
                Split = split,
                Packages = packageResults,
                BestPackage = bestPackage,
                LowerOption = Lower(split, bestPackage),
                ExcludedBids = excluded.OrderBy(row => row.Id, StringComparer.Ordinal).ToList()
            };
        }

        private static string Lower(SplitPlan split, BestPackage? package)
        {
            var splitFull = split.CoversAllParts && split.Amount.HasValue;
            if (splitFull && package != null)
            {
                var compare = split.Amount!.Value.CompareTo(package.Amount);
                if (compare < 0)
                {
                    return "split";
                }

                return compare > 0 ? "package" : "tie";
            }

            if (splitFull)
            {
                return "split";
            }

            return package != null ? "package" : "neither";
        }

        private static Candidate? ChooseLot(
            ComparisonLot lot,
            IReadOnlyList<ComparisonBid> submitted,
            HashSet<string> partIds)
        {
            var candidates = new List<Candidate>();
            foreach (var bid in submitted.Where(bid => bid.Scope == BuyerProjectBidScopes.Lot && string.Equals(bid.LotId, lot.Id, StringComparison.Ordinal)))
            {
                var covered = Ordered(bid.PartIds.Where(partIds.Contains));
                if (covered.Count == 0)
                {
                    continue;
                }

                candidates.Add(new Candidate(
                    "lotBid",
                    bid.Id,
                    [bid.Id],
                    [bid.SupplierLabel],
                    bid.Amount,
                    bid.EstimatedShipping,
                    bid.LeadDays,
                    covered,
                    bid.Id));
            }

            var composite = BuildComposite(lot, submitted);
            if (composite != null)
            {
                candidates.Add(composite);
            }

            return candidates
                .OrderBy(candidate => candidate.Amount)
                .ThenByDescending(candidate => candidate.Covered.Count)
                .ThenBy(candidate => candidate.LeadDays)
                .ThenBy(candidate => candidate.SortKey, StringComparer.Ordinal)
                .FirstOrDefault();
        }

        private static Candidate? BuildComposite(ComparisonLot lot, IReadOnlyList<ComparisonBid> submitted)
        {
            var chosen = new List<ComparisonBid>();
            foreach (var part in lot.Parts.OrderBy(part => part.Id, StringComparer.Ordinal))
            {
                var best = submitted
                    .Where(bid => bid.Scope == BuyerProjectBidScopes.Part && bid.PartIds.Contains(part.Id, StringComparer.Ordinal))
                    .OrderBy(bid => bid.Amount)
                    .ThenBy(bid => bid.LeadDays)
                    .ThenBy(bid => bid.Id, StringComparer.Ordinal)
                    .FirstOrDefault();
                if (best != null)
                {
                    chosen.Add(best);
                }
            }

            if (chosen.Count == 0)
            {
                return null;
            }

            return new Candidate(
                "partComposite",
                null,
                chosen.Select(bid => bid.Id).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToList(),
                chosen.Select(bid => bid.SupplierLabel).Distinct(StringComparer.Ordinal).OrderBy(label => label, StringComparer.Ordinal).ToList(),
                chosen.Sum(bid => bid.Amount),
                ProjectShippingEstimate.Sum(chosen.Select(bid => bid.EstimatedShipping)),
                chosen.Max(bid => bid.LeadDays),
                chosen.SelectMany(bid => bid.PartIds).Where(id => lot.Parts.Any(part => part.Id == id)).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToList(),
                CompositeKey);
        }

        private static SplitChoice ToChoice(Candidate candidate, HashSet<string> partIds, Dictionary<string, string> partLookup)
        {
            var uncovered = partIds.Where(id => !candidate.Covered.Contains(id, StringComparer.Ordinal)).OrderBy(id => id, StringComparer.Ordinal);
            return new SplitChoice
            {
                Kind = candidate.Kind,
                BidId = candidate.BidId,
                BidIds = candidate.BidIds,
                SupplierLabels = candidate.Labels.OrderBy(label => label, StringComparer.Ordinal).ToList(),
                Amount = candidate.Amount,
                EstimatedShipping = candidate.EstimatedShipping,
                EstimatedAllIn = ProjectShippingEstimate.AllIn(candidate.Amount, candidate.EstimatedShipping),
                LeadDays = candidate.LeadDays,
                CoveredPartIds = candidate.Covered,
                UncoveredParts = uncovered.Select(id => new ComparisonPartRef { Id = id, PartNumber = partLookup.GetValueOrDefault(id) ?? "" }).ToList()
            };
        }

        private static List<ComparisonBidView> LotBidViews(
            ComparisonLot lot,
            IReadOnlyList<ComparisonBid> visible,
            HashSet<string> partIds,
            Dictionary<string, string> partLookup)
        {
            return visible
                .Where(bid =>
                    (bid.Scope == BuyerProjectBidScopes.Lot && string.Equals(bid.LotId, lot.Id, StringComparison.Ordinal))
                    || (bid.Scope == BuyerProjectBidScopes.Part && bid.PartIds.Any(partIds.Contains)))
                .OrderBy(bid => bid.Amount)
                .ThenBy(bid => bid.LeadDays)
                .ThenBy(bid => bid.Id, StringComparer.Ordinal)
                .Select(bid =>
                {
                    var covered = Ordered(bid.PartIds.Where(partIds.Contains));
                    var uncovered = lot.Parts.Where(part => !covered.Contains(part.Id, StringComparer.Ordinal)).ToList();
                    return new ComparisonBidView
                    {
                        Id = bid.Id,
                        Scope = bid.Scope,
                        Status = bid.Status,
                        SupplierLabel = bid.SupplierLabel,
                        Amount = bid.Amount,
                        EstimatedShipping = bid.EstimatedShipping,
                        EstimatedAllIn = ProjectShippingEstimate.AllIn(bid.Amount, bid.EstimatedShipping),
                        Currency = NormalizeCurrency(bid.Currency),
                        LeadDays = bid.LeadDays,
                        Notes = bid.Notes,
                        CoveredPartIds = covered,
                        UncoveredParts = Refs(uncovered),
                        CoverageComplete = lot.Parts.Count > 0 && uncovered.Count == 0,
                        LotBreakdown = CopyBreakdown(bid.LotBreakdown)
                    };
                })
                .ToList();
        }

        private static PackageBidView PackageView(
            ComparisonBid bid,
            List<ComparisonPart> packageParts,
            HashSet<string> packagePartIds,
            Dictionary<string, string> partLookup)
        {
            var covered = Ordered(bid.PartIds.Where(packagePartIds.Contains));
            var missing = packageParts.Where(part => !covered.Contains(part.Id, StringComparer.Ordinal)).ToList();
            return new PackageBidView
            {
                Id = bid.Id,
                Status = bid.Status,
                SupplierLabel = bid.SupplierLabel,
                Amount = bid.Amount,
                EstimatedShipping = bid.EstimatedShipping,
                EstimatedAllIn = ProjectShippingEstimate.AllIn(bid.Amount, bid.EstimatedShipping),
                Currency = NormalizeCurrency(bid.Currency),
                LeadDays = bid.LeadDays,
                Notes = bid.Notes,
                CoversCurrentPackage = packageParts.Count > 0 && missing.Count == 0,
                CoveredPartIds = covered,
                MissingParts = Refs(missing),
                LotBreakdown = CopyBreakdown(bid.LotBreakdown)
            };
        }

        private static List<ComparisonLotAmount> CopyBreakdown(List<ComparisonLotAmount> amounts)
        {
            return amounts
                .OrderBy(row => row.LotId, StringComparer.Ordinal)
                .Select(row => new ComparisonLotAmount { LotId = row.LotId, Amount = row.Amount })
                .ToList();
        }

        private static List<ComparisonPartRef> Refs(IEnumerable<ComparisonPart> parts)
        {
            return parts
                .OrderBy(part => part.PartNumber, StringComparer.Ordinal)
                .ThenBy(part => part.Id, StringComparer.Ordinal)
                .Select(part => new ComparisonPartRef { Id = part.Id, PartNumber = part.PartNumber })
                .ToList();
        }

        private static List<string> Ordered(IEnumerable<string> ids)
        {
            return ids.Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToList();
        }

        private static bool MatchesCurrency(ComparisonBid bid, string currency)
        {
            return string.Equals(NormalizeCurrency(bid.Currency), currency, StringComparison.Ordinal);
        }

        public static string NormalizeCurrency(string? currency)
        {
            return string.IsNullOrWhiteSpace(currency) ? "usd" : currency.Trim().ToLowerInvariant();
        }

        private sealed record Candidate(
            string Kind,
            string? BidId,
            List<string> BidIds,
            List<string> Labels,
            decimal Amount,
            decimal? EstimatedShipping,
            int LeadDays,
            List<string> Covered,
            string SortKey);
    }
}
