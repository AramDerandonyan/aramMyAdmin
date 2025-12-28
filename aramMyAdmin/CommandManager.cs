using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices.Marshalling;

public class CommandManager
{
    private const string DB_ROOT = "DB";
    private const string SCHEMA_EXTENSION = "bin";
    private const string DATA_EXTENSION = "bin";
    private const string FREE_LIST_EXTENSION = "bin";
    private const int STATUS_BYTE_SIZE = 1;
    private const int INT_SIZE = 4;
    private const int DATE_SIZE = 8;

    public CommandManager()
    {
        Directory.CreateDirectory(DB_ROOT);
    }


    public void ExecuteCommand(string commandLine)
    {
        string trimmedCommand = StringHelper.Trim(commandLine);
        string upperCommand = StringHelper.ToUpper(trimmedCommand);

        if (StringHelper.StartsWith(upperCommand, "CREATE TABLE"))
        {
            var result = CommandParser.ParseCreateTable(trimmedCommand);

            TableMetadata metadata = CalculateSchema(result.TableName, result.ColumnDefinitions);
            SaveTableSchema(metadata);
        }
        else if (StringHelper.StartsWith(upperCommand, "DROP TABLE"))
        {
            var result = CommandParser.ParseDrop(trimmedCommand);
            HandleDrop(result);
        }
        else if (StringHelper.StartsWith(upperCommand, "TABLEINFO"))
        {
            HandleTableInfo(trimmedCommand);
        }
        else if (StringHelper.StartsWith(upperCommand, "INSERT INTO"))
        {
            var result = CommandParser.ParseInsert(trimmedCommand);
            HandleInsert(result);
        }
        else if (StringHelper.StartsWith(upperCommand, "GET ROW"))
        {
            var result = CommandParser.ParseGetRow(trimmedCommand);
            HandleGetRow(result);
        }
        else if (StringHelper.StartsWith(upperCommand, "DELETE FROM"))
        {
            var result = CommandParser.ParseDelete(trimmedCommand);
            HandleDelete(result);
        }
        else if (StringHelper.StartsWith(upperCommand, "SELECT"))
        {
            var result = CommandParser.ParseSelect(trimmedCommand);
            HandleSelect(result);
        }
        else if (StringHelper.StartsWith(upperCommand, "CREATE INDEX"))
        {
            var result = CommandParser.ParseCreateIndex(trimmedCommand);
            HandleCreateIndex(result);
        }
        else
        {
            Console.WriteLine("Unknown command.");
        }
    }

    private long FindOffsetByIndex(TableMetadata metadata, string columnName, string targetValue)
    {
        string indexPath = Path.Combine(DB_ROOT, metadata.TableName, $"{columnName}.idx");
        if (!File.Exists(indexPath)) return -1;

        ColumnDefinition column = null;
        foreach (var c in metadata.Columns)
        {
            if (StringHelper.Equals(StringHelper.ToLower(c.Name), StringHelper.ToLower(columnName)))
            {
                column = c; break;
            }
        }
        if (column == null) return -1;

        int valueSize = 0;
        if (column.Type == ColumnType.INT) valueSize = 4;
        else if (column.Type == ColumnType.DATE) valueSize = 8;
        else valueSize = column.MaxStringLength;

        int entrySize = valueSize + 8;

        using (var fs = new FileStream(indexPath, FileMode.Open, FileAccess.Read))
        {
            long left = 0;
            long right = (fs.Length / entrySize) - 1;

            while (left <= right)
            {
                long mid = (left + right) / 2;
                fs.Seek(mid * entrySize, SeekOrigin.Begin);

                long foundOffset = -1;
                int compareResult = 0;

                if (column.Type == ColumnType.INT)
                {
                    byte[] b = new byte[4];
                    fs.Read(b, 0, 4);
                    int val = BitConverter.ToInt32(b, 0);
                    int target = StringHelper.ParseInt(targetValue);
                    if (val < target) compareResult = -1;
                    else if (val > target) compareResult = 1;
                }
                else if (column.Type == ColumnType.DATE)
                {
                    byte[] b = new byte[8];
                    fs.Read(b, 0, 8);
                    long val = BitConverter.ToInt64(b, 0);
                    long target = StringHelper.ParseDate(targetValue);
                    if (val < target) compareResult = -1;
                    else if (val > target) compareResult = 1;
                }
                else
                {
                    byte[] b = new byte[column.MaxStringLength];
                    fs.Read(b, 0, b.Length);
                    string val = System.Text.Encoding.UTF8.GetString(b);
                    int nullIdx = StringHelper.IndexOf(val, '\0');
                    if (nullIdx != -1) val = StringHelper.Substring(val, 0, nullIdx);

                    compareResult = string.Compare(val, targetValue, StringComparison.OrdinalIgnoreCase);
                }

                byte[] offBytes = new byte[8];
                fs.Read(offBytes, 0, 8);
                foundOffset = BitConverter.ToInt64(offBytes, 0);

                if (compareResult == 0)
                {
                    return foundOffset;
                }
                else if (compareResult < 0)
                {
                    left = mid + 1;
                }
                else
                {
                    right = mid - 1;
                }
            }
        }
        return -2;
    }

