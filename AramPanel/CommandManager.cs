using System;
using System.Collections.Generic;
using System.IO;

public class SelectResponse
{
    public List<string> ColumnNames { get; set; } = new List<string>();
    public List<string[]> Rows { get; set; } = new List<string[]>();
    public string Message { get; set; }
}

public class CommandManager
{
    private const string DB_ROOT = "DB";
    private const string SCHEMA_EXTENSION = "bin";
    private const string DATA_EXTENSION = "bin";
    private const string FREE_LIST_EXTENSION = "bin";
    private const int STATUS_BYTE_SIZE = 1;
    private const int INT_SIZE = 4;
    private const int DATE_SIZE = 8;
    private const int CHECKSUM_SIZE = 4;

    public CommandManager()
    {
        if (!Directory.Exists(DB_ROOT)) Directory.CreateDirectory(DB_ROOT);
    }

    public List<string> GetTableNames()
    {
        List<string> tables = new List<string>();
        if (Directory.Exists(DB_ROOT))
        {
            string[] dirs = Directory.GetDirectories(DB_ROOT);
            foreach (var dir in dirs) tables.Add(new DirectoryInfo(dir).Name);
        }
        return tables;
    }

    public void HandleCreateTable(CommandParser.CreateTableResult result)
    {
        TableMetadata metadata = CalculateSchema(result.TableName, result.ColumnDefinitions);
        SaveTableSchema(metadata);
        Console.WriteLine($"Table '{result.TableName}' created successfully.");
    }

    public void HandleDrop(CommandParser.DropResult result)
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

    public void HandleTableInfo(CommandParser.TableInfoResult result)
    {
        TableMetadata metadata = LoadTableSchema(result.TableName);
        Console.WriteLine($"--- Table information for {metadata.TableName} ---");
        Console.WriteLine($"Total Records: {metadata.RecordCount}");
        Console.WriteLine($"Total Row Size: {metadata.RecordSize} bytes (includes {CHECKSUM_SIZE} bytes checksum)");

        long dataFileSize = (long)metadata.RecordCount * metadata.RecordSize;
        Console.WriteLine($"Data File Size: {dataFileSize} bytes");
        Console.WriteLine("\nColumns:");
        Console.WriteLine("-----------------------------------------------------");

        Console.Write(StringHelper.PadRight("Name", 20));
        Console.Write(StringHelper.PadRight("Type", 10));
        Console.Write(StringHelper.PadRight("Size", 10));
        Console.WriteLine("Default Value");

        foreach (var col in metadata.Columns)
        {
            string colType = col.Type.ToString();
            string size = (col.Type == ColumnType.STRING) ? col.MaxStringLength.ToString() : col.FixedByteSize.ToString();
            Console.Write(StringHelper.PadRight(col.Name, 20));
            Console.Write(StringHelper.PadRight(colType, 10));
            Console.Write(StringHelper.PadRight(size, 10));
            Console.WriteLine(col.DefaultValue ?? "NULL");
        }
        Console.WriteLine("-----------------------------------------------------");
    }

    public void HandleTableInfo(string commandLine)
    {
        string[] parts = StringHelper.Split(commandLine, ' ');
        if (parts.Length < 2) { Console.WriteLine("Usage: TABLEINFO [Name]"); return; }
        HandleTableInfo(new CommandParser.TableInfoResult { TableName = parts[1] });
    }

