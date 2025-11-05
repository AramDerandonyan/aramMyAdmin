using System;
using System.Globalization;

namespace SimpleDb;

class Program
{
    static void Main()
    {
        Console.WriteLine("SimpleDB (binary). Commands: insert, read, get, exit");
        var t = new Table("Sample");

        while (true)
        {
            Console.Write("> ");
            var line = Console.ReadLine();
            if (line is null) break;
            if (line.Equals("exit", StringComparison.OrdinalIgnoreCase)) break;

            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) continue;

            try
            {
                switch (parts[0].ToLowerInvariant())
                {
                    case "insert":
                        // insert <id> <yyyy-mm-dd> <name>
                        if (parts.Length < 4) { Console.WriteLine("Usage: insert <id> <yyyy-mm-dd> <name>"); break; }
                        int id = int.Parse(parts[1]);
                        var dt = DateTime.ParseExact(parts[2], "yyyy-MM-dd", CultureInfo.InvariantCulture);
                        var name = parts[3];
                        t.Insert(id, dt, name);
                        Console.WriteLine("1 row inserted.");
                        break;

                    case "read":
                        t.ReadAll();
                        break;

                    case "get":
                        // get <n>
                        if (parts.Length < 2) { Console.WriteLine("Usage: get <n>"); break; }
                        int n = int.Parse(parts[1]);
                        t.GetRow(n);
                        break;

                    default:
                        Console.WriteLine("Unknown command.");
                        break;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("ERR: " + ex.Message);
            }
        }
    }
}
