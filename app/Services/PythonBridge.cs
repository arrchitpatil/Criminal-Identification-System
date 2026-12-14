using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace CriminalId.App.Services;

public sealed class CliResult
{
    public bool Ok { get; set; }
    public string Error { get; set; }
    public JsonElement Json { get; set; }
    public bool HasJson { get; set; }
}

/// <summary>Runs python/face_cli.py. Results are JSON lines on stdout; the last JSON object is the result.</summary>
public static class PythonBridge
{
    public static string Q(string s) => "\"" + (s ?? "").Replace("\"", "\\\"") + "\"";

    private static ProcessStartInfo Psi(string args)
    {
        var psi = new ProcessStartInfo
        {
            FileName = AppPaths.Python,
            Arguments = Q(AppPaths.Cli) + " " + args,
            WorkingDirectory = AppPaths.Root,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        psi.Environment["PYTHONIOENCODING"] = "utf-8";
        psi.Environment["PYTHONUTF8"] = "1";
        return psi;
    }

    public static async Task<CliResult> RunAsync(string args, int timeoutMs = 120_000)
    {
        try
        {
            using var p = Process.Start(Psi(args));
            if (p == null) return new CliResult { Error = "Could not start Python." };
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEndAsync();
            using var cts = new CancellationTokenSource(timeoutMs);
            try { await p.WaitForExitAsync(cts.Token); }
            catch (OperationCanceledException)
            {
                try { p.Kill(true); } catch { }
                return new CliResult { Error = "The Python engine timed out." };
            }
            string output = await stdout, err = await stderr;
            string last = output.Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.StartsWith("{"));
            if (last == null)
                return new CliResult { Error = string.IsNullOrWhiteSpace(err) ? "The Python engine returned no result." : Tail(err) };
            using var doc = JsonDocument.Parse(last);
            var root = doc.RootElement.Clone();
            bool ok = !root.TryGetProperty("ok", out var okEl) || okEl.ValueKind != JsonValueKind.False;
            string error = null;
            if (!ok && root.TryGetProperty("error", out var e)) error = e.GetString();
            return new CliResult { Ok = ok, Error = error, Json = root, HasJson = true };
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return new CliResult { Error = "Python was not found. Install Python 3.10+ and run setup.bat (or set CIS_PYTHON)." };
        }
        catch (Exception ex)
        {
            return new CliResult { Error = ex.Message };
        }
    }

    /// <summary>Starts a long-running command (live camera) and forwards each JSON line to onEvent (on a worker thread).</summary>
    public static Process StartStreaming(string args, Action<JsonElement> onEvent, Action<string> onError, Action onExit)
    {
        var p = new Process { StartInfo = Psi(args), EnableRaisingEvents = true };
        p.OutputDataReceived += (s, e) =>
        {
            if (string.IsNullOrWhiteSpace(e.Data) || !e.Data.TrimStart().StartsWith("{")) return;
            try { using var doc = JsonDocument.Parse(e.Data); onEvent(doc.RootElement.Clone()); } catch { }
        };
        var errBuf = new StringBuilder();
        p.ErrorDataReceived += (s, e) => { if (e.Data != null) errBuf.AppendLine(e.Data); };
        p.Exited += (s, e) =>
        {
            if (errBuf.Length > 0 && p.ExitCode != 0) onError?.Invoke(Tail(errBuf.ToString()));
            onExit?.Invoke();
        };
        p.Start();
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        return p;
    }

    /// <summary>Fire-and-forget (e.g. interactive matplotlib window or camera enrolment window).</summary>
    public static void StartDetached(string args)
    {
        var psi = Psi(args);
        psi.RedirectStandardOutput = false;
        psi.RedirectStandardError = false;
        psi.StandardOutputEncoding = null;
        psi.StandardErrorEncoding = null;
        Process.Start(psi);
    }

    private static string Tail(string s)
    {
        s = s.Trim();
        var lines = s.Split('\n');
        return string.Join("\n", lines.Skip(Math.Max(0, lines.Length - 6))).Trim();
    }
}