    public void HandleTableInfo(string input)
    {
        string[] parts = StringHelper.Split(input, ' ');

        string tableName = parts[1];

        TableMetadata metadata = LoadTableSchema(tableName);

        Console.WriteLine($"--- Table information for {metadata.TableName} ---");
        Console.WriteLine($"Total Records: {metadata.RecordCount}");
        Console.WriteLine($"Total Size: {metadata.RecordSize} bytes");

        long dataFileSize = metadata.RecordCount * metadata.RecordSize;
        Console.WriteLine($"Data File Size: {dataFileSize} bytes");
        Console.WriteLine("\nColumns:");
        Console.WriteLine("-----------------------------------------------------");

        const int colWidthName = 20;
        const int colWidthType = 10;
        const int colWidthSize = 10;

        Console.Write(StringHelper.PadRight("Name", colWidthName));
        Console.Write(StringHelper.PadRight("Type", colWidthType));
        Console.Write(StringHelper.PadRight("Size", colWidthSize));
        Console.WriteLine("Default Value");

        foreach (var col in metadata.Columns)
        {
            string colType = col.Type.ToString();
            string size = "";

            if (col.Type == ColumnType.STRING)
            {
                size = col.MaxStringLength.ToString();
            }
            else
            {
                size = col.FixedByteSize.ToString();
            }

            Console.Write(StringHelper.PadRight(col.Name, colWidthName));
            Console.Write(StringHelper.PadRight(colType, colWidthType));
            Console.Write(StringHelper.PadRight(size, colWidthSize));
            Console.WriteLine(col.DefaultValue ?? "NULL");
        }
        Console.WriteLine("-----------------------------------------------------");
    }


    public TableMetadata LoadTableSchema(string tableName)
    {
        string tableDir = Path.Combine(DB_ROOT, tableName);
        string schemaPath = Path.Combine(tableDir, $"schema.{SCHEMA_EXTENSION}");

        if (!File.Exists(schemaPath))
        {
            throw new Exception($"Table '{tableName}' does not exist.");
        }

        using (var fs = new FileStream(schemaPath, FileMode.Open, FileAccess.Read))
        using (var reader = new BinaryReader(fs))
        {
            var metadata = new TableMetadata();

            metadata.TableName = reader.ReadString();
            metadata.RecordSize = reader.ReadInt32();
            metadata.RecordCount = reader.ReadInt32();

            int columnCount = reader.ReadInt32();

            for (int i = 0; i < columnCount; i++)
            {
                var col = new ColumnDefinition();
                col.Name = reader.ReadString();
                col.Type = (ColumnType)reader.ReadInt32();
                col.MaxStringLength = reader.ReadInt32();
                col.DefaultValue = reader.ReadString();
                col.ByteOffset = reader.ReadInt32();
                col.FixedByteSize = reader.ReadInt32();

                metadata.Columns.Add(col);
            }

            return metadata;
        }
    }

    private class IndexEntry
    {
        public string Value;
        public long Offset;
        public ColumnType Type;
    }

