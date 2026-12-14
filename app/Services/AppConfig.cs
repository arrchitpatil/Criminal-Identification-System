using MySqlConnector;

namespace CriminalId.App.Services;

/// <summary>Reads the same config.ini as the Python side (plus CIS_DB_* environment overrides).</summary>
public static class AppConfig
{
    private static readonly Dictionary<string, string> Db = Load();

    private static Dictionary<string, string> Load()
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["host"] = "127.0.0.1", ["port"] = "3306", ["user"] = "cis_app", ["password"] = "", ["name"] = "criminal_id"
        };
        var path = Path.Combine(AppPaths.Root, "config.ini");
        if (File.Exists(path))
        {
            string section = "";
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = StripComment(raw).Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("[") && line.EndsWith("]")) { section = line.Substring(1, line.Length - 2).ToLowerInvariant(); continue; }
                if (section != "database") continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                d[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
        }
        Override(d, "CIS_DB_HOST", "host"); Override(d, "CIS_DB_PORT", "port"); Override(d, "CIS_DB_USER", "user");
        Override(d, "CIS_DB_PASSWORD", "password"); Override(d, "CIS_DB_NAME", "name");
        return d;
    }

    // inline comments only count when preceded by whitespace (same rule as Python's configparser setup)
    private static string StripComment(string s)
    {
        if (s.TrimStart().StartsWith(";") || s.TrimStart().StartsWith("#")) return "";
        for (int i = 1; i < s.Length; i++)
            if ((s[i] == ';' || s[i] == '#') && char.IsWhiteSpace(s[i - 1])) return s.Substring(0, i);
        return s;
    }

    private static void Override(Dictionary<string, string> d, string env, string key)
    {
        var v = Environment.GetEnvironmentVariable(env);
        if (!string.IsNullOrEmpty(v)) d[key] = v;
    }

    public static string ConnectionString
    {
        get
        {
            var b = new MySqlConnectionStringBuilder
            {
                Server = Db["host"],
                Port = uint.TryParse(Db["port"], out var p) ? p : 3306u,
                UserID = Db["user"],
                Password = Db["password"],
                Database = Db["name"],
                CharacterSet = "utf8mb4",
                ConnectionTimeout = 8
            };
            return b.ConnectionString;
        }
    }
}
