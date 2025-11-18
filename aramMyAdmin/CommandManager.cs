using System;
using System.Collections.Generic;
using System.IO;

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
        } else if (StringHelper.StartsWith(upperCommand, "TABLEINFO"))
        {
            HandleTableInfo(trimmedCommand);
        }
        //TODO: else if for other commands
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
