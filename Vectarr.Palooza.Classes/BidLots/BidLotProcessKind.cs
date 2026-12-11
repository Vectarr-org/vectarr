namespace Vectarr.Palooza.Classes.BidLots
{
    /// <summary>
    /// Public process bucket for the instant-quote library.
    /// The machining library maps <c>print</c> to <c>3d-print</c> and any other token
    /// except <c>cnc</c> to <c>other</c>, so tube, wire, and sheet still display there.
    /// </summary>
    public static class BidLotProcessKind
    {
        public const string Cnc = "cnc";
        public const string Print = "print";
        public const string Tube = "tube";
        public const string Wire = "wire";
        public const string Sheet = "sheet";
        public const string Other = "other";

        public static string From(string? process, string? processDetail = null)
        {
            var text = ((process ?? "") + " " + (processDetail ?? "")).Trim().ToLowerInvariant();
            if (text.Length == 0)
            {
                return Other;
            }

            if (Contains(text, "3d print", "3d-print", "fdm", "sla", "sls", "mjf", "additive", "print"))
            {
                return Print;
            }

            if (Contains(text, "wire"))
            {
                return Wire;
            }

            if (Contains(text, "tube", "cope"))
            {
                return Tube;
            }

            if (Contains(text, "sheet"))
            {
                return Sheet;
            }

            if (Contains(text, "cnc", "mill", "turn", "lathe", "machining", "edm"))
            {
                return Cnc;
            }

            return Other;
        }

        private static bool Contains(string text, params string[] tokens)
        {
            foreach (var token in tokens)
            {
                if (text.Contains(token, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
