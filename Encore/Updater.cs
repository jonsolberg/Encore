using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Encore;

/// <summary>Checks GitHub releases and replaces the running exe with the new one.</summary>
public static class Updater
{
    public const string Repo = "jonsolberg/Encore";
    public const string RepoUrl = "https://github.com/" + Repo;
    public const string KofiUrl = "https://ko-fi.com/jonsolberg";
    const string AssetName = "Encore.exe";

    public sealed record Release(Version Version, string PageUrl, string? ExeUrl);

    public static Version Current
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
            return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
        }
    }

    public static string CurrentText => Current.ToString(3);

    static HttpClient Http()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd($"Encore/{CurrentText}");
        return h;
    }

    /// <summary>The latest release if it's newer than this build, otherwise null. Throws on network errors.</summary>
    public static async Task<Release?> CheckAsync()
    {
        using var http = Http();
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        var json = await http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest");
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var v)) return null;
        v = new Version(v.Major, v.Minor, Math.Max(0, v.Build));

        string? exe = null;
        if (root.TryGetProperty("assets", out var assets))
            foreach (var a in assets.EnumerateArray())
                if (string.Equals(a.GetProperty("name").GetString(), AssetName, StringComparison.OrdinalIgnoreCase))
                    exe = a.GetProperty("browser_download_url").GetString();

        var page = root.TryGetProperty("html_url", out var u) ? u.GetString() ?? RepoUrl : RepoUrl;
        return v > Current ? new Release(v, page, exe) : null;
    }

    /// <summary>Downloads the new exe, then a small script swaps it in and restarts Encore.</summary>
    public static async Task InstallAsync(Release r, IProgress<double> progress)
    {
        if (r.ExeUrl == null)
        {
            OpenUrl(r.PageUrl);
            return;
        }

        var exe = Environment.ProcessPath ?? throw new InvalidOperationException("No process path");
        var tmp = Path.Combine(Path.GetTempPath(), "Encore-update");
        Directory.CreateDirectory(tmp);
        var newExe = Path.Combine(tmp, AssetName);

        using (var http = Http())
        using (var resp = await http.GetAsync(r.ExeUrl, HttpCompletionOption.ResponseHeadersRead))
        {
            resp.EnsureSuccessStatusCode();
            long total = resp.Content.Headers.ContentLength ?? -1;
            await using var src = await resp.Content.ReadAsStreamAsync();
            await using var dst = File.Create(newExe);
            var buf = new byte[81920];
            long done = 0;
            int n;
            while ((n = await src.ReadAsync(buf)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n));
                done += n;
                if (total > 0) progress.Report((double)done / total);
            }
        }

        // Sanity check before we let it replace anything: a real Windows exe of a plausible size.
        var info = new FileInfo(newExe);
        using (var fs = File.OpenRead(newExe))
        {
            if (info.Length < 1_000_000 || fs.ReadByte() != 'M' || fs.ReadByte() != 'Z')
                throw new InvalidDataException("Downloaded file is not a Windows program");
        }

        // A small PowerShell script swaps the files once Encore has exited, then starts it again.
        // Paths and the process id are passed as arguments, never written into the script.
        var script = Path.Combine(tmp, "update.ps1");
        File.WriteAllText(script, SwapScript, new UTF8Encoding(true));

        var psi = new ProcessStartInfo("powershell.exe")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden",
                                  "-File", script, "-ProcessId", Environment.ProcessId.ToString(),
                                  "-OldPath", exe, "-NewPath", newExe })
            psi.ArgumentList.Add(a);
        if (Process.Start(psi) == null) throw new InvalidOperationException("Could not start the updater");
    }

    const string SwapScript = """
        param([int]$ProcessId, [string]$OldPath, [string]$NewPath)
        $log = Join-Path (Split-Path -LiteralPath $NewPath) 'update.log'
        function Log([string]$m) { Add-Content -LiteralPath $log -Value ("{0:yyyy-MM-dd HH:mm:ss} {1}" -f (Get-Date), $m) }
        Log "Updating $OldPath"
        try { Wait-Process -Id $ProcessId -Timeout 30 -ErrorAction Stop } catch { }
        $backup = "$OldPath.old"
        $ok = $false
        for ($i = 1; $i -le 40 -and -not $ok; $i++) {
            try {
                if (Test-Path -LiteralPath $backup) { Remove-Item -LiteralPath $backup -Force -ErrorAction Stop }
                Move-Item -LiteralPath $OldPath -Destination $backup -Force -ErrorAction Stop
                try {
                    Move-Item -LiteralPath $NewPath -Destination $OldPath -Force -ErrorAction Stop
                    $ok = $true
                } catch {
                    Move-Item -LiteralPath $backup -Destination $OldPath -Force
                    throw
                }
            } catch {
                Log "Attempt $i failed: $($_.Exception.Message)"
                Start-Sleep -Milliseconds 500
            }
        }
        if ($ok) {
            Log 'Updated'
            Start-Process -FilePath $OldPath -ArgumentList '--updated'
            Start-Sleep -Seconds 3
            Remove-Item -LiteralPath $backup -Force -ErrorAction SilentlyContinue
        } else {
            Log 'Gave up, starting the old version'
            Start-Process -FilePath $OldPath -ArgumentList '--update-failed'
        }
        """;

    public static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }
}
