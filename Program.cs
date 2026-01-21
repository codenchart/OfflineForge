using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

class Program
{
    private static readonly HttpClient httpClient = new HttpClient
    {
        Timeout = TimeSpan.FromSeconds(30)
    };

    static async Task Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        Console.Clear();

        Console.WriteLine(@"

  ____          _      _   _  ____ _                _   
 / ___|___   __| | ___| \ | |/ ___| |__   __ _ _ __| |_ 
| |   / _ \ / _` |/ _ \  \| | |   | '_ \ / _` | '__| __|
| |__| (_) | (_| |  __/ |\  | |___| | | | (_| | |  | |_ 
 \____\___/ \__,_|\___|_| \_|\____|_| |_|\__,_|_|   \__|

");
        Console.WriteLine("Welcome to OfflineForge!");
        Console.WriteLine();

        await Task.Delay(3000);
        Console.Clear();

        string currentDir = Directory.GetCurrentDirectory();
        Console.WriteLine("Search started in current directory:");
        Console.WriteLine(" " + currentDir);
        Console.WriteLine();

        var patterns = new[]
        {
            @"https?://[^""'\s)]+\.(js|css|woff2?|ttf|eot|svg|png|jpg|jpeg|gif|ico|map)(?:\?[^""'\s)]*)?",
            @"https?://(cdn\.jsdelivr\.net|cdnjs\.cloudflare\.com|unpkg\.com|ajax\.googleapis\.com|code\.jquery\.com|stackpath\.bootstrapcdn\.com|maxcdn\.bootstrapcdn\.com|fonts\.googleapis\.com|use\.fontawesome\.com|kit\.fontawesome\.com|bootswatch\.com|ajax\.aspnetcdn\.com)[^""'\s)]*",
            @"https?://[^""'\s)]+\.com/[^""'\s)]*?(font-awesome|bootstrap|jquery|popper|moment)[^""'\s)]*"
        };

        var regexes = patterns.Select(p => new Regex(p, RegexOptions.IgnoreCase | RegexOptions.Compiled)).ToList();
        var extensions = new[] { ".cshtml", ".razor", ".html", ".js", ".css", ".cs", ".json", ".csproj", ".config" };
        var results = new List<(string FilePath, int LineNumber, string Url)>();
        int fileCount = 0;
        int matchCount = 0;

        try
        {
            foreach (string ext in extensions)
            {
                var files = Directory.EnumerateFiles(currentDir, $"*{ext}", SearchOption.AllDirectories)
                                     .Where(f => !f.Contains(@"\bin\") && !f.Contains(@"\obj\") && !f.Contains(@"\.vs\") && !f.Contains(@"\.git\"));
                foreach (string file in files)
                {
                    fileCount++;
                    string[] lines;
                    try
                    {
                        lines = File.ReadAllLines(file);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error reading file: {file} → {ex.Message}");
                        continue;
                    }

                    for (int i = 0; i < lines.Length; i++)
                    {
                        string line = lines[i].Trim();
                        foreach (var regex in regexes)
                        {
                            var matches = regex.Matches(line);
                            foreach (Match m in matches)
                            {
                                string url = m.Value.TrimEnd('"', '\'', ')');
                                if (IsLikelyExternalCdnOrAsset(url))
                                {
                                    results.Add((file, i + 1, url));
                                    matchCount++;
                                }
                            }
                        }
                    }

                    if (matchCount > 0 && matchCount % 10 == 0)
                    {
                        Console.Write($"\rFiles scanned: {fileCount,-5} | Matches found: {matchCount,-4}");
                    }
                }
            }

            Console.WriteLine($"\n\nScan completed.");
            Console.WriteLine($"Files scanned: {fileCount}");
            Console.WriteLine($"External links found: {matchCount}\n");

            if (results.Count == 0)
            {
                Console.WriteLine("No suspicious external links found.");
            }
            else
            {
                var uniqueResults = results
                    .GroupBy(x => x.Url)
                    .Select(g => g.First())
                    .ToList();

                Console.WriteLine($"Unique external URLs to potentially download: {uniqueResults.Count}\n");

                foreach (var item in uniqueResults)
                {
                    Console.WriteLine($" {item.Url}");
                }

                Console.WriteLine("\nDo you want to download all these external files? (y/n): ");
                string answer = Console.ReadLine()?.Trim().ToLower();
                if (answer == "y" || answer == "yes")
                {
                    await DownloadAllFilesAsync(uniqueResults.Select(r => r.Url).ToList(), currentDir);
                }
                else
                {
                    Console.WriteLine("Download skipped.");
                }

                string outputFile = Path.Combine(currentDir, "OfflineForge_Report.txt");
                SaveReport(outputFile, uniqueResults, fileCount, matchCount);
                Console.WriteLine($"\nReport saved to: {outputFile}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("\nGeneral program error:");
            Console.WriteLine(ex);
        }

        Console.WriteLine("\nPress any key to exit...");
        Console.ReadKey(true);
    }

    private static bool IsLikelyExternalCdnOrAsset(string url)
    {
        string lower = url.ToLowerInvariant();
        if (lower.Contains("cdn") || lower.Contains("cdnjs") || lower.Contains("jsdelivr") ||
            lower.Contains("unpkg") || lower.Contains("googleapis") || lower.Contains("jquery.com") ||
            lower.Contains("stackpath") || lower.Contains("maxcdn") || lower.Contains("fontawesome") ||
            lower.Contains("bootstrapcdn"))
        {
            return true;
        }
        if (url.Length < 20) return false;
        return lower.EndsWith(".js") || lower.EndsWith(".css") || lower.EndsWith(".woff") ||
               lower.EndsWith(".woff2") || lower.EndsWith(".ttf") || lower.EndsWith(".eot") ||
               lower.EndsWith(".svg");
    }

    private static async Task DownloadAllFilesAsync(List<string> urls, string projectRoot)
    {
        string outputRoot = Path.Combine(projectRoot, "OfflineForge_Downloads");
        Directory.CreateDirectory(outputRoot);
        Console.WriteLine($"\nDownloading to: {outputRoot}\n");

        int success = 0;
        int failed = 0;

        foreach (string url in urls)
        {
            try
            {
                string relativePath = GetCleanRelativePath(url);
                string fullPath = Path.Combine(outputRoot, relativePath);
                string? dir = Path.GetDirectoryName(fullPath);
                if (dir != null) Directory.CreateDirectory(dir);

                Console.Write($"Downloading {url} ... ");
                using var response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();
                await using var fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None);
                await response.Content.CopyToAsync(fs);
                Console.WriteLine("OK");
                success++;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"FAILED → {ex.Message}");
                failed++;
            }
        }

        Console.WriteLine($"\nDownload finished:");
        Console.WriteLine($" Successful: {success}");
        Console.WriteLine($" Failed: {failed}");
    }

    private static string GetCleanRelativePath(string url)
    {
        try
        {
            var uri = new Uri(url);
            string path = uri.AbsolutePath.TrimStart('/');
            int queryIndex = path.IndexOf('?');
            if (queryIndex >= 0) path = path.Substring(0, queryIndex);

            path = path.Replace("+", "/")
                       .Replace("%2B", "/")
                       .Replace("@", "/@")
                       .Replace("%40", "/@");

            if (string.IsNullOrWhiteSpace(path) || path == "/")
                return "unknown-file-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".bin";

            return path;
        }
        catch
        {
            return "invalid-url-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".bin";
        }
    }

    private static void SaveReport(string path, List<(string FilePath, int LineNumber, string Url)> results, int fileCount, int matchCount)
    {
        using var sw = new StreamWriter(path, false, Encoding.UTF8);
        sw.WriteLine("OfflineForge - External Links Report");
        sw.WriteLine("====================================");
        sw.WriteLine($"Date: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sw.WriteLine($"Project folder: {Directory.GetCurrentDirectory()}");
        sw.WriteLine($"Files scanned: {fileCount}");
        sw.WriteLine($"Unique external URLs found: {results.Count}");
        sw.WriteLine();
        sw.WriteLine();
        foreach (var item in results)
        {
            sw.WriteLine($"{item.Url}");
            sw.WriteLine($" Found in: {item.FilePath} (line {item.LineNumber})");
            sw.WriteLine();
        }
        sw.WriteLine("\nEnd of report");
    }
}