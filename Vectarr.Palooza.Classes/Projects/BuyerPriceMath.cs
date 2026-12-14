namespace Vectarr.Palooza.Classes.Projects
{
    /// <summary>
    /// Percent added to a shop price when the buyer price is stored.
    /// The default lives here and in appsettings under <see cref="SectionName"/>.
    /// There is no per-job override. The calculation reads <see cref="Percent"/> and does not embed a number.
    /// </summary>
    public sealed class BuyerMarkupOptions
    {
        public const string SectionName = "BuyerMarkup";
        public const decimal DefaultPercent = 30m;

        /// <summary>Non-negative percent. 30 means the buyer price is 130% of the shop price before rounding.</summary>
        public decimal Percent { get; set; } = DefaultPercent;
    }

    /// <summary>
    /// Turns a shop price into the price a buyer sees.
    /// Shipping, the field estimated shipping, taxes, and tariffs are not inputs and are never added.
    /// Quoted shipping is charged later, at cost, by <see cref="BuyerOrderTotal"/>.
    /// Lead time is not an input.
    /// Rounding is to cents with <see cref="MidpointRounding.AwayFromZero"/>: a remainder of exactly half a cent
    /// rounds away from zero (11.055 becomes 11.06, 0.065 becomes 0.07). This is not banker's rounding.
    /// Each price is rounded on its own, so rounded line prices can differ from a rounded total by one cent.
    /// </summary>
    public static class BuyerPriceMath
    {
        public static decimal NormalizePercent(decimal percent)
        {
            return percent >= 0 ? percent : new BuyerMarkupOptions().Percent;
        }

        public static decimal Apply(decimal shopPrice, decimal percent)
        {
            var used = NormalizePercent(percent);
            var increase = shopPrice * used / 100m;
            return decimal.Round(shopPrice + increase, 2, MidpointRounding.AwayFromZero);
        }
    }
}
