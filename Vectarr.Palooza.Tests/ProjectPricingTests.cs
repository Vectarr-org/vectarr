using Vectarr.Palooza.Classes.Projects;
using Vectarr.Palooza.CoreClasses.Enums;
using Xunit;

namespace Vectarr.Palooza.Tests
{
    public class ProjectPricingTests
    {
        [Fact]
        public void DefaultMarkupIsThirtyPercent()
        {
            Assert.Equal(30m, ProjectPricing.DefaultMarkupPercent);
        }

        [Fact]
        public void UsdCostIsMarkedUpThenConverted()
        {
            var money = ProjectPricing.Quote(10.00m, ProjectCostCurrency.Usd, 30m, 80m, 4);

            Assert.Equal(13.00m, money.UnitPriceUsd);
            Assert.Equal(1040.00m, money.UnitPriceInr);
            Assert.Equal(52.00m, money.LinePriceUsd);
            Assert.Equal(4160.00m, money.LinePriceInr);
        }

        [Fact]
        public void InrCostUsesTheOptionMarkupOverrideAndDividesByTheRate()
        {
            var money = ProjectPricing.Quote(80m, ProjectCostCurrency.Inr, 25m, 80m, 4);

            Assert.Equal(100.00m, money.UnitPriceInr);
            Assert.Equal(1.25m, money.UnitPriceUsd);
            Assert.Equal(400.00m, money.LinePriceInr);
            Assert.Equal(5.00m, money.LinePriceUsd);
        }

        [Fact]
        public void MissingCostProducesNoPrice()
        {
            var money = ProjectPricing.Quote(null, ProjectCostCurrency.Usd, 30m, 80m, 2);

            Assert.Null(money.UnitPriceUsd);
            Assert.Null(money.UnitPriceInr);
            Assert.Null(money.LinePriceUsd);
            Assert.Null(money.LinePriceInr);
        }

        [Fact]
        public void ZeroCostIsARealPrice()
        {
            var money = ProjectPricing.Quote(0m, ProjectCostCurrency.Usd, 30m, 80m, 3);

            Assert.Equal(0.00m, money.UnitPriceUsd);
            Assert.Equal(0.00m, money.UnitPriceInr);
            Assert.Equal(0.00m, money.LinePriceUsd);
            Assert.Equal(0.00m, money.LinePriceInr);
        }

        [Fact]
        public void MissingRateLeavesTheOtherCurrencyNull()
        {
            var money = ProjectPricing.Quote(10.01m, ProjectCostCurrency.Usd, 30m, null, 3);

            Assert.Equal(13.01m, money.UnitPriceUsd);
            Assert.Null(money.UnitPriceInr);
            Assert.Equal(39.03m, money.LinePriceUsd);
            Assert.Null(money.LinePriceInr);
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(1000.01)]
        public void InvalidMarkupProducesNoPrice(double markup)
        {
            var money = ProjectPricing.Quote(10m, ProjectCostCurrency.Usd, (decimal)markup, 80m, 1);
            Assert.Null(money.UnitPriceUsd);
        }
    }
}
