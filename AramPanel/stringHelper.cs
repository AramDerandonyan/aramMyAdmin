using System;
using System.Text;

public static class StringHelper
{
    public static int CountChar(string input, char target)
    {
        int count = 0;
        for (int i = 0; i < input.Length; i++)
        {
            if (input[i] == target)
            {
                count++;
            }
        }
        return count;
    }
    public static string Trim(string input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return input;
        }

        int start = 0;
        while (start < input.Length && char.IsWhiteSpace(input[start]))
        {
            start++;
        }

        int end = input.Length - 1;
        while (end >= start && char.IsWhiteSpace(input[end]))
        {
            end--;
        }

        if (start > end)
        {
            return string.Empty;
        }

        return Substring(input, start, end - start + 1);
    }
    public static string ToLower(string input)
    {
        char[] chars = new char[input.Length];
        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];
            if (c >= 'A' && c <= 'Z')
            {
                chars[i] = (char)(c + 32);
            }
            else
            {
                chars[i] = c;
            }
        }
        return new string(chars);
    }
    public static string ToUpper(string input)
    {
        char[] chars = new char[input.Length];
        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];
            if (c >= 'a' && c <= 'z')
            {
                chars[i] = (char)(c - 32);
            }
            else
            {
                chars[i] = c;
            }
        }
        return new string(chars);
    }
    public static int Compare(string a, string b)
    {
        if (ReferenceEquals(a, b)) return 0;
        if (a is null) return -1;
        if (b is null) return 1;

        int len = Math.Min(a.Length, b.Length);
        for (int i = 0; i < len; i++)
        {
            char ca = a[i];
            char cb = b[i];
            char ua = char.ToUpperInvariant(ca);
            char ub = char.ToUpperInvariant(cb);
            if (ua != ub) return ua - ub;
        }

        return a.Length - b.Length;
    }
    public static bool IsNullOrEmpty(string s)
    {
        return s == null || s.Length == 0;
    }
    public static bool Equals(string a, string b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i])
            {
                return false;
            }
        }
        return true;
    }
    public static bool StartsWith(string input, string prefix)
    {
        if (input.Length < prefix.Length)
        {
            return false;
        }
        for (int i = 0; i < prefix.Length; i++)
        {
            if (input[i] != prefix[i])
            {
                return false;
            }
        }
        return true;
    }
    public static string CombineParts(string[] parts, int startIndex)
    {

        int totalLength = 0;
        int numPartsToCombine = parts.Length - startIndex;

        if (numPartsToCombine <= 0) return string.Empty;

        for (int i = startIndex; i < parts.Length; i++)
        {
            totalLength += parts[i].Length;
        }
        totalLength += numPartsToCombine > 0 ? numPartsToCombine - 1 : 0;

        char[] result = new char[totalLength];
        int currentPos = 0;

        for (int i = startIndex; i < parts.Length; i++)
        {
            string part = parts[i];
            for (int j = 0; j < part.Length; j++)
            {
                result[currentPos++] = part[j];
            }
            if (i < parts.Length - 1)
            {
                result[currentPos++] = ' ';
            }
        }

        return new string(result);
    }
    public static bool CheckSubstring(string source, int startIndex, string target)
    {
        if (startIndex + target.Length > source.Length)
        {
            return false;
        }

        for (int i = 0; i < target.Length; i++)
        {
            char sourceChar = source[startIndex + i];
            char targetChar = target[i];

            if (sourceChar >= 'A' && sourceChar <= 'Z') sourceChar = (char)(sourceChar + 32);
            if (targetChar >= 'A' && targetChar <= 'Z') targetChar = (char)(targetChar + 32);

            if (sourceChar != targetChar)
            {
                return false;
            }
        }
        return true;
    }
    public static string Substring(string input, int startIndex, int length)
    {
        if (startIndex < 0 || length < 0 || startIndex + length > input.Length)
        {
            if (startIndex < 0 || startIndex >= input.Length) return string.Empty;

            if (startIndex + length > input.Length)
            {
                length = input.Length - startIndex;
            }

            if (length <= 0) return string.Empty;
        }

        char[] result = new char[length];
        for (int i = 0; i < length; i++)
        {
            result[i] = input[startIndex + i];
        }
        return new string(result);
    }
    public static string[] Split(string input, char separator)
    {
        int parts = CountChar(input, separator);
        string[] result = new string[parts + 1];

        int start = 0;
        int partIndex = 0;
        for (int i = 0; i < input.Length; i++)
        {
            if (input[i] == separator)
            {
                int lenght = i - start;

                string part = Substring(input, start, lenght);
                result[partIndex] = part;
                partIndex++;
                start = i + 1;

            }
        }

        result[partIndex] = Substring(input, start, input.Length - start);

        return result;
    }
    public static int ParseInt(string input)
    {
        if (int.TryParse(input, out int result))
        {
            return result;
        }
        throw new ArgumentException($"Invalid integer value: {input}");
    }
    public static long ParseDate(string input)
    {
        string[] parts = StringHelper.Split(input, '.');

        if (parts.Length != 3)
        {
            parts = StringHelper.Split(input, '-');
        }

        if (parts.Length != 3)
        {
            throw new ArgumentException($"Invalid date format: {input}. Expected dd.MM.yyyy or yyyy-MM-dd");
        }

        int p1 = ParseInt(StringHelper.Trim(parts[0]));
        int p2 = ParseInt(StringHelper.Trim(parts[1]));
        int p3 = ParseInt(StringHelper.Trim(parts[2]));

        int day, month, year;

        if (p1 > 1000)
        {
            year = p1;
            month = p2;
            day = p3;
        }
        else
        {
            day = p1;
            month = p2;
            year = p3;
        }

        DateTime dt = new DateTime(year, month, day);
        return dt.Ticks;
    }
    public static string PadRight(string input, int totalWidth)
    {
        if (input.Length >= totalWidth)
        {
            return input;
        }

        int paddingNeeded = totalWidth - input.Length;
        char[] padding = new char[paddingNeeded];
        for (int i = 0; i < paddingNeeded; i++)
            padding[i] = ' ';

        char[] result = new char[totalWidth];

        for (int i = 0; i < input.Length; i++)
            result[i] = input[i];

        for (int i = 0; i < paddingNeeded; i++)
            result[input.Length + i] = padding[i];

        return new string(result);

    }
    public static int IndexOf(string input, char target, int startIndex = 0)
    {
        if (startIndex < 0 || startIndex >= input.Length)
        {
            return -1;
        }

        for (int i = startIndex; i < input.Length; i++)
        {
            if (input[i] == target)
            {
                return i;
            }
        }
        return -1;
    }

    public static string Join(string separator, List<string> inputs)
    {
        if (inputs.Count == 0) return "";

        int totalLength = 0;
        for (int i = 0; i < inputs.Count; i++)
        {
            totalLength += inputs[i].Length;
        }

        if (inputs.Count > 1)
        {
            totalLength += (inputs.Count - 1) * separator.Length;
        }

        char[] result = new char[totalLength];
        int currentPos = 0;

        for (int i = 0; i < inputs.Count; i++)
        {
            string input = inputs[i];
            for (int j = 0; j < input.Length; j++)
            {
                result[currentPos] = input[j];
                currentPos++;
            }
            if (i < inputs.Count - 1)
            {
                for (int k = 0; k < separator.Length; k++)
                {
                    result[currentPos] = separator[k];
                    currentPos++;
                }
            }
        }
        return new string(result);
    }

    public static string Join(string separator, string[] inputs)
    {
        if (inputs.Length == 0) return "";

        int totalLength = 0;
        for (int i = 0; i < inputs.Length; i++)
        {
            totalLength += inputs[i].Length;
        }

        if (inputs.Length > 1)
        {
            totalLength += (inputs.Length - 1) * separator.Length;
        }

        char[] result = new char[totalLength];
        int currentPos = 0;

        for (int i = 0; i < inputs.Length; i++)
        {
            string input = inputs[i];
            for (int j = 0; j < input.Length; j++)
            {
                result[currentPos] = input[j];
                currentPos++;
            }
            if (i < inputs.Length - 1)
            {
                for (int k = 0; k < separator.Length; k++)
                {
                    result[currentPos] = separator[k];
                    currentPos++;
                }
            }
        }
        return new string(result);
    }

    public static int IndexOf(string input, string pattern)
    {
        if (input == null || pattern == null) return -1;
        if (pattern.Length == 0) return 0;

        for (int i = 0; i <= input.Length - pattern.Length; i++)
        {
            bool match = true;
            for (int j = 0; j < pattern.Length; j++)
            {
                if (input[i + j] != pattern[j])
                {
                    match = false;
                    break;
                }
            }
            if (match) return i;
        }
        return -1;
    }
}