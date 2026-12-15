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

        var script = Path.Combine(tmp, "update.cmd");
        var sb = new StringBuilder();
        sb.AppendLine("@echo off");
        sb.AppendLine("chcp 65001 >nul");
        sb.AppendLine("set tries=0");
        sb.AppendLine(":wait");
        sb.AppendLine("timeout /t 1 /nobreak >nul");
        sb.AppendLine($"move /y \"{newExe}\" \"{exe}\" >nul 2>&1");
        sb.AppendLine("if not errorlevel 1 goto done");
        sb.AppendLine("set /a tries+=1");
        sb.AppendLine("if %tries% lss 30 goto wait");
        sb.AppendLine(":done");
        sb.AppendLine($"start \"\" \"{exe}\"");
        sb.AppendLine("(goto) 2>nul & del \"%~f0\"");
        File.WriteAllText(script, sb.ToString(), new UTF8Encoding(false));

        Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"{script}\"")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Hidden,
        });
    }

    public static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }
}