    private void HandleCreateIndex(CommandParser.CreateIndexResult result)
    {
        TableMetadata metadata = LoadTableSchema(result.TableName);

        ColumnDefinition targetCol = null;
        foreach (var c in metadata.Columns)
        {
            if (StringHelper.Equals(StringHelper.ToLower(c.Name), StringHelper.ToLower(result.ColumnName)))
            {
                targetCol = c;
                break;
            }
        }
        if (targetCol == null)
            throw new Exception("Column not found.");

        List<IndexEntry> entries = new List<IndexEntry>();
        string dataPath = Path.Combine(DB_ROOT, metadata.TableName, $"data.{DATA_EXTENSION}");

        using (var fs = new FileStream(dataPath, FileMode.Open, FileAccess.Read))
        {
            byte[] buffer = new byte[metadata.RecordSize];
            long currentOffset = 0;
            while (fs.Read(buffer, 0, buffer.Length) == buffer.Length)
            {
                if (buffer[0] == 0) { currentOffset += metadata.RecordSize; continue; }

                string valStr = "";
                if (targetCol.Type == ColumnType.INT)
                    valStr = BitConverter.ToInt32(buffer, targetCol.ByteOffset).ToString();
                else if (targetCol.Type == ColumnType.DATE)
                    valStr = BitConverter.ToInt64(buffer, targetCol.ByteOffset).ToString();
                else
                {
                    valStr = System.Text.Encoding.UTF8.GetString(buffer, targetCol.ByteOffset, targetCol.MaxStringLength);
                    int nullIdx = StringHelper.IndexOf(valStr, '\0');
                    if (nullIdx != -1) valStr = StringHelper.Substring(valStr, 0, nullIdx);
                }

                entries.Add(new IndexEntry { Value = valStr, Offset = currentOffset, Type = targetCol.Type });
                currentOffset += metadata.RecordSize;
            }
        }

        for (int i = 0; i < entries.Count - 1; i++)
        {
            for (int j = 0; j < entries.Count - i - 1; j++)
            {
                bool swap = false;
                IndexEntry a = entries[j];
                IndexEntry b = entries[j + 1];

                if (targetCol.Type == ColumnType.INT || targetCol.Type == ColumnType.DATE)
                {
                    if (long.Parse(a.Value) > long.Parse(b.Value)) swap = true;
                }
                else
                {
                    if (string.Compare(a.Value, b.Value) > 0) swap = true;
                }

                if (swap)
                {
                    var temp = entries[j];
                    entries[j] = entries[j + 1];
                    entries[j + 1] = temp;
                }
            }
        }

        string idxPath = Path.Combine(DB_ROOT, metadata.TableName, $"{result.ColumnName}.idx");
        using (var fs = new FileStream(idxPath, FileMode.Create, FileAccess.Write))
        using (var w = new BinaryWriter(fs))
        {
            foreach (var e in entries)
            {
                if (targetCol.Type == ColumnType.INT) w.Write(int.Parse(e.Value));
                else if (targetCol.Type == ColumnType.DATE) w.Write(long.Parse(e.Value));
                else
                {
                    byte[] sBytes = new byte[targetCol.MaxStringLength];
                    byte[] raw = System.Text.Encoding.UTF8.GetBytes(e.Value);
                    Array.Copy(raw, sBytes, Math.Min(raw.Length, sBytes.Length));
                    w.Write(sBytes);
                }
                w.Write(e.Offset); 
            }
        }
        Console.WriteLine($"Index created successfully.");
    }

    private bool EvaluateRecursively(byte[] recordBuffer, TableMetadata metadata, string expression)
    {
        string expr = StringHelper.Trim(expression);
        if (string.IsNullOrEmpty(expr)) return true;

        int orIndex = FindSplitIndex(expr, " OR ");
        if (orIndex != -1)
        {
            string left = StringHelper.Substring(expr, 0, orIndex);
            string right = StringHelper.Substring(expr, orIndex + 4, expr.Length - (orIndex + 4));
            return EvaluateRecursively(recordBuffer, metadata, left) || EvaluateRecursively(recordBuffer, metadata, right);
        }

        int andIndex = FindSplitIndex(expr, " AND ");
        if (andIndex != -1)
        {
            string left = StringHelper.Substring(expr, 0, andIndex);
            string right = StringHelper.Substring(expr, andIndex + 5, expr.Length - (andIndex + 5));
            return EvaluateRecursively(recordBuffer, metadata, left) && EvaluateRecursively(recordBuffer, metadata, right);
        }

        if (StringHelper.StartsWith(StringHelper.ToUpper(expr), "NOT "))
        {
            string inner = StringHelper.Substring(expr, 4, expr.Length - 4);
            return !EvaluateRecursively(recordBuffer, metadata, inner);
        }

        if (expr.Length >= 2 && expr[0] == '(' && expr[expr.Length - 1] == ')')
        {
            string inner = StringHelper.Substring(expr, 1, expr.Length - 2);
            return EvaluateRecursively(recordBuffer, metadata, inner);
        }

        return EvaluateSimpleComparison(recordBuffer, metadata, expr);
    }

