using System;
using System.Collections.Generic;

public static class CommandParser
{
    // --- Result Structures ---

    public struct DropResult
    {
        public string TableName;
    }

    public struct CreateIndexResult
    {
        public string IndexName;
        public string TableName;
        public string ColumnName;
    }

    public struct SelectResult
    {
        public string TableName;
        public string[] SelectedColumns;
        public string WhereClause;
        public bool SelectAll;
        public string OrderByColumn;
        public bool IsDistinct;
    }

    public struct DeleteResult
    {
        public string TableName;
        public int[] RowIndices;
        public string WhereClause;
        public bool IsWhereDelete;
    }

    public struct GetRowResult
    {
        public string TableName;
        public int[] RowIndices;
    }

    public struct CreateTableResult
    {
        public string TableName;
        public List<ColumnDefinition> ColumnDefinitions;
    }

    public struct InsertResult
    {
        public string TableName;
        public string[] Columns;
        public string[] Values;
    }

    // NEW STRUCT FOR TABLE INFO
    public struct TableInfoResult
    {
        public string TableName;
    }

    // --- Parsing Methods ---

    public static DropResult ParseDrop(string commandLine)
    {
        string upper = StringHelper.ToUpper(commandLine);
        
        int dropIdx = -1;
        for (int i = 0; i <= upper.Length - 10; i++)
            if (StringHelper.CheckSubstring(upper, i, "DROP TABLE")) { dropIdx = i; break; }

        if (dropIdx == -1) throw new ArgumentException("Syntax Error: usage DROP TABLE [Name]");

        string tableName = StringHelper.Trim(StringHelper.Substring(commandLine, dropIdx + 10, commandLine.Length - (dropIdx + 10)));
        
        return new DropResult { TableName = tableName };
    }

    // NEW PARSER METHOD
    public static TableInfoResult ParseTableInfo(string commandLine)
    {
        // Expected format: TABLEINFO [TableName]
        string trimmed = StringHelper.Trim(commandLine);
        string upper = StringHelper.ToUpper(trimmed);

        // Basic validation
        if (!StringHelper.StartsWith(upper, "TABLEINFO")) 
            throw new ArgumentException("Invalid command.");

        // Extract table name (after "TABLEINFO ")
        string tableName = StringHelper.Trim(StringHelper.Substring(trimmed, 9, trimmed.Length - 9));
        
        if (string.IsNullOrEmpty(tableName)) 
            throw new ArgumentException("Usage: TABLEINFO [TableName]");

        return new TableInfoResult { TableName = tableName };
    }

    public static CreateIndexResult ParseCreateIndex(string commandLine)
    {
        string upper = StringHelper.ToUpper(commandLine);

        int idxIndex = -1;
        for (int i = 0; i < upper.Length - 6; i++)
            if (StringHelper.CheckSubstring(upper, i, " INDEX "))
            {
                idxIndex = i; break;
            }

        int onIndex = -1;
        for (int i = 0; i < upper.Length - 4; i++)
            if (StringHelper.CheckSubstring(upper, i, " ON "))
            {
                onIndex = i; break;
            }

        if (idxIndex == -1 || onIndex == -1)
            throw new ArgumentException("Syntax Error: usage CREATE INDEX Name ON Table(Col)");

        string indexName = StringHelper.Trim(StringHelper.Substring(commandLine, idxIndex + 7, onIndex - (idxIndex + 7)));

        string rest = StringHelper.Trim(StringHelper.Substring(commandLine, onIndex + 4, commandLine.Length - (onIndex + 4)));

        int bracketOpen = StringHelper.IndexOf(rest, '(');
        int bracketClose = StringHelper.IndexOf(rest, ')');

        if (bracketOpen == -1 || bracketClose == -1)
            throw new ArgumentException("Syntax Error: Missing brackets for column.");

        string tableName = StringHelper.Trim(StringHelper.Substring(rest, 0, bracketOpen));
        string colName = StringHelper.Trim(StringHelper.Substring(rest, bracketOpen + 1, bracketClose - bracketOpen - 1));

        return new CreateIndexResult
        {
            IndexName = indexName,
            TableName = tableName,
            ColumnName = colName
        };
    }

