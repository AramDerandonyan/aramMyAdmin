using System;
using System.Collections.Generic;

public static class CommandParser
{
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

    public struct TableInfoResult
    {
        public string TableName;
    }

    public struct DropIndexResult
    {
        public string IndexName;
        public string TableName;
    }

    public static DropResult ParseDrop(string commandLine)
    {
        List<string> tokens = Tokenize(commandLine);

        if (tokens.Count < 3 || !IsKeyword(tokens[0], "DROP") || !IsKeyword(tokens[1], "TABLE"))
            throw new ArgumentException("Syntax Error: usage DROP TABLE [Name]");

        return new DropResult { TableName = tokens[2] };
    }

    public static TableInfoResult ParseTableInfo(string commandLine)
    {
        List<string> tokens = Tokenize(commandLine);

        if (tokens.Count < 2 || !IsKeyword(tokens[0], "TABLEINFO"))
            throw new ArgumentException("Usage: TABLEINFO [TableName]");

        return new TableInfoResult { TableName = tokens[1] };
    }

    public static CreateIndexResult ParseCreateIndex(string commandLine)
    {
        List<string> tokens = Tokenize(commandLine);

        if (tokens.Count < 7 ||
            !IsKeyword(tokens[0], "CREATE") ||
            !IsKeyword(tokens[1], "INDEX") ||
            !IsKeyword(tokens[3], "ON"))
        {
            throw new ArgumentException("Syntax Error: usage CREATE INDEX Name ON Table(Col)");
        }

        string idxName = tokens[2];
        string tableName = tokens[4];

        if (tokens[5] != "(" || tokens[7] != ")")
            throw new ArgumentException("Syntax Error: Missing brackets for column.");

        return new CreateIndexResult
        {
            IndexName = idxName,
            TableName = tableName,
            ColumnName = tokens[6]
        };
    }

    public static SelectResult ParseSelect(string commandLine)
    {
        List<string> tokens = Tokenize(commandLine);

        if (tokens.Count < 4 || !IsKeyword(tokens[0], "SELECT"))
            throw new ArgumentException("Syntax Error: usage SELECT ... FROM ...");

        bool isDistinct = false;
        int currentIdx = 1;

        if (IsKeyword(tokens[currentIdx], "DISTINCT"))
        {
            isDistinct = true;
            currentIdx++;
        }

        bool selectAll = false;
        List<string> cols = new List<string>();

        if (tokens[currentIdx] == "*")
        {
            selectAll = true;
            currentIdx++;
        }
        else
        {
            while (currentIdx < tokens.Count && !IsKeyword(tokens[currentIdx], "FROM"))
            {
                if (tokens[currentIdx] != ",") cols.Add(tokens[currentIdx]);
                currentIdx++;
            }
        }

        if (currentIdx >= tokens.Count || !IsKeyword(tokens[currentIdx], "FROM"))
            throw new ArgumentException("Syntax Error: Missing FROM clause.");

        currentIdx++;
        if (currentIdx >= tokens.Count) throw new ArgumentException("Syntax Error: Missing Table Name.");
        string tableName = tokens[currentIdx];
        currentIdx++;

        string whereClause = "";
        string orderBy = "";

        while (currentIdx < tokens.Count)
        {
            if (IsKeyword(tokens[currentIdx], "WHERE"))
            {
                currentIdx++;
                List<string> whereTokens = new List<string>();
                while (currentIdx < tokens.Count && !IsKeyword(tokens[currentIdx], "ORDER"))
                {
                    whereTokens.Add(tokens[currentIdx]);
                    currentIdx++;
                }
                whereClause = string.Join(" ", whereTokens); 
            }
            else if (IsKeyword(tokens[currentIdx], "ORDER"))
            {
                currentIdx++;
                if (currentIdx < tokens.Count && IsKeyword(tokens[currentIdx], "BY"))
                {
                    currentIdx++;
                    if (currentIdx < tokens.Count) orderBy = tokens[currentIdx];
                }
                break;
            }
            else currentIdx++;
        }

        return new SelectResult
        {
            TableName = tableName,
            SelectedColumns = selectAll ? null : ListHelper.ToStringArray(cols),
            SelectAll = selectAll,
            WhereClause = whereClause,
            OrderByColumn = orderBy,
            IsDistinct = isDistinct
        };
    }

