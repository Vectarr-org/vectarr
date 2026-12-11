namespace Vectarr.Palooza.Classes.Projects
{
    public static class BuyerProjectPackageKinds
    {
        public const string Whole = "whole";
        public const string Set = "set";
    }

    public static class BuyerProjectBidScopes
    {
        public const string Part = "part";
        public const string Lot = "lot";
        public const string Package = "package";

        public static bool TryNormalize(string? value, out string scope)
        {
            scope = (value ?? "").Trim().ToLowerInvariant();
            return scope is Part or Lot or Package;
        }
    }

    public static class BuyerProjectBidStatuses
    {
        public const string Submitted = "submitted";
        public const string Withdrawn = "withdrawn";
        public const string Awarded = "awarded";
        public const string Closed = "closed";
    }

    public static class BuyerProjectRoutes
    {
        public const string Projects = "api/projects";
        public const string ShopProjects = "api/shop/projects";
        public const string AdminProjects = "api/admin/projects";
    }

    public static class ProjectMoney
    {
        public const decimal MaxAmount = 100000000m;

        public static bool IsValidAmount(decimal amount)
        {
            return amount >= 0 && amount <= MaxAmount && decimal.Round(amount, 2, MidpointRounding.AwayFromZero) == amount;
        }
    }

    /// <summary>
    /// Vendor shipping is a separate estimate. It is never folded into the price
    /// and never added to a charged total. A missing estimate stays null rather than becoming zero.
    /// </summary>
    public static class ProjectShippingEstimate
    {
        public const string AllInLabel =
            "Estimate only. estimatedShipping is not part of the price and is not added to the charged total.";

        public static decimal? AllIn(decimal price, decimal? estimatedShipping)
        {
            return estimatedShipping.HasValue ? price + estimatedShipping.Value : null;
        }

        public static decimal? Sum(IEnumerable<decimal?> values)
        {
            decimal total = 0;
            var any = false;
            foreach (var value in values)
            {
                if (!value.HasValue)
                {
                    return null;
                }

                any = true;
                total += value.Value;
            }

            return any ? total : null;
        }
    }

    /// <summary>Project orders are a separate path. The flag defaults off and the charge step does not call a provider.</summary>
    public sealed class ProjectOrderOptions
    {
        public const string SectionName = "ProjectOrders";
        public const string FlagName = "ProjectOrders:Enabled";
        public bool Enabled { get; set; }
    }

    public static class ProjectOrderCharge
    {
        public const string PaymentPending = "paymentPending";
        public const string NotCharged = "notCharged";
        public const string DisabledMessage = "Project orders are not enabled.";
        public const string NotChargedMessage =
            "No payment provider is connected for project orders. Nothing was charged. Instant-quote checkout, dueToday, and Bid.Shipping are not used.";
    }
}