    private int FindSplitIndex(string expr, string separator)
    {
        string upper = StringHelper.ToUpper(expr);
        string upperSep = StringHelper.ToUpper(separator);
        int depth = 0;

        for (int i = 0; i <= expr.Length - separator.Length; i++)
        {
            if (expr[i] == '(') depth++;
            else if (expr[i] == ')') depth--;
            else if (depth == 0)
            {
                if (StringHelper.CheckSubstring(upper, i, upperSep)) return i;
            }
        }
        return -1;
    }

    private bool EvaluateSimpleComparison(byte[] recordBuffer, TableMetadata metadata, string condition)
    {
        string[] ops = new string[] { "<>", ">=", "<=", "=", ">", "<" };
        string op = "";
        int opIndex = -1;

        foreach (string o in ops)
        {
            for (int i = 0; i < condition.Length; i++)
            {
                if (StringHelper.CheckSubstring(condition, i, o))
                {
                    op = o;
                    opIndex = i;
                    break;
                }
            }
            if (opIndex != -1) break;
        }

        if (opIndex == -1) return false;

        string colName = StringHelper.Trim(StringHelper.Substring(condition, 0, opIndex));
        string valStr = StringHelper.Trim(StringHelper.Substring(condition, opIndex + op.Length, condition.Length - (opIndex + op.Length)));

        if (valStr.Length >= 2 && valStr[0] == '\'' && valStr[valStr.Length - 1] == '\'')
            valStr = StringHelper.Substring(valStr, 1, valStr.Length - 2);

        ColumnDefinition col = null;
        foreach (var c in metadata.Columns)
        {
            if (StringHelper.Equals(StringHelper.ToLower(c.Name), StringHelper.ToLower(colName)))
            {
                col = c;
                break;
            }
        }
        if (col == null) return false;

        if (col.Type == ColumnType.INT)
        {
            int actual = BitConverter.ToInt32(recordBuffer, col.ByteOffset);
            int target = StringHelper.ParseInt(valStr);
            if (op == "=") return actual == target;
            if (op == "<>") return actual != target;
            if (op == ">") return actual > target;
            if (op == "<") return actual < target;
            if (op == ">=") return actual >= target;
            if (op == "<=") return actual <= target;
        }
        else if (col.Type == ColumnType.DATE)
        {
            long actual = BitConverter.ToInt64(recordBuffer, col.ByteOffset);
            long target = StringHelper.ParseDate(valStr);
            if (op == "=") return actual == target;
            if (op == "<>") return actual != target;
            if (op == ">") return actual > target;
            if (op == "<") return actual < target;
            if (op == ">=") return actual >= target;
            if (op == "<=") return actual <= target;
        }
        else if (col.Type == ColumnType.STRING)
        {
            string actual = System.Text.Encoding.UTF8.GetString(recordBuffer, col.ByteOffset, col.MaxStringLength);
            int nullIdx = StringHelper.IndexOf(actual, '\0');
            if (nullIdx != -1) actual = StringHelper.Substring(actual, 0, nullIdx);

            int compare = string.Compare(actual, valStr, StringComparison.OrdinalIgnoreCase);
            if (op == "=") return compare == 0;
            if (op == "<>") return compare != 0;
            if (op == ">") return compare > 0;
            if (op == "<") return compare < 0;
        }

        return false;
    }

    private void HandleDrop(CommandParser.DropResult result)
    {
        string tableDir = Path.Combine(DB_ROOT, result.TableName);

        if (Directory.Exists(tableDir))
        {
            Directory.Delete(tableDir, true);
            Console.WriteLine($"Table '{result.TableName}' dropped successfully.");
        }
        else
        {
            Console.WriteLine($"Error: Table '{result.TableName}' does not exist.");
        }
    }