    public static SelectResult ParseSelect(string commandLine)
    {
        string upper = StringHelper.ToUpper(commandLine);

        bool isDistinct = false;
        int selectIdx = 6;
        if (StringHelper.StartsWith(upper, "SELECT DISTINCT"))
        {
            isDistinct = true;
            selectIdx = 15;
        }

        int fromIdx = -1;
        for (int i = 0; i <= upper.Length - 4; i++)
            if (StringHelper.CheckSubstring(upper, i, " FROM ")) { fromIdx = i; break; }

        int whereIdx = -1;
        for (int i = 0; i <= upper.Length - 5; i++)
            if (StringHelper.CheckSubstring(upper, i, " WHERE ")) { whereIdx = i; break; }

        int orderIdx = -1;
        for (int i = 0; i <= upper.Length - 8; i++)
            if (StringHelper.CheckSubstring(upper, i, " ORDER BY ")) { orderIdx = i; break; }

        if (fromIdx == -1) throw new ArgumentException("Syntax Error: Missing FROM.");

        string colsPart = StringHelper.Trim(StringHelper.Substring(commandLine, selectIdx, fromIdx - selectIdx));
        bool selectAll = (colsPart == "*");
        string[] selectedCols = null;

        if (!selectAll)
        {
            string[] raw = StringHelper.Split(colsPart, ',');
            selectedCols = new string[raw.Length];
            for (int i = 0; i < raw.Length; i++) selectedCols[i] = StringHelper.Trim(raw[i]);
        }

        int tableEnd = commandLine.Length;
        if (whereIdx != -1) tableEnd = whereIdx;
        else if (orderIdx != -1) tableEnd = orderIdx;

        string tableName = StringHelper.Trim(StringHelper.Substring(commandLine, fromIdx + 5, tableEnd - (fromIdx + 5)));

        string whereClause = "";
        if (whereIdx != -1)
        {
            int whereEnd = (orderIdx != -1) ? orderIdx : commandLine.Length;
            whereClause = StringHelper.Trim(StringHelper.Substring(commandLine, whereIdx + 6, whereEnd - (whereIdx + 6)));
        }

        string orderBy = "";
        if (orderIdx != -1)
        {
            orderBy = StringHelper.Trim(StringHelper.Substring(commandLine, orderIdx + 9, commandLine.Length - (orderIdx + 9)));
        }

        return new SelectResult
        {
            TableName = tableName,
            SelectedColumns = selectedCols,
            WhereClause = whereClause,
            SelectAll = selectAll,
            OrderByColumn = orderBy,
            IsDistinct = isDistinct
        };
    }
    public static DeleteResult ParseDelete(string commandLine)
    {
        string upper = StringHelper.ToUpper(commandLine);

        int fromIndex = -1;
        for (int i = 0; i <= upper.Length - 4; i++)
        {
            if (StringHelper.CheckSubstring(upper, i, "FROM"))
            {
                fromIndex = i;
                break;
            }
        }
        if (fromIndex == -1) throw new ArgumentException("Syntax Error: Missing FROM keyword.");

        int rowIndex = -1;
        for (int i = 0; i <= upper.Length - 3; i++)
        {
            if (StringHelper.CheckSubstring(upper, i, "ROW"))
            {
                rowIndex = i;
                break;
            }
        }

        int whereIndex = -1;
        if (rowIndex == -1)
        {
            for (int i = 0; i <= upper.Length - 5; i++)
            {
                if (StringHelper.CheckSubstring(upper, i, "WHERE"))
                {
                    whereIndex = i;
                    break;
                }
            }
        }

        if (rowIndex == -1 && whereIndex == -1)
        {
            throw new ArgumentException("Syntax Error: DELETE command requires ROW or WHERE clause.");
        }

        string tableName;

        if (rowIndex != -1)
        {
            int tableStart = fromIndex + 4;
            int tableLen = rowIndex - tableStart;

            if (tableLen <= 0) throw new ArgumentException("Syntax Error: Table name missing.");

            tableName = StringHelper.Trim(StringHelper.Substring(commandLine, tableStart, tableLen));

            int rowsStart = rowIndex + 3;
            int rowsLen = commandLine.Length - rowsStart;
            string rowsPart = StringHelper.Trim(StringHelper.Substring(commandLine, rowsStart, rowsLen));

            string[] rowParts = StringHelper.Split(rowsPart, ',');
            int[] indices = new int[rowParts.Length];

            for (int i = 0; i < rowParts.Length; i++)
            {
                string s = StringHelper.Trim(rowParts[i]);
                if (s.Length > 0)
                {
                    indices[i] = StringHelper.ParseInt(s);
                }
            }

            return new DeleteResult
            {
                TableName = tableName,
                RowIndices = indices,
                IsWhereDelete = false
            };
        }
        else
        {
            int tableStart = fromIndex + 4;
            int tableLen = whereIndex - tableStart;

            if (tableLen <= 0) throw new ArgumentException("Syntax Error: Table name missing.");

            tableName = StringHelper.Trim(StringHelper.Substring(commandLine, tableStart, tableLen));

            int whereStart = whereIndex + 5;
            int whereLen = commandLine.Length - whereStart;
            string whereClause = StringHelper.Trim(StringHelper.Substring(commandLine, whereStart, whereLen));

            return new DeleteResult
            {
                TableName = tableName,
                WhereClause = whereClause,
                IsWhereDelete = true
            };
        }
    }

