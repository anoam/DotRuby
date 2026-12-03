namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    // Configured Ruby 3.3.14 maps ruby_qsort to GNU qsort_r. For VALUE entries,
    // glibc 2.39's normal allocation path splits floor(n/2), left first, and
    // merges with ties taken from the left. Keep Ruby callbacks managed.
    private static void NativeMergeSort(RubyValue[] values, Func<RubyValue, RubyValue, int> compare, int? count = null)
    {
        var sortLength = count ?? values.Length;
        if (sortLength < 2) return;
        var scratch = new RubyValue[sortLength];
        Sort(0, sortLength);
        void Sort(int start, int length)
        {
            if (length < 2) return;
            var leftLength = length / 2;
            var middle = start + leftLength;
            var end = start + length;
            Sort(start, leftLength);
            Sort(middle, length - leftLength);
            var left = start;
            var right = middle;
            var output = start;
            while (left < middle && right < end)
                scratch[output++] = compare(values[left], values[right]) <= 0 ? values[left++] : values[right++];
            while (left < middle) scratch[output++] = values[left++];
            // The untouched right suffix is already at its destination. glibc
            // copies only the merged prefix, preserving callback exit phases.
            Array.Copy(scratch, start, values, start, output - start);
        }
    }
}