    public static DeleteResult ParseDelete(string commandLine)
    {
        List<string> tokens = Tokenize(commandLine);

        if (tokens.Count < 3 || !IsKeyword(tokens[0], "DELETE") || !IsKeyword(tokens[1], "FROM"))
            throw new ArgumentException("Syntax Error: usage DELETE FROM [Table] ...");

        string tableName = tokens[2];
        if (tokens.Count < 4) throw new ArgumentException("Incomplete DELETE command.");

        if (IsKeyword(tokens[3], "WHERE"))
        {
            List<string> whereTokens = new List<string>();
            for (int i = 4; i < tokens.Count; i++) whereTokens.Add(tokens[i]);

            return new DeleteResult { TableName = tableName, IsWhereDelete = true, WhereClause = string.Join(" ", whereTokens) };
        }
        else if (IsKeyword(tokens[3], "ROW"))
        {
            List<int> indices = new List<int>();
            for (int i = 4; i < tokens.Count; i++)
            {
                if (tokens[i] != ",") indices.Add(StringHelper.ParseInt(tokens[i]));
            }

            return new DeleteResult { TableName = tableName, IsWhereDelete = false, RowIndices = ListHelper.ToIntArray(indices) }; 
        }

        throw new ArgumentException("DELETE requires WHERE or ROW.");
    }

    public static GetRowResult ParseGetRow(string commandLine)
    {
        List<string> tokens = Tokenize(commandLine);
        if (tokens.Count < 4 || !IsKeyword(tokens[0], "GETROW"))
            throw new ArgumentException("Syntax: GETROW [Table] ROW [ids]");

        string tableName = tokens[1];
        if (!IsKeyword(tokens[2], "ROW")) throw new ArgumentException("Missing ROW keyword.");

        List<int> indices = new List<int>();
        for (int i = 3; i < tokens.Count; i++)
        {
            if (tokens[i] != ",") indices.Add(StringHelper.ParseInt(tokens[i]));
        }

        return new GetRowResult { TableName = tableName, RowIndices = ListHelper.ToIntArray(indices) };
    }

    public static InsertResult ParseInsert(string commandLine)
    {
        List<string> tokens = Tokenize(commandLine);

        if (tokens.Count < 3 || !IsKeyword(tokens[0], "INSERT") || !IsKeyword(tokens[1], "INTO"))
            throw new ArgumentException("Expected INSERT INTO [Table] ...");

        string tableName = tokens[2];

        int valIdx = -1;
        for (int i = 3; i < tokens.Count; i++)
        {
            if (IsKeyword(tokens[i], "VALUES")) { valIdx = i; break; }
        }
        if (valIdx == -1) throw new ArgumentException("Missing VALUES clause.");

        List<string> cols = new List<string>();
        for (int i = 3; i < valIdx; i++)
        {
            string t = tokens[i];
            if (t != "(" && t != ")" && t != ",") cols.Add(t);
        }

        List<string> vals = new List<string>();
        for (int i = valIdx + 1; i < tokens.Count; i++)
        {
            string t = tokens[i];
            if (t != "(" && t != ")" && t != ",")
            {
                if (t.Length >= 2 && t[0] == '\'' && t[t.Length - 1] == '\'')
                    vals.Add(StringHelper.Substring(t, 1, t.Length - 2));
                else
                    vals.Add(t);
            }
        }

        if (cols.Count != vals.Count)
            throw new ArgumentException($"Columns ({cols.Count}) != Values ({vals.Count})");

        return new InsertResult
        {
            TableName = tableName,
            Columns = ListHelper.ToStringArray(cols), 
            Values = ListHelper.ToStringArray(vals)   
        };
    }

    public static CreateTableResult ParseCreateTable(string commandLine)
    {
        List<string> tokens = Tokenize(commandLine);
        if (tokens.Count < 5 || !IsKeyword(tokens[0], "CREATE") || !IsKeyword(tokens[1], "TABLE"))
            throw new ArgumentException("Syntax Error: usage CREATE TABLE [Name] (...)");

        string tableName = tokens[2];
        if (tokens[3] != "(" || tokens[tokens.Count - 1] != ")")
            throw new ArgumentException("Definition must be enclosed in ( )");

        List<ColumnDefinition> colDefs = new List<ColumnDefinition>();
        List<string> currentGroup = new List<string>();

        for (int i = 4; i < tokens.Count - 1; i++)
        {
            if (tokens[i] == ",")
            {
                if (currentGroup.Count > 0)
                {
                    colDefs.Add(ParseColumnFromTokens(currentGroup));
                    currentGroup.Clear();
                }
            }
            else
            {
                currentGroup.Add(tokens[i]);
            }
        }
        if (currentGroup.Count > 0) colDefs.Add(ParseColumnFromTokens(currentGroup));

        return new CreateTableResult { TableName = tableName, ColumnDefinitions = colDefs };
    }

