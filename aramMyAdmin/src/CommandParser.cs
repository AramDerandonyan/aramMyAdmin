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
        string commandPart = StringHelper.Substring(commandLine, "CREATE TABLE".Length, commandLine.Length - "CREATE TABLE".Length);
        string content = StringHelper.Trim(commandPart);

        int bracketOpen = StringHelper.IndexOf(content, '(');
        if (bracketOpen == -1)
        {
            throw new ArgumentException("Syntax Error: Missing opening parenthesis in CREATE TABLE command.");
        }

        string tableNamePart = StringHelper.Substring(content, 0, bracketOpen);
        string tableName = StringHelper.Trim(tableNamePart);
        if (tableName.Length == 0)
        {
            throw new ArgumentException("Syntax Error: Missing table name.");
        }

        // Намерете съответстващата затваряща скоба, като игнорирате скоби, които са част
        // от дефиниции на типове (например string(50)). Правим баланс на скобите.
        int bracketClose = -1;
        int depth = 0;
        for (int i = bracketOpen; i < content.Length; i++)
        {
            if (content[i] == '(') depth++;
            else if (content[i] == ')')
            {
                depth--;
                if (depth == 0)
                {
                    bracketClose = i;
                    break;
                }
            }
        }
        if (bracketClose == -1 || bracketClose <= bracketOpen)
        {
            throw new ArgumentException("Syntax Error: Missing closing parenthesis in CREATE TABLE command.");
        }

    int columnsLength = bracketClose - bracketOpen - 1;
    string columnsString = StringHelper.Trim(StringHelper.Substring(content, bracketOpen + 1, columnsLength));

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

        string[] columnParts = StringHelper.Split(columnsString, ',');

        foreach (string part in columnParts)
        {
            string currentPart = StringHelper.Trim(part);
            // Пропускане на празните части, оставени от CustomSplit при последователни запетаи
            if (currentPart.Length == 0) continue; 

            columnDefs.Add(ParseSingleColumn(currentPart));
        }

        if (columnDefs.Count == 0)
        {
             throw new ArgumentException("Syntax Error: CREATE TABLE must define at least one column.");
        }

        return columnDefs;
    }
    
    private static ColumnDefinition ParseSingleColumn(string columnString)
    {
        var def = new ColumnDefinition();

        string[] parts = StringHelper.Split(columnString, ':');

        if (parts.Length < 2)
        {
            throw new ArgumentException($"Syntax Error: Missing colon (:) separator in column definition: {columnString}");
        }
    
        
        def.Name = StringHelper.Trim(parts[0]);
        
        string typeAndDefault = StringHelper.Trim(StringHelper.CombineParts(parts, 1));

        string typeString;

        string lowerTypeAndDefault = StringHelper.ToLower(typeAndDefault);

        int defaultIndex = -1;
        string lower = lowerTypeAndDefault;
        for (int i = 0; i + "default".Length <= lower.Length; i++)
        {
            if (lower[i] == 'd' && StringHelper.CheckSubstring(lower, i, "default"))
            {
                defaultIndex = i;
                break;
            }
        }

        if (defaultIndex != -1)
        {

            string typePart = StringHelper.Trim(StringHelper.Substring(typeAndDefault, 0, defaultIndex));

            typeString = typePart;

            

            int valueStartIndex = defaultIndex + "default".Length;

            if (valueStartIndex < typeAndDefault.Length && typeAndDefault[valueStartIndex] == ' ')

            {

                valueStartIndex++;

            }

            string defaultValuePart = StringHelper.Trim(StringHelper.Substring(typeAndDefault, valueStartIndex, typeAndDefault.Length - valueStartIndex));

            

            if (defaultValuePart.Length > 1 && defaultValuePart[0] == '\'' && defaultValuePart[defaultValuePart.Length - 1] == '\'')

            {

                def.DefaultValue = StringHelper.Substring(defaultValuePart, 1, defaultValuePart.Length - 2);

            }

            else

            {

                throw new ArgumentException($"Syntax Error: Invalid default value format for column '{def.Name}'. Must be enclosed in single quotes.");

            }

        }

        else

        {

            typeString = StringHelper.Trim(typeAndDefault);

        }

        ParseColumnType(typeString, def);

        return def;
    }

    private static void ParseColumnType(string typeString, ColumnDefinition def)
    {
        string trimmedType = StringHelper.Trim(typeString);
        string lowerType = StringHelper.ToLower(trimmedType);

        if (StringHelper.Equals(lowerType, "int"))
        {
            def.Type = ColumnType.INT;
        }
        else if (StringHelper.Equals(lowerType, "date"))
        {
            def.Type = ColumnType.DATE;
        }
        else if (StringHelper.StartsWith(lowerType, "string"))
        {
            def.Type = ColumnType.STRING;

            int start = StringHelper.IndexOf(lowerType, '(');
            int end = StringHelper.IndexOf(lowerType, ')');

            if (start != -1 && end != -1 && end > start)
            {
                string sizeStr = StringHelper.Trim(StringHelper.Substring(lowerType, start + 1, end - start - 1));
                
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