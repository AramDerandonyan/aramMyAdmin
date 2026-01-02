using System.Collections.Generic;

public static class ListHelper
{
    public static string[] ToStringArray(List<string> list)
    {
        string[] array = new string[list.Count];
        for (int i = 0; i < list.Count; i++)
        {
            array[i] = list[i];
        }
        return array;
    }

    public static int[] ToIntArray(List<int> list)
    {
        int[] array = new int[list.Count];
        for (int i = 0; i < list.Count; i++)
        {
            array[i] = list[i];
        }
        return array;
    }
}