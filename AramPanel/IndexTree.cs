using System;
using System.Collections.Generic;

public class IndexEntry
{
    public string Value;
    public long Offset;
}
public class TreeNode
{
    public string Value;
    public long FileOffset;
    public TreeNode Right;
    public TreeNode Left;

    public TreeNode(string value, long fileOffset)
    {
        Value = value;
        FileOffset = fileOffset;
    }
}

public class BinarySearchTree
{
    private TreeNode _root;
    private ColumnType _type;

    public BinarySearchTree(ColumnType type)
    {
        _type = type;
        _root = null;
    }

    public void Insert(string value, long offset)
    {
        if (_root == null)
        {
            _root = new TreeNode(value, offset);
        }
        else
        {
            InsertRecursive(_root, value, offset);
        }
    }

    private void InsertRecursive(TreeNode current, string newValue, long newOffset)
    {
        int comparison = CompareValues(newValue, current.Value);

        if (comparison < 0)
        {
            if (current.Left == null)
            {
                current.Left = new TreeNode(newValue, newOffset);
            }
            else
            {
                InsertRecursive(current.Left, newValue, newOffset);
            }
        }
        else
        {
            if (current.Right == null)
            {
                current.Right = new TreeNode(newValue, newOffset);
            }
            else
            {
                InsertRecursive(current.Right, newValue, newOffset);
            }
        }
    }

    public List<IndexEntry> GetSortedList()
    {
        List<IndexEntry> result = new List<IndexEntry> { };
        TraverseInOrder(_root, result);
        return result;
    }

    private void TraverseInOrder(TreeNode node, List<IndexEntry> list)
    {
        if (node == null) return;

        TraverseInOrder(node.Left, list);

        Console.WriteLine($"[TREE DEBUG] Adding to index: {node.Value}");

        list.Add(new IndexEntry { Value = node.Value, Offset = node.FileOffset });

        TraverseInOrder(node.Right, list);
    }

    private int CompareValues(string val1, string val2)
    {
        if (_type == ColumnType.INT || _type == ColumnType.DATE)
        {
            long v1 = long.Parse(val1);
            long v2 = long.Parse(val2);
            return v1.CompareTo(v2);
        }
        else
        {
            return string.Compare(val1, val2, StringComparison.OrdinalIgnoreCase);
        }
    }
}