    public static GetRowResult ParseGetRow(string commandLine)
    {
        string content = StringHelper.Trim(StringHelper.Substring(commandLine, 7, commandLine.Length - 7));

        int fromIndex = -1;
        string upper = StringHelper.ToUpper(content);
        for (int i = 0; i < upper.Length; i++)
        {
            if (StringHelper.CheckSubstring(upper, i, "FROM"))
            {
                fromIndex = i;
                break;
            }
        }

        if (fromIndex == -1) throw new ArgumentException("Syntax Error: Missing FROM.");

        string rowsPart = StringHelper.Trim(StringHelper.Substring(content, 0, fromIndex));
        string[] rowParts = StringHelper.Split(rowsPart, ',');
        int[] indices = new int[rowParts.Length];
        for (int i = 0; i < rowParts.Length; i++)
        {
            indices[i] = StringHelper.ParseInt(StringHelper.Trim(rowParts[i]));
        }

        string tableName = StringHelper.Trim(StringHelper.Substring(content, fromIndex + "FROM".Length, content.Length - (fromIndex + "FROM".Length)));
        return new GetRowResult
        {
            TableName = tableName,
            RowIndices = indices
        };
    }

    public static InsertResult ParseInsert(string commandLine)
    {
        string commandPart = StringHelper.Substring(commandLine, "INSERT INTO".Length, commandLine.Length - "INSERT INTO".Length);
        string content = StringHelper.Trim(commandPart);

        int valuesIndex = -1;
        for (int i = 0; i < content.Length; i++)
        {
            if ((content[i] == 'V' || content[i] == 'v') && StringHelper.CheckSubstring(content, i, "VALUES"))
            {
                valuesIndex = i;
                break;
            }
        }
        if (valuesIndex == -1) throw new ArgumentException("Syntax Error: Missing VALUES clause.");

        string headerPart = StringHelper.Trim(StringHelper.Substring(content, 0, valuesIndex));
        int valuesPartStart = valuesIndex + "VALUES".Length;
        string valuesPart = StringHelper.Trim(StringHelper.Substring(content, valuesPartStart, content.Length - valuesPartStart));

        int headerBracketOpen = StringHelper.IndexOf(headerPart, '(');
        int headerBracketClose = StringHelper.IndexOf(headerPart, ')');
        if (headerBracketOpen == -1 || headerBracketClose == -1) throw new ArgumentException("Syntax Error: Missing brackets for column list.");

        string tableName = StringHelper.Trim(StringHelper.Substring(headerPart, 0, headerBracketOpen));

        int colsLenght = headerBracketClose - headerBracketOpen - 1;
        string colsContent = StringHelper.Substring(headerPart, headerBracketOpen + 1, colsLenght);

        string[] rawCols = StringHelper.Split(colsContent, ',');
        string[] cleanCols = new string[rawCols.Length];
        for (int i = 0; i < rawCols.Length; i++)
        {
            cleanCols[i] = StringHelper.Trim(rawCols[i]);
        }

        int valuesBracketOpen = StringHelper.IndexOf(valuesPart, '(');
        int valuesBracketClose = StringHelper.IndexOf(valuesPart, ')');
        if (valuesBracketOpen == -1 || valuesBracketClose == -1) throw new ArgumentException("Syntax Error: Missing brackets for values list.");

        int valsLength = valuesBracketClose - valuesBracketOpen - 1;
        string valsContent = StringHelper.Substring(valuesPart, valuesBracketOpen + 1, valsLength);

        string[] rawVals = StringHelper.Split(valsContent, ',');
        string[] cleanVals = new string[rawVals.Length];

        for (int i = 0; i < rawVals.Length; i++)
        {
            string val = StringHelper.Trim(rawVals[i]);
            if (val.Length >= 2 && val[0] == '\'' && val[val.Length - 1] == '\'')
            {
                val = StringHelper.Substring(val, 1, val.Length - 2);
            }
            cleanVals[i] = val;
        }
        if (cleanCols.Length != cleanVals.Length)
        {
            throw new ArgumentException($"Error: Column count ({cleanCols.Length}) does not match Value count ({cleanVals.Length}).");
        }

        return new InsertResult
        {
            TableName = tableName,
            Columns = cleanCols,
            Values = cleanVals
        };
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