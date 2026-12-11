namespace Vectarr.Palooza.Classes.Jobs
{
    /// <summary>
    /// A job's own ship-to. Street is never stored here. Shops see city, state, and country only.
    /// </summary>
    public sealed class JobShipToFields
    {
        public string? City { get; set; }
        public string? State { get; set; }
        public string? PostalCode { get; set; }
        public string? Country { get; set; }

        public bool IsEmpty =>
            string.IsNullOrWhiteSpace(City)
            && string.IsNullOrWhiteSpace(State)
            && string.IsNullOrWhiteSpace(PostalCode)
            && string.IsNullOrWhiteSpace(Country);
    }

    public static class JobShipToRules
    {
        /// <summary>
        /// Checkout address wins. An address already stored on the job wins over the profile.
        /// The profile fills only a completely empty ship-to.
        /// </summary>
        public static JobShipToFields Resolve(JobShipToFields? stored, JobShipToFields? checkout, JobShipToFields? profile)
        {
            if (checkout != null && !checkout.IsEmpty)
            {
                return Copy(checkout);
            }

            if (stored != null && !stored.IsEmpty)
            {
                return Copy(stored);
            }

            return profile == null ? new JobShipToFields() : Copy(profile);
        }

        /// <summary>Shops never receive postal code, street, or a buyer name from this object.</summary>
        public static JobShipToFields ForShop(JobShipToFields? source)
        {
            return new JobShipToFields
            {
                City = Clean(source?.City),
                State = Clean(source?.State),
                Country = Clean(source?.Country),
                PostalCode = null
            };
        }

        public static JobShipToFields Copy(JobShipToFields source)
        {
            return new JobShipToFields
            {
                City = Clean(source.City),
                State = Clean(source.State),
                PostalCode = Clean(source.PostalCode),
                Country = Clean(source.Country)
            };
        }

        private static string? Clean(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
