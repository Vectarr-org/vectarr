namespace Vectarr.Palooza.Classes.Projects
{
    /// <summary>
    /// Stable anonymised labels. The lowest workshop id on the project is Supplier A.
    /// The label does not change when another shop bids, and it is not the workshop id.
    /// </summary>
    public static class ProjectSupplierLabels
    {
        public static string For(int workshopId, IEnumerable<int> workshopIdsOnProject)
        {
            var ordered = workshopIdsOnProject.Distinct().OrderBy(id => id).ToList();
            var index = ordered.IndexOf(workshopId);
            if (index < 0)
            {
                index = ordered.Count;
                ordered.Add(workshopId);
            }

            return "Supplier " + Letters(index);
        }

        public static string Letters(int index)
        {
            if (index < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            var n = index + 1;
            var chars = new Stack<char>();
            while (n > 0)
            {
                n--;
                chars.Push((char)('A' + (n % 26)));
                n /= 26;
            }

            return new string(chars.ToArray());
        }
    }
}
