using System;
using System.IO;

namespace aramMyAdmin;

class Program
{
    static void Main(string[] args)
    {
        Console.WriteLine("Welcome to aramMyAdmin! Type EXIT to quit.");

        var commandManager = new CommandManager();

        while (true)
        {
            Console.Write("aramMyadmin >");
            string commandLine = Console.ReadLine();

            //TODO: Handle null input

            if (commandLine.ToUpper() == "EXIT") break;

            try
            {
                commandManager.ExecuteCommand(commandLine);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
            }
        }
    }
}