    private void HandleDelete(CommandParser.DeleteResult result)
    {
        TableMetadata metadata = LoadTableSchema(result.TableName);
        string dataPath = Path.Combine(DB_ROOT, metadata.TableName, $"data.{DATA_EXTENSION}");
        string freeListPath = Path.Combine(DB_ROOT, metadata.TableName, $"free_list.{FREE_LIST_EXTENSION}");

        using (var fsData = new FileStream(dataPath, FileMode.Open, FileAccess.ReadWrite))
        using (var fsFree = new FileStream(freeListPath, FileMode.Append, FileAccess.Write))
        using (var freeWriter = new BinaryWriter(fsFree))
        {
            if (!result.IsWhereDelete)
            {
                foreach (int rowIndex in result.RowIndices)
                {
                    if (rowIndex < 1 || rowIndex > metadata.RecordCount) continue;

                    long offset = (long)(rowIndex - 1) * metadata.RecordSize;

                    fsData.Seek(offset, SeekOrigin.Begin);
                    int status = fsData.ReadByte();
                    if (status == 0) continue;

                    fsData.Seek(offset, SeekOrigin.Begin);
                    fsData.WriteByte(0);

                    freeWriter.Write(offset);

                    Console.WriteLine($"Row {rowIndex} deleted.");
                }
            }
            else
            {
                byte[] buffer = new byte[metadata.RecordSize];
                long currentOffset = 0;
                int deletedCount = 0;

                while (fsData.Read(buffer, 0, buffer.Length) == buffer.Length)
                {
                    if (buffer[0] != 0)
                    {
                        if (EvaluateRecursively(buffer, metadata, result.WhereClause))
                        {
                            long writePos = currentOffset;
                            long currentPos = fsData.Position;

                            fsData.Seek(writePos, SeekOrigin.Begin);
                            fsData.WriteByte(0);

                            freeWriter.Write(writePos);

                            fsData.Seek(currentPos, SeekOrigin.Begin);
                            deletedCount++;
                        }
                    }
                    currentOffset += metadata.RecordSize;
                }
                Console.WriteLine($"Deleted {deletedCount} records matching condition.");
            }
        }
    }