    public void HandleCheckIntegrity(string commandLine)
    {
        string[] parts = StringHelper.Split(commandLine, ' ');
        if (parts.Length < 2) { Console.WriteLine("Usage: CHECKDB [TableName]"); return; }
        string tableName = StringHelper.Trim(parts[1]);

        try
        {
            TableMetadata metadata = LoadTableSchema(tableName);
            string dataPath = Path.Combine(DB_ROOT, metadata.TableName, $"data.{DATA_EXTENSION}");

            if (!File.Exists(dataPath)) { Console.WriteLine("Table data not found."); return; }

            using (var fs = new FileStream(dataPath, FileMode.Open, FileAccess.Read))
            {
                byte[] buffer = new byte[metadata.RecordSize];
                int corruptedRows = 0;
                int validRows = 0;
                int rowIndex = 0;

                while (fs.Read(buffer, 0, buffer.Length) == buffer.Length)
                {
                    rowIndex++;
                    if (buffer[0] == 0) continue;

                    int storedChecksum = BitConverter.ToInt32(buffer, metadata.RecordSize - CHECKSUM_SIZE);

                    int calculatedChecksum = CalculateChecksum(buffer, metadata.RecordSize - CHECKSUM_SIZE);

                    if (storedChecksum != calculatedChecksum)
                    {
                        Console.WriteLine($"[CRITICAL ERROR] Data corruption detected at Row {rowIndex}!");
                        corruptedRows++;
                    }
                    else
                    {
                        validRows++;
                    }
                }

                if (corruptedRows == 0)
                    Console.WriteLine($"Integrity check passed. {validRows} records verified successfully.");
                else
                    Console.WriteLine($"Integrity check FAILED. {corruptedRows} corrupted records found.");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("Error during check: " + ex.Message);
        }
    }

    public void HandleInsert(CommandParser.InsertResult result)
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
                    index = i; break;
                }
            }
            if (index != -1) valueToInsert = result.Values[index];
            else if (!StringHelper.IsNullOrEmpty(col.DefaultValue)) valueToInsert = col.DefaultValue;
            else throw new Exception($"Field '{col.Name}' is missing and has no default value.");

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

        int dataLength = metadata.RecordSize - CHECKSUM_SIZE;
        int checksum = CalculateChecksum(recordBuffer, dataLength);

        byte[] checksumBytes = BitConverter.GetBytes(checksum);
        Array.Copy(checksumBytes, 0, recordBuffer, dataLength, CHECKSUM_SIZE);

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
            if (targetOffset != -1) fs.Seek(targetOffset, SeekOrigin.Begin);
            else fs.Seek(0, SeekOrigin.End);
            fs.Write(recordBuffer, 0, recordBuffer.Length);
        }

        foreach (var col in metadata.Columns)
        {
            string idxPath = Path.Combine(DB_ROOT, metadata.TableName, $"{col.Name}.idx");
            if (File.Exists(idxPath))
            {
                RebuildIndex(metadata, col);
            }
        }

        if (targetOffset == -1)
        {
            metadata.RecordCount++;
            UpdateMetadataRecordCount(metadata);
        }

        Console.WriteLine($"Inserted record into table '{metadata.TableName}'" + (targetOffset != -1 ? " (reused deleted space)." : "."));
    }

    public void HandleDelete(CommandParser.DeleteResult result)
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
                    if (fsData.ReadByte() == 0) continue;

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

    public void HandleGetRow(CommandParser.GetRowResult result)
    {
        TableMetadata metadata = LoadTableSchema(result.TableName);
        string dataPath = Path.Combine(DB_ROOT, metadata.TableName, $"data.{DATA_EXTENSION}");

        using (var fs = new FileStream(dataPath, FileMode.Open, FileAccess.Read))
        {
            byte[] buffer = new byte[metadata.RecordSize];

            Console.WriteLine(StringHelper.Join("\t", ListHelper.ToStringArray(metadata.Columns.ConvertAll(c => c.Name))));

            foreach (int rowIndex in result.RowIndices)
            {
                if (rowIndex < 1 || rowIndex > metadata.RecordCount) continue;

                long offset = (long)(rowIndex - 1) * metadata.RecordSize;

                fs.Seek(offset, SeekOrigin.Begin);
                if (fs.Read(buffer, 0, buffer.Length) == buffer.Length)
                {
                    if (buffer[0] == 0)
                    {
                        Console.WriteLine($"Row {rowIndex}: <DELETED>");
                    }
                    else
                    {
                        string[] rowData = ExtractRowData(buffer, metadata.Columns);
                        Console.WriteLine(StringHelper.Join("\t", rowData));
                    }
                }
            }
        }
    }

    public void HandleCreateIndex(CommandParser.CreateIndexResult result)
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
        if (targetCol == null) throw new Exception("Column not found.");

        RebuildIndex(metadata, targetCol);

        Console.WriteLine($"Index for '{result.ColumnName}' created/rebuilt successfully.");
    }
    public SelectResponse HandleSelect(CommandParser.SelectResult result)
    {
        SelectResponse response = new SelectResponse();

        try
        {
            TableMetadata metadata = LoadTableSchema(result.TableName);
            string dataPath = Path.Combine(DB_ROOT, metadata.TableName, $"data.{DATA_EXTENSION}");

            if (!File.Exists(dataPath)) { response.Message = "Table empty."; return response; }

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
                            displayCols.Add(c); found = true; break;
                        }
                    }
                    if (!found) throw new Exception($"Column '{reqName}' not found.");
                }
            }

            foreach (var c in displayCols) response.ColumnNames.Add(c.Name);

            List<long> specificOffsets = null;

            if (!StringHelper.IsNullOrEmpty(result.WhereClause) &&
                StringHelper.IndexOf(result.WhereClause, " AND ") == -1 &&
                StringHelper.IndexOf(result.WhereClause, " OR ") == -1)
            {
                string[] ops = new string[] { "<=", ">=", "<>", "=", "<", ">" };
                string foundOp = "";
                int opIndex = -1;

                foreach (string op in ops)
                {
                    int idx = StringHelper.IndexOf(result.WhereClause, op);
                    if (idx != -1)
                    {
                        foundOp = op;
                        opIndex = idx;
                        break;
                    }
                }

                if (opIndex != -1)
                {
                    string colName = StringHelper.Trim(StringHelper.Substring(result.WhereClause, 0, opIndex));

                    string val = StringHelper.Trim(StringHelper.Substring(result.WhereClause, opIndex + foundOp.Length, result.WhereClause.Length - (opIndex + foundOp.Length)));

                    if (val.Length >= 2 && val[0] == '\'' && val[val.Length - 1] == '\'')
                        val = StringHelper.Substring(val, 1, val.Length - 2);

                    string idxPathTest = Path.Combine(DB_ROOT, metadata.TableName, $"{colName}.idx");
                    if (File.Exists(idxPathTest))
                    {
                        List<long> found = FindOffsetsByIndex(metadata, colName, val, foundOp);
                        specificOffsets = found;
                    }
                }
            }

            List<string[]> results = new List<string[]>();

            using (var fs = new FileStream(dataPath, FileMode.Open, FileAccess.Read))
            {
                byte[] buffer = new byte[metadata.RecordSize];

                if (specificOffsets != null)
                {
                    if (specificOffsets.Count == 0)
                    {
                        response.Message = "Total rows: 0 (Index Lookup)";
                        return response;
                    }

                    foreach (long offset in specificOffsets)
                    {
                        fs.Seek(offset, SeekOrigin.Begin);
                        if (fs.Read(buffer, 0, buffer.Length) == buffer.Length)
                        {
                            if (buffer[0] != 0 && EvaluateRecursively(buffer, metadata, result.WhereClause))
                            {
                                results.Add(ExtractRowData(buffer, displayCols));
                            }
                        }
                    }
                }
                else
                {
                    while (fs.Read(buffer, 0, buffer.Length) == buffer.Length)
                    {
                        if (buffer[0] == 0) continue;
                        if (!EvaluateRecursively(buffer, metadata, result.WhereClause)) continue;
                        results.Add(ExtractRowData(buffer, displayCols));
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

            if (!StringHelper.IsNullOrEmpty(result.OrderByColumn))
            {
                int sortIndex = -1;
                for (int i = 0; i < displayCols.Count; i++)
                {
                    if (StringHelper.Equals(StringHelper.ToLower(displayCols[i].Name), StringHelper.ToLower(result.OrderByColumn))) { sortIndex = i; break; }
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
                            if (isInt) { if (StringHelper.ParseInt(valA) > StringHelper.ParseInt(valB)) swap = true; }
                            // else { if (string.Compare(valA, valB) > 0) swap = true; }
                            else { if (StringHelper.Compare(valA, valB) > 0) swap = true; }

                            if (swap) { var temp = results[j]; results[j] = results[j + 1]; results[j + 1] = temp; }
                        }
                    }
                }
            }

            response.Rows = results;
            response.Message = $"Success. Rows returned: {results.Count}";
        }
        catch (Exception ex)
        {
            response.Message = "Error: " + ex.Message;
        }

        return response;
    }

    // --- HELPERS ---

    private int CalculateChecksum(byte[] buffer, int dataLength)
    {
        int sum = 0;
        for (int i = 0; i < dataLength; i++)
        {
            sum += buffer[i];
        }
        return sum;
    }

    public void HandleDropIndex(CommandParser.DropIndexResult result)
    {
        string tableDir = Path.Combine(DB_ROOT, result.TableName);
        if (!Directory.Exists(tableDir))
        {
            Console.WriteLine($"Error: Table '{result.TableName}' does not exist.");
            return;
        }

        string idxPath = Path.Combine(tableDir, $"{result.IndexName}.idx");

        if (File.Exists(idxPath))
        {
            File.Delete(idxPath);
            Console.WriteLine($"Index '{result.IndexName}' dropped successfully.");
        }
        else
        {
            Console.WriteLine($"Error: Index '{result.IndexName}' (or column) not found.");
        }
    }

    public TableMetadata LoadTableSchema(string tableName)
    {
        string tableDir = Path.Combine(DB_ROOT, tableName);
        string schemaPath = Path.Combine(tableDir, $"schema.{SCHEMA_EXTENSION}");

        if (!File.Exists(schemaPath)) throw new Exception($"Table '{tableName}' does not exist.");

        using (var fs = new FileStream(schemaPath, FileMode.Open, FileAccess.Read))
        using (var reader = new BinaryReader(fs))
        {
            var metadata = new TableMetadata();
            metadata.TableName = reader.ReadString();

            if (metadata.TableName != tableName)
            {
                throw new Exception($"Table '{tableName}' not found. Did you mean '{metadata.TableName}'?");
            }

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

    private TableMetadata CalculateSchema(string tableName, List<ColumnDefinition> inputColumns)
    {
        var metadata = new TableMetadata { TableName = tableName };
        int currentOffset = STATUS_BYTE_SIZE;

        foreach (var col in inputColumns)
        {
            col.ByteOffset = currentOffset;
            switch (col.Type)
            {
                case ColumnType.INT: col.FixedByteSize = INT_SIZE; break;
                case ColumnType.DATE: col.FixedByteSize = DATE_SIZE; break;
                case ColumnType.STRING:
                    if (col.MaxStringLength <= 0) throw new Exception("String column must have positive length.");
                    col.FixedByteSize = col.MaxStringLength;
                    break;
                default: throw new Exception("Unsupported type.");
            }
            currentOffset += col.FixedByteSize;
            metadata.Columns.Add(col);
        }

        metadata.RecordSize = currentOffset + CHECKSUM_SIZE;

        metadata.RecordCount = 0;
        return metadata;
    }

    private void SaveTableSchema(TableMetadata metadata)
    {
        string tableDir = Path.Combine(DB_ROOT, metadata.TableName);
        if (Directory.Exists(tableDir)) throw new Exception($"Table '{metadata.TableName}' already exists.");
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
        File.Create(Path.Combine(tableDir, $"data.{DATA_EXTENSION}")).Dispose();
        File.Create(Path.Combine(tableDir, $"free_list.{FREE_LIST_EXTENSION}")).Dispose();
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

    private List<long> FindOffsetsByIndex(TableMetadata metadata, string columnName, string targetValue, string op)
    {
        List<long> resultOffsets = new List<long>();

        string indexPath = Path.Combine(DB_ROOT, metadata.TableName, $"{columnName}.idx");
        if (!File.Exists(indexPath)) return resultOffsets;

        ColumnDefinition column = null;
        foreach (var c in metadata.Columns)
        {
            if (StringHelper.Equals(StringHelper.ToLower(c.Name), StringHelper.ToLower(columnName))) { column = c; break; }
        }
        if (column == null) return resultOffsets;

        int valueSize = (column.Type == ColumnType.INT) ? 4 : (column.Type == ColumnType.DATE ? 8 : column.MaxStringLength);
        int entrySize = valueSize + 8;

        using (var fs = new FileStream(indexPath, FileMode.Open, FileAccess.Read))
        {
            long left = 0;
            long right = (fs.Length / entrySize) - 1;
            long boundaryIndex = -1;

            while (left <= right)
            {
                long mid = (left + right) / 2;
                fs.Seek(mid * entrySize, SeekOrigin.Begin);

                int compareResult = 0;
                if (column.Type == ColumnType.INT)
                {
                    byte[] b = new byte[4]; fs.Read(b, 0, 4);
                    int val = BitConverter.ToInt32(b, 0);
                    int target = StringHelper.ParseInt(targetValue);
                    if (val < target) compareResult = -1; else if (val > target) compareResult = 1;
                }
                else if (column.Type == ColumnType.DATE)
                {
                    byte[] b = new byte[8]; fs.Read(b, 0, 8);
                    long val = BitConverter.ToInt64(b, 0);
                    long target = StringHelper.ParseDate(targetValue);
                    if (val < target) compareResult = -1; else if (val > target) compareResult = 1;
                }
                else
                {
                    byte[] b = new byte[column.MaxStringLength]; fs.Read(b, 0, b.Length);
                    string val = System.Text.Encoding.UTF8.GetString(b);
                    int nullIdx = StringHelper.IndexOf(val, '\0'); if (nullIdx != -1) val = StringHelper.Substring(val, 0, nullIdx);
                    // compareResult = string.Compare(val, targetValue, StringComparison.OrdinalIgnoreCase);
                    compareResult = StringHelper.Compare(val, targetValue);

                }

                if (compareResult == 0)
                {
                    boundaryIndex = mid;
                    break;
                }
                else if (compareResult < 0) left = mid + 1;
                else right = mid - 1;
            }

            if (boundaryIndex == -1) boundaryIndex = left;

            long totalRecords = fs.Length / entrySize;

            if (op == "<" || op == "<=")
            {
                fs.Seek(0, SeekOrigin.Begin);
                for (long i = 0; i < totalRecords; i++)
                {

                    long currentPos = fs.Position;
                    bool matches = CheckCondition(fs, column, targetValue, op);

                    if (matches)
                    {
                        fs.Seek(-8, SeekOrigin.Current);
                        byte[] offBytes = new byte[8]; fs.Read(offBytes, 0, 8);
                        resultOffsets.Add(BitConverter.ToInt64(offBytes, 0));
                    }
                    else
                    {
                        break;
                    }
                }
            }
            else if (op == ">" || op == ">=")
            {
                long startScan = (boundaryIndex > 0) ? boundaryIndex - 5 : 0;
                if (startScan < 0) startScan = 0;

                fs.Seek(startScan * entrySize, SeekOrigin.Begin);

                for (long i = startScan; i < totalRecords; i++)
                {
                    bool matches = CheckCondition(fs, column, targetValue, op);

                    if (matches)
                    {
                        fs.Seek(-8, SeekOrigin.Current);
                        byte[] offBytes = new byte[8]; fs.Read(offBytes, 0, 8);
                        resultOffsets.Add(BitConverter.ToInt64(offBytes, 0));
                    }
                }
            }
            else if (op == "=")
            {
                if (boundaryIndex < totalRecords)
                {
                    long start = boundaryIndex;
                    while (start > 0)
                    {
                        fs.Seek((start - 1) * entrySize, SeekOrigin.Begin);
                        if (!CheckCondition(fs, column, targetValue, "=")) break;
                        start--;
                    }

                    fs.Seek(start * entrySize, SeekOrigin.Begin);
                    while (fs.Position < fs.Length)
                    {
                        if (CheckCondition(fs, column, targetValue, "="))
                        {
                            fs.Seek(-8, SeekOrigin.Current);
                            byte[] offBytes = new byte[8]; fs.Read(offBytes, 0, 8);
                            resultOffsets.Add(BitConverter.ToInt64(offBytes, 0));
                        }
                        else break;
                    }
                }
            }
        }
        return resultOffsets;
    }

    private bool CheckCondition(FileStream fs, ColumnDefinition col, string targetStr, string op)
    {
        int compare = 0;

        if (col.Type == ColumnType.INT)
        {
            byte[] b = new byte[4]; fs.Read(b, 0, 4);
            int val = BitConverter.ToInt32(b, 0);
            int target = StringHelper.ParseInt(targetStr);
            if (val < target) compare = -1; else if (val > target) compare = 1;
        }
        else if (col.Type == ColumnType.DATE)
        {
            byte[] b = new byte[8]; fs.Read(b, 0, 8);
            long val = BitConverter.ToInt64(b, 0);
            long target = StringHelper.ParseDate(targetStr);
            if (val < target) compare = -1; else if (val > target) compare = 1;
        }
        else
        {
            byte[] b = new byte[col.MaxStringLength]; fs.Read(b, 0, b.Length);
            string val = System.Text.Encoding.UTF8.GetString(b);
            int nullIdx = StringHelper.IndexOf(val, '\0'); if (nullIdx != -1) val = StringHelper.Substring(val, 0, nullIdx);
            // compare = string.Compare(val, targetStr, StringComparison.OrdinalIgnoreCase);
            compare = StringHelper.Compare(val, targetStr);

        }

        fs.Seek(8, SeekOrigin.Current);

        if (op == "=") return compare == 0;
        if (op == "<") return compare < 0;
        if (op == ">") return compare > 0;
        if (op == "<=") return compare <= 0;
        if (op == ">=") return compare >= 0;
        return false;
    }

    private bool EvaluateRecursively(byte[] recordBuffer, TableMetadata metadata, string expression)
    {
        string expr = StringHelper.Trim(expression);
        if (StringHelper.IsNullOrEmpty(expr)) return true;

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
                if (StringHelper.CheckSubstring(condition, i, o)) { op = o; opIndex = i; break; }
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
            if (StringHelper.Equals(StringHelper.ToLower(c.Name), StringHelper.ToLower(colName))) { col = c; break; }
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
            // int compare = string.Compare(actual, valStr, StringComparison.OrdinalIgnoreCase);
            int compare = StringHelper.Compare(actual, valStr);

            if (op == "=") return compare == 0;
            if (op == "<>") return compare != 0;
            if (op == ">") return compare > 0;
            if (op == "<") return compare < 0;
        }
        return false;
    }

    private void RebuildIndex(TableMetadata metadata, ColumnDefinition targetCol)
    {
        BinarySearchTree tree = new BinarySearchTree(targetCol.Type);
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

                tree.Insert(valStr, currentOffset);
                currentOffset += metadata.RecordSize;
            }
        }

        List<IndexEntry> sortedEntries = tree.GetSortedList();

        string idxPath = Path.Combine(DB_ROOT, metadata.TableName, $"{targetCol.Name}.idx");
        using (var fs = new FileStream(idxPath, FileMode.Create, FileAccess.Write))
        using (var w = new BinaryWriter(fs))
        {
            foreach (var e in sortedEntries)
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
    }
}