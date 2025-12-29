using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using System.IO;
using System;
using System.Collections.Generic;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.UseDefaultFiles(); // Serves index.html
app.UseStaticFiles();  // Serves CSS/JS

// Initialize your Database Engine
var dbManager = new CommandManager();

// --- THE API ENDPOINT ---
// This is where the frontend sends the engine command
app.MapPost("/api/execute", async (HttpRequest request) =>
{
    var reader = new StreamReader(request.Body);
    var jsonBody = await reader.ReadToEndAsync();

    // Manual JSON parsing to avoid dependencies
    // Expects: { "command": "TABLEINFO Students" }
    string command = "";
    string cmdKey = "\"command\":";
    int cmdIdx = StringHelper.IndexOf(jsonBody, cmdKey);

    if (cmdIdx != -1)
    {
        string temp = StringHelper.Substring(jsonBody, cmdIdx + cmdKey.Length, jsonBody.Length - (cmdIdx + cmdKey.Length));
        temp = StringHelper.Trim(temp);
        if (StringHelper.StartsWith(temp, "\"")) temp = StringHelper.Substring(temp, 1, temp.Length - 1);
        int endQuote = StringHelper.IndexOf(temp, '"');
        if (endQuote != -1) command = StringHelper.Substring(temp, 0, endQuote);
    }

    var response = new ApiResponse();

    try
    {
        string upper = StringHelper.ToUpper(command);

        if (StringHelper.StartsWith(upper, "SELECT"))
        {
            var selectRes = CommandParser.ParseSelect(command);
            var data = dbManager.HandleSelect(selectRes);

            response.Success = true;
            response.IsSelect = true;
            response.Columns = data.ColumnNames;
            response.Rows = data.Rows;
            response.Message = data.Message;
        }
        else
        {
            // Capture Console Output for INSERT/DELETE/CREATE
            var writer = new StringWriter();
            var originalOut = Console.Out;
            Console.SetOut(writer);

            // --- ДОБАВЕТЕ ТАЗИ ПРОВЕРКА ТУК ---
            if (StringHelper.StartsWith(upper, "CHECKDB"))
            {
                dbManager.HandleCheckIntegrity(command);
            }
            // -----------------------------------
            else if (StringHelper.StartsWith(upper, "INSERT")) dbManager.HandleInsert(CommandParser.ParseInsert(command));
            else if (StringHelper.StartsWith(upper, "CREATE TABLE")) dbManager.HandleCreateTable(CommandParser.ParseCreateTable(command));
            else if (StringHelper.StartsWith(upper, "DELETE")) dbManager.HandleDelete(CommandParser.ParseDelete(command));
            else if (StringHelper.StartsWith(upper, "DROP TABLE")) dbManager.HandleDrop(CommandParser.ParseDrop(command));
            else if (StringHelper.StartsWith(upper, "CREATE INDEX")) dbManager.HandleCreateIndex(CommandParser.ParseCreateIndex(command));
            else if (StringHelper.StartsWith(upper, "TABLEINFO")) dbManager.HandleTableInfo(CommandParser.ParseTableInfo(command));

            response.Success = true;
            response.Message = writer.ToString(); // Сега текстът от CHECKDB ще влезе тук
            Console.SetOut(originalOut);
        }
    }
    catch (Exception ex)
    {
        response.Success = false;
        response.Message = "Error: " + ex.Message;
    }

    return response;
});

app.MapGet("/api/tables", () =>
{
    return dbManager.GetTableNames();
});

app.Run();

// Helper for JSON Response
class ApiResponse
{
    public bool Success { get; set; }
    public bool IsSelect { get; set; }
    public List<string> Columns { get; set; }
    public List<string[]> Rows { get; set; }
    public string Message { get; set; }
}