    private void HandleSelect(CommandParser.SelectResult result)
    {
        TableMetadata metadata = LoadTableSchema(result.TableName);
        string dataPath = Path.Combine(DB_ROOT, metadata.TableName, $"data.{DATA_EXTENSION}");

        if (!File.Exists(dataPath)) { Console.WriteLine("Table empty."); return; }

        List<ColumnDefinition> displayCols = new List<ColumnDefinition>();
        if (result.SelectAll)
        {
            displayCols = metadata.Columns;
        }
        else
        {
            foreach (string reqName in result.SelectedColumns)
            {
                bool found = false;
                foreach (var c in metadata.Columns)
                {
                    if (StringHelper.Equals(StringHelper.ToLower(c.Name), StringHelper.ToLower(reqName)))
                    {
                        displayCols.Add(c);
                        found = true;
                        break;
                    }
                }
                if (!found) throw new Exception($"Column '{reqName}' not found.");
            }
        }

        long specificOffset = -1;
        bool indexLookupAttempted = false;

        if (!string.IsNullOrEmpty(result.WhereClause) &&
            StringHelper.IndexOf(result.WhereClause, " AND ") == -1 &&
            StringHelper.IndexOf(result.WhereClause, " OR ") == -1)
        {
            int eqIndex = StringHelper.IndexOf(result.WhereClause, '=');
            if (eqIndex != -1)
            {
                string colName = StringHelper.Trim(StringHelper.Substring(result.WhereClause, 0, eqIndex));
                string val = StringHelper.Trim(StringHelper.Substring(result.WhereClause, eqIndex + 1, result.WhereClause.Length - (eqIndex + 1)));

                if (val.Length >= 2 && val[0] == '\'' && val[val.Length - 1] == '\'')
                    val = StringHelper.Substring(val, 1, val.Length - 2);

                long found = FindOffsetByIndex(metadata, colName, val);

                if (found >= 0)
                {
                    specificOffset = found;
                    indexLookupAttempted = true;
                    Console.WriteLine($"[DEBUG] Optimized: Used Index on '{colName}'");
                }
                else if (found == -2)
                {
                    Console.WriteLine("--------------------------------------------------");
                    foreach (var c in displayCols) Console.Write(StringHelper.PadRight(c.Name, 20));
                    Console.WriteLine("\n--------------------------------------------------");
                    Console.WriteLine("Total rows: 0 (Index Lookup)");
                    return;
                }
            }
        }

        List<string[]> results = new List<string[]>();

        using (var fs = new FileStream(dataPath, FileMode.Open, FileAccess.Read))
        {
            byte[] buffer = new byte[metadata.RecordSize];

            if (specificOffset != -1)
            {
                fs.Seek(specificOffset, SeekOrigin.Begin);
                if (fs.Read(buffer, 0, buffer.Length) == buffer.Length)
                {
                    if (buffer[0] != 0 && EvaluateRecursively(buffer, metadata, result.WhereClause))
                    {
                        string[] rowData = ExtractRowData(buffer, displayCols);
                        results.Add(rowData);
                    }
                }
            }
            else
            {
                while (fs.Read(buffer, 0, buffer.Length) == buffer.Length)
                {
                    if (buffer[0] == 0) continue;

                    if (!EvaluateRecursively(buffer, metadata, result.WhereClause)) continue;

                    string[] rowData = ExtractRowData(buffer, displayCols);
                    results.Add(rowData);
                }
            }
        }

        if (result.IsDistinct)
        {
            List<string[]> unique = new List<string[]>();
            foreach (var row in results)
            {
                bool exists = false;
                foreach (var u in unique)
                {
                    bool match = true;
                    for (int k = 0; k < row.Length; k++) if (row[k] != u[k]) { match = false; break; }
                    if (match) { exists = true; break; }
                }
                if (!exists) unique.Add(row);
            }
            results = unique;
        }

        if (!string.IsNullOrEmpty(result.OrderByColumn))
        {
            int sortIndex = -1;
            for (int i = 0; i < displayCols.Count; i++)
            {
                if (StringHelper.Equals(StringHelper.ToLower(displayCols[i].Name), StringHelper.ToLower(result.OrderByColumn)))
                {
                    sortIndex = i;
                    break;
                }
            }

            if (sortIndex != -1)
            {
                bool isInt = displayCols[sortIndex].Type == ColumnType.INT;
                for (int i = 0; i < results.Count - 1; i++)
                {
                    for (int j = 0; j < results.Count - i - 1; j++)
                    {
                        bool swap = false;
                        string valA = results[j][sortIndex];
                        string valB = results[j + 1][sortIndex];

                        if (isInt)
                        {
                            if (StringHelper.ParseInt(valA) > StringHelper.ParseInt(valB)) swap = true;
                        }
                        else
                        {
                            if (string.Compare(valA, valB) > 0) swap = true;
                        }

                        if (swap)
                        {
                            var temp = results[j];
                            results[j] = results[j + 1];
                            results[j + 1] = temp;
                        }
                    }
                }
            }
        }

        Console.WriteLine("--------------------------------------------------");
        foreach (var c in displayCols) Console.Write(StringHelper.PadRight(c.Name, 20));
        Console.WriteLine("\n--------------------------------------------------");

        foreach (var row in results)
        {
            foreach (string s in row) Console.Write(StringHelper.PadRight(s, 20));
            Console.WriteLine();
        }
        Console.WriteLine($"Total rows: {results.Count}");
    }

    private string[] ExtractRowData(byte[] buffer, List<ColumnDefinition> displayCols)
    {
        string[] rowData = new string[displayCols.Count];
        for (int i = 0; i < displayCols.Count; i++)
        {
            ColumnDefinition col = displayCols[i];
            if (col.Type == ColumnType.INT)
                rowData[i] = BitConverter.ToInt32(buffer, col.ByteOffset).ToString();
            else if (col.Type == ColumnType.DATE)
                rowData[i] = new DateTime(BitConverter.ToInt64(buffer, col.ByteOffset)).ToString("dd.MM.yyyy");
            else
            {
                string s = System.Text.Encoding.UTF8.GetString(buffer, col.ByteOffset, col.MaxStringLength);
                int nullIdx = StringHelper.IndexOf(s, '\0');
                rowData[i] = (nullIdx != -1) ? StringHelper.Substring(s, 0, nullIdx) : s;
            }
        }
        return rowData;
    }

