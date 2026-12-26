namespace FlowBatyr;

internal static class Spelling
{
    internal static string Hint(string name, IEnumerable<string> known)
    {
        var matches = known.Where(candidate => Close(name, candidate)).Distinct().Take(2).ToArray();
        return matches.Length == 1 ? $" Did you mean '{matches[0]}'?" : "";
    }

    // Suggest only a single edit or a transposition. Never change a name automatically.
    private static bool Close(string left, string right)
    {
        if (Math.Abs(left.Length - right.Length) > 1)
        {
            return false;
        }

        if (left.Length > right.Length)
        {
            return Close(right, left);
        }

        var i = 0;
        while (i < left.Length && left[i] == right[i])
        {
            i++;
        }

        if (i == left.Length)
        {
            return true;
        }

        if (left.Length != right.Length)
        {
            return left[i..] == right[(i + 1)..];
        }

        var substitution = left[(i + 1)..] == right[(i + 1)..];
        var swapped = i + 1 < left.Length && left[i] == right[i + 1] && left[i + 1] == right[i];
        return substitution || (swapped && left[(i + 2)..] == right[(i + 2)..]);
    }
}
