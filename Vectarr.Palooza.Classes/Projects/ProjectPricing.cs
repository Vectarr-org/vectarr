using System.Globalization;
using Vectarr.Palooza.CoreClasses.Enums;

namespace Vectarr.Palooza.Classes.Projects
{
    /// <summary>
    /// Customer prices for one option. Null means that amount cannot be computed.
    /// A zero price is real and is not null.
    /// </summary>
    public readonly record struct ProjectMoney(
        decimal? UnitPriceUsd,
        decimal? UnitPriceInr,
        decimal? LinePriceUsd,
        decimal? LinePriceInr)
    {
        public static ProjectMoney None { get; } = new(null, null, null, null);
    }

    /// <summary>
    /// Customer price = unit cost × (1 + markup%). The markup is the option override when set,
    /// otherwise the project default (30). The result is in the cost's currency, then converted
    /// with the project's USD→INR rate (INR per 1 USD). The other currency is null when no rate
    /// is stored. There is no price when there is no unit cost.
    /// </summary>
    public static class ProjectPricing
    {
        public const decimal DefaultMarkupPercent = 30m;
        public const decimal MaxMarkupPercent = 1000m;
        public const decimal MaxUnitCost = 1_000_000_000m;
        public const decimal MaxExchangeRate = 1_000_000m;
        public const int MaxPilotQuantity = 1_000_000;

        public static bool IsValidMarkup(decimal percent) => percent >= 0 && percent <= MaxMarkupPercent;

        public static bool IsValidRate(decimal rate) => rate > 0 && rate <= MaxExchangeRate;

        public static bool IsValidUnitCost(decimal cost) => cost >= 0 && cost <= MaxUnitCost;

        public static ProjectMoney Quote(
            decimal? unitCost,
            ProjectCostCurrency currency,
            decimal markupPercent,
            decimal? usdToInrRate,
            int quantity)
        {
            if (unitCost is null || !IsValidUnitCost(unitCost.Value) || !IsValidMarkup(markupPercent) || quantity < 1)
            {
                return ProjectMoney.None;
            }

            var markedUp = Round(unitCost.Value * (1m + (markupPercent / 100m)));
            decimal? usd;
            decimal? inr;
            if (currency == ProjectCostCurrency.Inr)
            {
                inr = markedUp;
                usd = usdToInrRate is > 0 ? Round(markedUp / usdToInrRate.Value) : null;
            }
            else
            {
                usd = markedUp;
                inr = usdToInrRate is > 0 ? Round(markedUp * usdToInrRate.Value) : null;
            }

            return new ProjectMoney(
                usd,
                inr,
                usd is null ? null : Round(usd.Value * quantity),
                inr is null ? null : Round(inr.Value * quantity));
        }

        public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

        public static string? Format(decimal? value) => value?.ToString("0.00", CultureInfo.InvariantCulture);
    }
}
