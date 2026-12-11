namespace Vectarr.Palooza.CoreClasses.Enums
{
    /// <summary>
    /// Customer-visible lifecycle of one project line.
    /// Numeric values are stored; the API uses camelCase names.
    /// </summary>
    public enum ProjectLineStatus
    {
        Quoted = 0,
        PendingSupplier = 1,
        AwaitingCustomer = 2,
        SuppliedByCustomer = 3,
        Removed = 4
    }
}
