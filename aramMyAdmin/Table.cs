using System;
using System.IO;
using System.Text;

namespace SimpleDb;

public sealed class Table
{
    private readonly string _path;
    private const int MaxNameBytes = 64;

    public Table(string name)
    {
        Directory.CreateDirectory("data");
        _path = Path.Combine("data", name + ".dat");
    }

    public void Insert(int id, DateTime birthDate, string name)
    {
        using var fs = new FileStream(_path, FileMode.Append, FileAccess.Write, FileShare.None);
        using var bw = new BinaryWriter(fs, Encoding.UTF8, leaveOpen: false);

        int dateInt = birthDate.Year * 10000 + birthDate.Month * 100 + birthDate.Day;
        var nameBytes = Encoding.UTF8.GetBytes(name);
        if (nameBytes.Length > MaxNameBytes)
            throw new ArgumentException($"Name too long (>{MaxNameBytes} bytes)");

        bw.Write(id);
        bw.Write(dateInt);
        bw.Write(nameBytes.Length);
        bw.Write(nameBytes);
    }

    public void ReadAll()
    {
        if (!File.Exists(_path)) { Console.WriteLine("No data file yet."); return; }

        using var fs = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var br = new BinaryReader(fs, Encoding.UTF8, leaveOpen: false);

        int row = 0;
        while (fs.Position < fs.Length)
        {
            row++;
            int id = br.ReadInt32();
            int dateInt = br.ReadInt32();
            int nameLen = br.ReadInt32();
            var nameBytes = br.ReadBytes(nameLen);
            string name = Encoding.UTF8.GetString(nameBytes);

            int y = dateInt / 10000, m = (dateInt / 100) % 100, d = dateInt % 100;
            Console.WriteLine($"{row,3}. ID={id}, Birth={d:D2}.{m:D2}.{y}, Name={name}");
        }
    }

    public void GetRow(int n)
    {
        if (!File.Exists(_path)) { Console.WriteLine("No data file yet."); return; }

        using var fs = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var br = new BinaryReader(fs, Encoding.UTF8, leaveOpen: false);

        int row = 0;
        while (fs.Position < fs.Length)
        {
            row++;
            int id = br.ReadInt32();
            int dateInt = br.ReadInt32();
            int nameLen = br.ReadInt32();
            var nameBytes = br.ReadBytes(nameLen);

            if (row == n)
            {
                string name = Encoding.UTF8.GetString(nameBytes);
                int y = dateInt / 10000, m = (dateInt / 100) % 100, d = dateInt % 100;
                Console.WriteLine($"ROW {n}: ID={id}, Birth={d:D2}.{m:D2}.{y}, Name={name}");
                return;
            }
        }
        Console.WriteLine($"Row {n} not found.");
    }
}