    public static DropIndexResult ParseDropIndex(string commandLine)
    {
        List<string> tokens = Tokenize(commandLine);

        if (tokens.Count < 5 ||
            !IsKeyword(tokens[0], "DROP") ||
            !IsKeyword(tokens[1], "INDEX") ||
            !IsKeyword(tokens[3], "ON"))
        {
            throw new ArgumentException("Syntax Error: usage DROP INDEX [ColName] ON [TableName]");
        }

        return new DropIndexResult
        {
            IndexName = tokens[2],
            TableName = tokens[4]
        };
    }

    // --- HELPERS ---

    private static ColumnDefinition ParseColumnFromTokens(List<string> tokens)
    {
        string fullStr = "";
        foreach (var t in tokens) fullStr += t + " ";

        ColumnDefinition def = new ColumnDefinition();

        int colonIdx = -1;
        for (int i = 0; i < tokens.Count; i++) if (tokens[i] == ":") { colonIdx = i; break; }

        if (colonIdx == -1) throw new ArgumentException($"Missing colon in column definition.");

        def.Name = tokens[0]; 

        string typeStr = tokens[colonIdx + 1];

        if (typeStr.ToLower() == "string")
        {
            if (colonIdx + 4 < tokens.Count && tokens[colonIdx + 2] == "(" && tokens[colonIdx + 4] == ")")
            {
                typeStr += "(" + tokens[colonIdx + 3] + ")";
            }
        }

        ParseColumnType(typeStr, def);

        for (int i = 0; i < tokens.Count; i++)
        {
            if (IsKeyword(tokens[i], "DEFAULT") && i + 1 < tokens.Count)
            {
                string val = tokens[i + 1];
                if (val.Length >= 2 && val[0] == '\'' && val[val.Length - 1] == '\'')
                    def.DefaultValue = StringHelper.Substring(val, 1, val.Length - 2);
                break;
            }
        }

        return def;
    }

    private static void ParseColumnType(string typeString, ColumnDefinition def)
    {
        string lower = StringHelper.ToLower(typeString);

        if (lower == "int") def.Type = ColumnType.INT;
        else if (lower == "date") def.Type = ColumnType.DATE;
        else if (StringHelper.StartsWith(lower, "string"))
        {
            def.Type = ColumnType.STRING;
            int start = StringHelper.IndexOf(lower, '(');
            int end = StringHelper.IndexOf(lower, ')');
            if (start != -1 && end != -1)
            {
                string num = StringHelper.Substring(lower, start + 1, end - start - 1);
                def.MaxStringLength = StringHelper.ParseInt(num);
            }
            else throw new ArgumentException("String type needs length: string(X)");
        }
        else throw new ArgumentException($"Unknown type: {typeString}");
    }

    private static List<string> Tokenize(string input)
    {
        List<string> tokens = new List<string>();
        string currentToken = "";
        bool inQuotes = false;

        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];

            if (c == '\'')
            {
                inQuotes = !inQuotes;
                currentToken += c;
            }
            else if (inQuotes)
            {
                currentToken += c;
            }
            else
            {
                if (char.IsWhiteSpace(c))
                {
                    if (currentToken.Length > 0)
                    {
                        tokens.Add(currentToken);
                        currentToken = "";
                    }
                }
                else if (c == ',' || c == '(' || c == ')' || c == ':')
                {
                    if (currentToken.Length > 0)
                    {
                        tokens.Add(currentToken);
                        currentToken = "";
                    }
                    tokens.Add(c.ToString());
                }
                else if (c == '<' || c == '>' || c == '=')
                {
                    if (currentToken.Length > 0)
                    {
                        tokens.Add(currentToken);
                        currentToken = "";
                    }

                    if (i + 1 < input.Length && input[i + 1] == '=')
                    {
                        tokens.Add(c.ToString() + "="); 
                        i++; 
                    }
                    else if (c == '<' && i + 1 < input.Length && input[i + 1] == '>')
                    {
                        tokens.Add("<>"); 
                        i++;
                    }
                    else
                    {
                        tokens.Add(c.ToString());
                    }
                }
                else
                {
                    currentToken += c;
                }
            }
        }
        if (currentToken.Length > 0) tokens.Add(currentToken);

        return tokens;
    }
    private static bool IsKeyword(string token, string keyword)
    {
        return StringHelper.Equals(StringHelper.ToUpper(token), keyword);
    }
}