    private void HandleInsert(CommandParser.InsertResult result)
    {
        TableMetadata metadata = LoadTableSchema(result.TableName);

        byte[] recordBuffer = new byte[metadata.RecordSize];

        recordBuffer[0] = 1;

        foreach (var col in metadata.Columns)
        {
            string valueToInsert = null;

            int index = -1;
            for (int i = 0; i < result.Columns.Length; i++)
            {
                if (StringHelper.Equals(StringHelper.ToLower(result.Columns[i]), StringHelper.ToLower(col.Name)))
                {
                    index = i;
                    break;
                }
            }
            if (index != -1)
            {
                valueToInsert = result.Values[index];
            }
            else
            {
                if (!string.IsNullOrEmpty(col.DefaultValue))
                    valueToInsert = col.DefaultValue;
                else
                    throw new Exception($"Field '{col.Name}' is missing and has no default value.");
            }

            byte[] fieldBytes = null;

            if (col.Type == ColumnType.INT)
            {
                int val = StringHelper.ParseInt(valueToInsert);
                fieldBytes = BitConverter.GetBytes(val);
            }
            else if (col.Type == ColumnType.DATE)
            {
                long val = StringHelper.ParseDate(valueToInsert);
                fieldBytes = BitConverter.GetBytes(val);
            }
            else if (col.Type == ColumnType.STRING)
            {
                byte[] rawString = System.Text.Encoding.UTF8.GetBytes(valueToInsert);
                fieldBytes = new byte[col.MaxStringLength];

                int len = rawString.Length > col.MaxStringLength ? col.MaxStringLength : rawString.Length;
                Array.Copy(rawString, 0, fieldBytes, 0, len);
            }
            Array.Copy(fieldBytes, 0, recordBuffer, col.ByteOffset, fieldBytes.Length);
        }
        string dataPath = Path.Combine(DB_ROOT, metadata.TableName, $"data.{DATA_EXTENSION}");
        string freeListPath = Path.Combine(DB_ROOT, metadata.TableName, $"free_list.{FREE_LIST_EXTENSION}");

        long targetOffset = -1;

        if (File.Exists(freeListPath))
        {
            using (var fsFree = new FileStream(freeListPath, FileMode.Open, FileAccess.ReadWrite))
            {
                if (fsFree.Length >= 8)
                {
                    fsFree.Seek(-8, SeekOrigin.End);
                    byte[] offsetBytes = new byte[8];
                    fsFree.Read(offsetBytes, 0, 8);
                    targetOffset = BitConverter.ToInt64(offsetBytes, 0);

                    fsFree.SetLength(fsFree.Length - 8);
                }
            }
        }

        using (var fs = new FileStream(dataPath, FileMode.Open, FileAccess.Write))
        {
            if (targetOffset != -1)
            {
                fs.Seek(targetOffset, SeekOrigin.Begin);
            }
            else
            {
                fs.Seek(0, SeekOrigin.End);
            }
            fs.Write(recordBuffer, 0, recordBuffer.Length);
        }

        if (targetOffset == -1)
        {
            metadata.RecordCount++;
            UpdateMetadataRecordCount(metadata);
        }

        Console.WriteLine($"Inserted record into table '{metadata.TableName}'" + (targetOffset != -1 ? " (reused deleted space)." : "."));
    }
    private void UpdateMetadataRecordCount(TableMetadata metadata)
    {
        string schemaPath = Path.Combine(DB_ROOT, metadata.TableName, $"schema.{SCHEMA_EXTENSION}");

        using (var fs = new FileStream(schemaPath, FileMode.Create, FileAccess.Write))
        using (var writer = new BinaryWriter(fs))
        {
            writer.Write(metadata.TableName);
            writer.Write(metadata.RecordSize);
            writer.Write(metadata.RecordCount);
            writer.Write(metadata.Columns.Count);

            foreach (var col in metadata.Columns)
            {
                writer.Write(col.Name);
                writer.Write((int)col.Type);
                writer.Write(col.MaxStringLength);
                writer.Write(col.DefaultValue ?? string.Empty);
                writer.Write(col.ByteOffset);
                writer.Write(col.FixedByteSize);
            }
        }
    }

