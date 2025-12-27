using System;
using System.Collections.Generic;
using Microsoft.VisualBasic.FileIO;

public static class CommandParser
{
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

    public static SelectResult ParseSelect(string commandLine)
    {
        string upper = StringHelper.ToUpper(commandLine);

        // 1. Check for DISTINCT
        bool isDistinct = false;
        int selectIdx = 6; // "SELECT".Length
                           // We look at the start to see if DISTINCT follows SELECT
                           // A simple check: does the command start with "SELECT DISTINCT"?
        if (StringHelper.StartsWith(upper, "SELECT DISTINCT"))
        {
            isDistinct = true;
            selectIdx = 15; // "SELECT DISTINCT".Length
        }

        // 2. Find Keywords Indices
        int fromIdx = -1;
        for (int i = 0; i <= upper.Length - 4; i++)
            if (StringHelper.CheckSubstring(upper, i, " FROM ")) { fromIdx = i; break; } // Check with spaces

        int whereIdx = -1;
        for (int i = 0; i <= upper.Length - 5; i++)
            if (StringHelper.CheckSubstring(upper, i, " WHERE ")) { whereIdx = i; break; }

        int orderIdx = -1;
        for (int i = 0; i <= upper.Length - 8; i++)
            if (StringHelper.CheckSubstring(upper, i, " ORDER BY ")) { orderIdx = i; break; }

        if (fromIdx == -1) throw new ArgumentException("Syntax Error: Missing FROM.");

        // 3. Extract Columns
        // content between SELECT (or DISTINCT) and FROM
        string colsPart = StringHelper.Trim(StringHelper.Substring(commandLine, selectIdx, fromIdx - selectIdx));
        bool selectAll = (colsPart == "*");
        string[] selectedCols = null;

        if (!selectAll)
        {
            string[] raw = StringHelper.Split(colsPart, ',');
            selectedCols = new string[raw.Length];
            for (int i = 0; i < raw.Length; i++) selectedCols[i] = StringHelper.Trim(raw[i]);
        }

        // 4. Extract Table Name
        // Table is between FROM and (WHERE or ORDER BY or END)
        int tableEnd = commandLine.Length;
        if (whereIdx != -1) tableEnd = whereIdx;
        else if (orderIdx != -1) tableEnd = orderIdx;

        string tableName = StringHelper.Trim(StringHelper.Substring(commandLine, fromIdx + 5, tableEnd - (fromIdx + 5))); // +5 for " FROM"

        // 5. Extract WHERE
        string whereClause = "";
        if (whereIdx != -1)
        {
            int whereEnd = (orderIdx != -1) ? orderIdx : commandLine.Length;
            whereClause = StringHelper.Trim(StringHelper.Substring(commandLine, whereIdx + 6, whereEnd - (whereIdx + 6))); // +6 for " WHERE"
        }

        // 6. Extract ORDER BY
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

        // 1. Намираме "FROM"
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

        // 2. Проверяваме за "ROW" (за изтриване по номер)
        int rowIndex = -1;
        for (int i = 0; i <= upper.Length - 3; i++)
        {
            if (StringHelper.CheckSubstring(upper, i, "ROW"))
            {
                rowIndex = i;
                break;
            }
        }

        // 3. Проверяваме за "WHERE" (за изтриване по условие)
        int whereIndex = -1;
        if (rowIndex == -1) // Търсим WHERE само ако няма ROW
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

        // --- ВАРИАНТ А: DELETE ROW ---
        if (rowIndex != -1)
        {
            // Името е между FROM и ROW
            int tableStart = fromIndex + 4;
            int tableLen = rowIndex - tableStart;

            if (tableLen <= 0) throw new ArgumentException("Syntax Error: Table name missing.");

            tableName = StringHelper.Trim(StringHelper.Substring(commandLine, tableStart, tableLen));

            // Числата са след ROW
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
        // --- ВАРИАНТ Б: DELETE WHERE ---
        else
        {
            // Името е между FROM и WHERE
            int tableStart = fromIndex + 4;
            int tableLen = whereIndex - tableStart;

            if (tableLen <= 0) throw new ArgumentException("Syntax Error: Table name missing.");

            tableName = StringHelper.Trim(StringHelper.Substring(commandLine, tableStart, tableLen));

            // Условието е след WHERE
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

        if (fromIndex == -1) { }//TODO: Error handling for missing FROM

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
        if (valuesIndex == -1)
        {
            //TODO: Error handling
        }

        string headerPart = StringHelper.Trim(StringHelper.Substring(content, 0, valuesIndex));
        int valuesPartStart = valuesIndex + "VALUES".Length;
        string valuesPart = StringHelper.Trim(StringHelper.Substring(content, valuesPartStart, content.Length - valuesPartStart));

        int headerBracketOpen = StringHelper.IndexOf(headerPart, '(');
        int headerBracketClose = StringHelper.IndexOf(headerPart, ')');
        if (headerBracketOpen == -1 || headerBracketClose == -1)
        {
            //TODO: Error handling
        }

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
        if (valuesBracketOpen == -1 || valuesBracketClose == -1)
        {
            //TODO: Error handling
        }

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