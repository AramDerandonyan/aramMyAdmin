using System;
using System.Collections.Generic;

public static class CommandParser
{
    public struct CreateTableResult
    {
        public string TableName;
        public List<ColumnDefinition> ColumnDefinitions;
    }

    public static CreateTableResult ParseCreateTable(string commandLine)
    {
        string content = commandLine.Substring("CREATE TABLE".Length).Trim();

        int bracketOpen = content.IndexOf('(');
        //TODO: Missing opening bracket error handling

        string tableName = content.Substring(0, bracketOpen).Trim();
        //TODO: Missing table name error handling

        int bracketClose = content.LastIndexOf(')');
        //TODO: Missing closing bracket error handling

        string columnsString = content.Substring(bracketOpen + 1, bracketClose - bracketOpen - 1).Trim();

        List<ColumnDefinition> columnDefs = ParseColumnDefinitions(columnsString);

        return new CreateTableResult
        {
            TableName = tableName,
            ColumnDefinitions = columnDefs
        };
    }

    private static List<ColumnDefinition> ParseColumnDefinitions(string columnsString)
    {
        var columnDefs = new List<ColumnDefinition>();

        string[] columnParts = columnsString.Split(',');

        foreach (string part in columnParts)
        {
            string currentPart = part.Trim();
            if (string.IsNullOrEmpty(currentPart)) continue;

            columnDefs.Add(ParseSingleColumn(currentPart));
        }
        //TODO: Error handling for no columns

        return columnDefs;
    }
    private static ColumnDefinition ParseSingleColumn(string columnsString)
    {
        var def = new ColumnDefinition();

        string[] parts = columnsString.Split(':', 2);
        //TODO: Error handling for missing ':'

        def.Name = parts[0].Trim();
        string typeAndDefault = parts[1].Trim();

        string typeString;
        int defaultIndex = typeAndDefault.IndexOf("default", StringComparison.OrdinalIgnoreCase);
        if (defaultIndex != -1)
        {
            typeString = typeAndDefault.Substring(0, defaultIndex).Trim();
            string defaultValuePart = typeAndDefault.Substring(defaultIndex + "default".Length).Trim();

            if (defaultValuePart.StartsWith("'") && defaultValuePart.EndsWith("'"))
            {
                def.DefaultValue = defaultValuePart.Trim('\'');
            }
            else
            {
                throw new ArgumentException($"Syntax Error: Invalid default value format for column '{def.Name}'. Must be enclosed in single quotes.");
            }
        }
        else
        {
            typeString = typeAndDefault;
        }

        ParseColumnType(typeString, def);

        return def;
    }

    private static void ParseColumnType(string typeString, ColumnDefinition def)
    {
        string lowerType = typeString.ToLower().Trim();

        if (lowerType == "int")
        {
            def.Type = ColumnType.INT;
        }
        else if (lowerType == "date")
        {
            def.Type = ColumnType.DATE;
        }
        else if (lowerType.StartsWith("string"))
        {
            def.Type = ColumnType.STRING;

            // Извличане на размера M: string(100)
            int start = lowerType.IndexOf('(');
            int end = lowerType.IndexOf(')');

            if (start != -1 && end != -1 && end > start)
            {
                string sizeStr = lowerType.Substring(start + 1, end - start - 1).Trim();
                // Стандартен TryParse
                if (int.TryParse(sizeStr, out int size) && size > 0)
                {
                    def.MaxStringLength = size;
                }
                else
                {
                    throw new ArgumentException($"Syntax Error: Invalid string size specified for column '{def.Name}'. Size must be a positive integer.");
                }
            }
            else
            {
                throw new ArgumentException($"Syntax Error: STRING type must specify max length, e.g., string(255).");
            }
        }
        else
        {
            throw new ArgumentException($"Syntax Error: Unknown column type specified: {typeString}");
        }
    }
}