    private void HandleGetRow(CommandParser.GetRowResult result)
    {
        TableMetadata metadata = LoadTableSchema(result.TableName);
        string dataPath = Path.Combine(DB_ROOT, metadata.TableName, $"data.{DATA_EXTENSION}");

        if (!File.Exists(dataPath)) throw new Exception("Data file missing.");

        foreach (var col in metadata.Columns)
        {
            Console.Write(StringHelper.PadRight(col.Name, 20));
        }
        Console.WriteLine();
        Console.WriteLine(StringHelper.PadRight("", metadata.Columns.Count * 20));

        using (var fs = new FileStream(dataPath, FileMode.Open, FileAccess.Read))
        using (var reader = new BinaryReader(fs))
        {
            foreach (int rowIndex in result.RowIndices)
            {
                if (rowIndex < 1 || rowIndex > metadata.RecordCount)
                {
                    Console.WriteLine($"(Row {rowIndex} out of bounds)");
                    continue;
                }

                long offset = (long)(rowIndex - 1) * metadata.RecordSize;
                fs.Seek(offset, SeekOrigin.Begin);

                byte[] recordBuffer = reader.ReadBytes(metadata.RecordSize);

                if (recordBuffer[0] == 0)
                {
                    Console.WriteLine($"(Row {rowIndex} is deleted)");
                    continue;
                }

                foreach (var col in metadata.Columns)
                {
                    string valueStr = "";

                    if (col.Type == ColumnType.INT)
                    {
                        valueStr = BitConverter.ToInt32(recordBuffer, col.ByteOffset).ToString();
                    }
                    else if (col.Type == ColumnType.DATE)
                    {
                        long ticks = BitConverter.ToInt64(recordBuffer, col.ByteOffset);
                        DateTime dt = new DateTime(ticks);
                        valueStr = dt.ToString("dd.MM.yyyy");
                    }
                    else if (col.Type == ColumnType.STRING)
                    {
                        valueStr = System.Text.Encoding.UTF8.GetString(recordBuffer, col.ByteOffset, col.MaxStringLength);

                        int nullIndex = StringHelper.IndexOf(valueStr, '\0');
                        if (nullIndex != -1) valueStr = StringHelper.Substring(valueStr, 0, nullIndex);
                    }

                    Console.Write(StringHelper.PadRight(valueStr, 20));
                }
                Console.WriteLine();
            }
        }
    }

    private TableMetadata CalculateSchema(string tableName, List<ColumnDefinition> inputColumns)
    {
        var metadata = new TableMetadata { TableName = tableName };
        int currentOffset = STATUS_BYTE_SIZE;

        foreach (var col in inputColumns)
        {
            col.ByteOffset = currentOffset;

            switch (col.Type)
            {
                case ColumnType.INT:
                    col.FixedByteSize = INT_SIZE;
                    break;
                case ColumnType.DATE:
                    col.FixedByteSize = DATE_SIZE;
                    break;
                case ColumnType.STRING:
                    if (col.MaxStringLength <= 0)
                        throw new Exception($"String column '{col.Name}' must have a positive maximum length.");
                    col.FixedByteSize = col.MaxStringLength;
                    break;
                default:
                    throw new Exception($"Unsupported data type for column: {col.Type}");
            }
            currentOffset += col.FixedByteSize;
            metadata.Columns.Add(col);
        }
        metadata.RecordSize = currentOffset;
        metadata.RecordCount = 0;

        return metadata;
    }
    private void SaveTableSchema(TableMetadata metadata)
    {
        string tableDir = Path.Combine(DB_ROOT, metadata.TableName);

        if (Directory.Exists(tableDir))
        {
            throw new Exception($"Table '{metadata.TableName}' already exists.");
        }
        Directory.CreateDirectory(tableDir);

        string schemaPath = Path.Combine(tableDir, $"schema.{SCHEMA_EXTENSION}");

        using (var fs = new FileStream(schemaPath, FileMode.Create, FileAccess.Write))
        using (var writer = new BinaryWriter(fs))
        {
            writer.Write(metadata.TableName);
            writer.Write(metadata.RecordSize);
            writer.Write(metadata.RecordCount);

            writer.Write(metadata.Columns.Count);

            foreach (var col in metadata.Columns)
            {
                writer.Write(col.Name);
                writer.Write((int)col.Type);
                writer.Write(col.MaxStringLength);
                writer.Write(col.DefaultValue ?? string.Empty);
                writer.Write(col.ByteOffset);
                writer.Write(col.FixedByteSize);
            }
        }

        Path.Combine(tableDir, $"data.{DATA_EXTENSION}").CreateFileIfNotExist();
        Path.Combine(tableDir, $"free_list.{FREE_LIST_EXTENSION}").CreateFileIfNotExist();

        Console.WriteLine($"Successfully created table '{metadata.TableName}'. Schema saved to schema.{SCHEMA_EXTENSION}.");
    }
}

public static class FileExtensions
{
    public static void CreateFileIfNotExist(this string path)
    {
        if (!File.Exists(path))
        {
            File.Create(path).Dispose();
        }
    }
}
