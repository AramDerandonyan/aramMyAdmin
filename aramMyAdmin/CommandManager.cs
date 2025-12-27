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
        }      //TODO: else if for other commands
    }
    public void HandleTableInfo(string input)
    {
        string[] parts = StringHelper.Split(input, ' ');
        //TODO: Error handling for no table name

        string tableName = parts[1];
        //TODO: Error handling for missing table name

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

    private void HandleDelete(CommandParser.DeleteResult result)
    {
        TableMetadata metadata = LoadTableSchema(result.TableName);
        string dataPath = Path.Combine(DB_ROOT, metadata.TableName, $"data.{DATA_EXTENSION}");
        string freeListPath = Path.Combine(DB_ROOT, metadata.TableName, $"free_list.{FREE_LIST_EXTENSION}");

        using (var fs = new FileStream(dataPath, FileMode.Open, FileAccess.ReadWrite))
        using (var freeListFs = new FileStream(freeListPath, FileMode.Append, FileAccess.Write))
        using (var freeListWriter = new BinaryWriter(freeListFs))
        {
            foreach (int rowIndex in result.RowIndices)
            {
                if (rowIndex < 1 || rowIndex > metadata.RecordCount) continue;

                long offset = (long)(rowIndex - 1) * metadata.RecordSize;

                // 1. Проверяваме дали вече не е изтрит
                fs.Seek(offset, SeekOrigin.Begin);
                int status = fs.ReadByte();
                if (status == 0) continue; // Вече е изтрит

                // 2. Маркираме като изтрит (Статус 0)
                fs.Seek(offset, SeekOrigin.Begin);
                fs.WriteByte(0);

                // 3. Добавяме отместването в Free List
                freeListWriter.Write(offset);

                Console.WriteLine($"Row {rowIndex} deleted.");
            }
        }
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
                if (fsFree.Length >= 8) // Един long (offset) е 8 байта
                {
                    // Взимаме последния записан офсет (в края на файла)
                    fsFree.Seek(-8, SeekOrigin.End);
                    byte[] offsetBytes = new byte[8];
                    fsFree.Read(offsetBytes, 0, 8);
                    targetOffset = BitConverter.ToInt64(offsetBytes, 0);

                    // Скъсяваме файла с 8 байта, за да премахнем използвания офсет
                    fsFree.SetLength(fsFree.Length - 8);
                }
            }
        }

        using (var fs = new FileStream(dataPath, FileMode.Open, FileAccess.Write))
        {
            if (targetOffset != -1)
            {
                // Пишем върху изтрит ред
                fs.Seek(targetOffset, SeekOrigin.Begin);
            }
            else
            {
                // Няма изтрити редове, пишем в края на файла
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

        // Принтиране на хедърите на таблицата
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

                // Изчисляване на отместването (ROW 1 е на индекс 0)
                long offset = (long)(rowIndex - 1) * metadata.RecordSize;
                fs.Seek(offset, SeekOrigin.Begin);

                // Четем целия запис в малък буфер
                byte[] recordBuffer = reader.ReadBytes(metadata.RecordSize);

                // Проверка на статус байта (първият байт)
                if (recordBuffer[0] == 0)
                {
                    Console.WriteLine($"(Row {rowIndex} is deleted)");
                    continue;
                }

                // Десериализация на всяка колона от буфера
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
                        // Четем фиксирания брой байтове и махаме нулите в края (null-terminators)
                        valueStr = System.Text.Encoding.UTF8.GetString(recordBuffer, col.ByteOffset, col.MaxStringLength);

                        // Намираме първата нула, за да отрежем излишното запълване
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
            // Използваме Dispose за незабавно затваряне на потока
            File.Create(path).Dispose();
        }
    }
}
