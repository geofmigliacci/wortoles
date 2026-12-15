using System.Collections.ObjectModel;

namespace Wortoles.App.Common;

public static class ObservableCollectionExtensions
{
    /// <summary>
    /// Turns <paramref name="list"/> into <paramref name="wanted"/> by removing what is gone and inserting what is new, so that the controls of
    /// what stays are kept. Entries that stay must be the same objects, in the same order.
    /// </summary>
    public static void Update<T>(this ObservableCollection<T> list, IReadOnlyList<T> wanted)
    {
        foreach (T gone in list.Except(wanted).ToList())
        {
            _ = list.Remove(gone);
        }

        for (int i = 0; i < wanted.Count; i++)
        {
            if (i == list.Count || !Equals(list[i], wanted[i]))
            {
                list.Insert(i, wanted[i]);
            }
        }

        // Only left over when the order did change.
        while (list.Count > wanted.Count)
        {
            list.RemoveAt(list.Count - 1);
        }
    }
}