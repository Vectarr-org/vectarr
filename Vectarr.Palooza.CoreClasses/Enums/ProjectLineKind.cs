namespace Vectarr.Palooza.CoreClasses.Enums
{
    /// <summary>
    /// Whether a project line is made for the project or bought off the shelf.
    /// Numeric values are stored; the API uses the names manufactured and purchased.
    /// </summary>
    public enum ProjectLineKind
    {
        Manufactured = 0,
        Purchased = 1
    }
}
