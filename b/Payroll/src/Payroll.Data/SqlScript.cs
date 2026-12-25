using System.Reflection;

namespace Payroll.Data;

// Reads a .sql file built into this assembly (see Payroll.Data.csproj) and
// splits it into batches at each GO line - GO is not T-SQL, so SQL Server
// must be sent one batch at a time.
public static class SqlScript
{
    public static List<string> Batches(string fileName)
    {
        Assembly assembly = typeof(SqlScript).Assembly;
        string resource = assembly.GetManifestResourceNames()
            .Single(n => n.EndsWith("." + fileName, StringComparison.Ordinal));
        using Stream stream = assembly.GetManifestResourceStream(resource)!;
        using StreamReader reader = new(stream);
        List<string> batches = [];
        List<string> current = [];
        foreach (string line in reader.ReadToEnd().Split('\n'))
        {
            if (line.Trim() == "GO")
            {
                AddIfNotEmpty(batches, current);
                current = [];
                continue;
            }
            current.Add(line.TrimEnd('\r'));
        }
        AddIfNotEmpty(batches, current);
        return batches;
    }

    private static void AddIfNotEmpty(List<string> batches, List<string> lines)
    {
        // A batch of nothing but comments is not sent
        bool hasSql = lines.Select(l => l.Trim())
            .Any(l => l != "" && !l.StartsWith("--"));
        if (hasSql)
        {
            batches.Add(string.Join('\n', lines).Trim());
        }
    }
}
