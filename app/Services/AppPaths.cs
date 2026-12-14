namespace CriminalId.App.Services;

/// <summary>Locates the project root (the folder that contains python/face_cli.py) and the Python interpreter.</summary>
public static class AppPaths
{
    public static string Root { get; } = FindRoot();
    public static string Cli => Path.Combine(Root, "python", "face_cli.py");
    public static string ChartsDir => Path.Combine(Root, "output", "charts");

    public static string Python
    {
        get
        {
            var env = Environment.GetEnvironmentVariable("CIS_PYTHON");
            if (!string.IsNullOrWhiteSpace(env)) return env;
            var venv = Path.Combine(Root, ".venv", "Scripts", "python.exe");
            if (File.Exists(venv)) return venv;
            var venvUnix = Path.Combine(Root, ".venv", "bin", "python");
            return File.Exists(venvUnix) ? venvUnix : "python";
        }
    }

    /// <summary>Asset lookup: next to the exe first (copied at build), then the project's assets folder.</summary>
    public static string Asset(string relative)
    {
        var a = Path.Combine(AppContext.BaseDirectory, "assets", relative);
        if (File.Exists(a)) return a;
        return Path.Combine(Root, "assets", relative);
    }

    public static string Resolve(string relativeToRoot)
    {
        if (string.IsNullOrWhiteSpace(relativeToRoot)) return null;
        return Path.IsPathRooted(relativeToRoot)
            ? relativeToRoot
            : Path.Combine(Root, relativeToRoot.Replace('/', Path.DirectorySeparatorChar));
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "python", "face_cli.py"))) return dir.FullName;
            dir = dir.Parent;
        }
        return Directory.GetCurrentDirectory();
    }
}
