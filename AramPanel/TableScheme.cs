using System.Collections.Generic;

public enum ColumnType { INT, STRING, DATE }

public class ColumnDefinition
{
    public string Name { get; set; }
    public ColumnType Type { get; set; }
    public int MaxStringLength { get; set; }
    public string DefaultValue { get; set; }
    public int ByteOffset { get; set; }
    public int FixedByteSize { get; set; }
}

public class TableMetadata
{
    public string TableName { get; set; }
    public List<ColumnDefinition> Columns { get; set; } = new List<ColumnDefinition>();
    public int RecordSize { get; set; }
    public int RecordCount { get; set; }
}