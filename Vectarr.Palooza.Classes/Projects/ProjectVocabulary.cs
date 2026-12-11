using Vectarr.Palooza.CoreClasses.Enums;

namespace Vectarr.Palooza.Classes.Projects
{
    public static class ProjectVocabulary
    {
        public const string Manufactured = "manufactured";
        public const string Purchased = "purchased";

        public const string Quoted = "quoted";
        public const string PendingSupplier = "pendingSupplier";
        public const string AwaitingCustomer = "awaitingCustomer";
        public const string SuppliedByCustomer = "suppliedByCustomer";
        public const string Removed = "removed";

        public const string Usd = "usd";
        public const string Inr = "inr";

        public static string ToApi(ProjectLineKind kind) =>
            kind == ProjectLineKind.Purchased ? Purchased : Manufactured;

        public static string ToApi(ProjectLineStatus status) => status switch
        {
            ProjectLineStatus.Quoted => Quoted,
            ProjectLineStatus.AwaitingCustomer => AwaitingCustomer,
            ProjectLineStatus.SuppliedByCustomer => SuppliedByCustomer,
            ProjectLineStatus.Removed => Removed,
            _ => PendingSupplier
        };

        public static string ToApi(ProjectCostCurrency currency) =>
            currency == ProjectCostCurrency.Inr ? Inr : Usd;

        public static bool TryParseKind(string? text, out ProjectLineKind kind)
        {
            switch (Compact(text))
            {
                case "manufactured":
                    kind = ProjectLineKind.Manufactured;
                    return true;
                case "purchased":
                    kind = ProjectLineKind.Purchased;
                    return true;
                default:
                    kind = ProjectLineKind.Manufactured;
                    return false;
            }
        }

        public static bool TryParseStatus(string? text, out ProjectLineStatus status)
        {
            switch (Compact(text))
            {
                case "quoted":
                    status = ProjectLineStatus.Quoted;
                    return true;
                case "pendingsupplier":
                    status = ProjectLineStatus.PendingSupplier;
                    return true;
                case "awaitingcustomer":
                    status = ProjectLineStatus.AwaitingCustomer;
                    return true;
                case "suppliedbycustomer":
                    status = ProjectLineStatus.SuppliedByCustomer;
                    return true;
                case "removed":
                    status = ProjectLineStatus.Removed;
                    return true;
                default:
                    status = ProjectLineStatus.PendingSupplier;
                    return false;
            }
        }

        public static bool TryParseCurrency(string? text, out ProjectCostCurrency currency)
        {
            switch (Compact(text))
            {
                case "usd":
                    currency = ProjectCostCurrency.Usd;
                    return true;
                case "inr":
                    currency = ProjectCostCurrency.Inr;
                    return true;
                default:
                    currency = ProjectCostCurrency.Usd;
                    return false;
            }
        }

        public static string Compact(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return "";
            }

            var chars = text.Trim().ToLowerInvariant().Where(c => c is not (' ' or '_' or '-' or '#')).ToArray();
            return new string(chars);
        }
    }
}
