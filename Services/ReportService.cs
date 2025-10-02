using Spotify_Sync.Models;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace Spotify_Sync.Services
{
    public class ReportService
    {
        public async Task<string> GenerateHtmlReportAsync(SyncResult syncResult, string musicFolderPath)
        {
            try
            {
                var musicFolderName = Path.GetFileName(musicFolderPath);
                var reportsFolder = Path.Combine(Path.GetDirectoryName(musicFolderPath) ?? "", "Reports");
                Directory.CreateDirectory(reportsFolder);

                var reportFileName = $"{SanitizeFileName(syncResult.PlaylistName)}_Report_{DateTime.Now:yyyyMMdd_HHmmss}.html";
                var reportPath = Path.Combine(reportsFolder, reportFileName);

                var html = GenerateHtmlContent(syncResult, musicFolderName);
                await File.WriteAllTextAsync(reportPath, html, Encoding.UTF8);

                return reportPath;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error generating HTML report: {ex.Message}");
                return string.Empty;
            }
        }

        public bool OpenReportInBrowser(string reportPath)
        {
            try
            {
                if (!File.Exists(reportPath))
                {
                    return false;
                }

                Process.Start(new ProcessStartInfo
                {
                    FileName = reportPath,
                    UseShellExecute = true
                });

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error opening report in browser: {ex.Message}");
                return false;
            }
        }

        private string GenerateHtmlContent(SyncResult syncResult, string musicFolderName)
        {
            var html = new StringBuilder();

            html.AppendLine("<!DOCTYPE html>");
            html.AppendLine("<html lang=\"en\">");
            html.AppendLine("<head>");
            html.AppendLine("    <meta charset=\"UTF-8\">");
            html.AppendLine("    <meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">");
            html.AppendLine($"    <title>Sync Report - {syncResult.PlaylistName}</title>");
            html.AppendLine("    <style>");
            html.AppendLine(GetCssStyles());
            html.AppendLine("    </style>");
            html.AppendLine("</head>");
            html.AppendLine("<body>");
            
            // Header
            html.AppendLine("    <div class=\"container\">");
            html.AppendLine("        <header>");
            html.AppendLine($"            <h1>Spotify Sync Report</h1>");
            html.AppendLine($"            <h2>{syncResult.PlaylistName}</h2>");
            html.AppendLine($"            <p class=\"sync-info\">Generated on {syncResult.SyncDateTime:MMMM dd, yyyy 'at' hh:mm tt}</p>");
            html.AppendLine("        </header>");

            // Summary
            html.AppendLine("        <section class=\"summary\">");
            html.AppendLine("            <h3>Sync Summary</h3>");
            html.AppendLine("            <div class=\"stats\">");
            html.AppendLine($"                <div class=\"stat-item\"><span class=\"label\">Total Tracks:</span> <span class=\"value\">{syncResult.TotalTracks}</span></div>");
            html.AppendLine($"                <div class=\"stat-item found\"><span class=\"label\">Found:</span> <span class=\"value\">{syncResult.FoundTracks}</span></div>");
            html.AppendLine($"                <div class=\"stat-item missing\"><span class=\"label\">Missing:</span> <span class=\"value\">{syncResult.MissingTracks}</span></div>");
            html.AppendLine($"                <div class=\"stat-item\"><span class=\"label\">Success Rate:</span> <span class=\"value\">{(syncResult.TotalTracks > 0 ? (double)syncResult.FoundTracks / syncResult.TotalTracks * 100 : 0):F1}%</span></div>");
            html.AppendLine("            </div>");
            html.AppendLine("        </section>");

            // Missing tracks table
            if (syncResult.MissingTracksList.Any())
            {
                html.AppendLine("        <section class=\"missing-tracks\">");
                html.AppendLine("            <h3>Missing Tracks</h3>");
                html.AppendLine("            <table>");
                html.AppendLine("                <thead>");
                html.AppendLine("                    <tr>");
                html.AppendLine("                        <th>Track Name</th>");
                html.AppendLine("                        <th>Artist(s)</th>");
                html.AppendLine("                        <th>Expected Filename</th>");
                html.AppendLine("                        <th>Spotify Link</th>");
                html.AppendLine("                    </tr>");
                html.AppendLine("                </thead>");
                html.AppendLine("                <tbody>");

                foreach (var track in syncResult.MissingTracksList)
                {
                    html.AppendLine("                    <tr>");
                    html.AppendLine($"                        <td>{System.Net.WebUtility.HtmlEncode(track.Name)}</td>");
                    html.AppendLine($"                        <td>{System.Net.WebUtility.HtmlEncode(track.ArtistNames)}</td>");
                    html.AppendLine($"                        <td><code>{System.Net.WebUtility.HtmlEncode(track.ExpectedFilename)}.mp3</code></td>");
                    html.AppendLine($"                        <td><a href=\"{track.SpotifyUrl}\" target=\"_blank\" class=\"spotify-link\">Open in Spotify</a></td>");
                    html.AppendLine("                    </tr>");
                }

                html.AppendLine("                </tbody>");
                html.AppendLine("            </table>");
                html.AppendLine("        </section>");
            }

            // Found tracks section
            if (syncResult.FoundTracksList.Any())
            {
                html.AppendLine("        <section class=\"found-tracks\">");
                html.AppendLine("            <h3>Found Tracks</h3>");
                html.AppendLine("            <table>");
                html.AppendLine("                <thead>");
                html.AppendLine("                    <tr>");
                html.AppendLine("                        <th>Track Name</th>");
                html.AppendLine("                        <th>Artist(s)</th>");
                html.AppendLine("                        <th>Local File</th>");
                html.AppendLine("                        <th>Spotify Link</th>");
                html.AppendLine("                    </tr>");
                html.AppendLine("                </thead>");
                html.AppendLine("                <tbody>");

                foreach (var track in syncResult.FoundTracksList.Take(10)) // Show first 10 found tracks
                {
                    html.AppendLine("                    <tr>");
                    html.AppendLine($"                        <td>{System.Net.WebUtility.HtmlEncode(track.Name)}</td>");
                    html.AppendLine($"                        <td>{System.Net.WebUtility.HtmlEncode(track.ArtistNames)}</td>");
                    html.AppendLine($"                        <td><code>{musicFolderName}/{System.Net.WebUtility.HtmlEncode(track.ExpectedFilename)}.mp3</code></td>");
                    html.AppendLine($"                        <td><a href=\"{track.SpotifyUrl}\" target=\"_blank\" class=\"spotify-link\">Open in Spotify</a></td>");
                    html.AppendLine("                    </tr>");
                }

                if (syncResult.FoundTracksList.Count > 10)
                {
                    html.AppendLine($"                    <tr><td colspan=\"4\" class=\"more-info\">... and {syncResult.FoundTracksList.Count - 10} more tracks</td></tr>");
                }

                html.AppendLine("                </tbody>");
                html.AppendLine("            </table>");
                html.AppendLine("        </section>");
            }

            html.AppendLine("        <footer>");
            html.AppendLine("            <p>Generated by Spotify Sync Application</p>");
            html.AppendLine("        </footer>");
            html.AppendLine("    </div>");
            html.AppendLine("</body>");
            html.AppendLine("</html>");

            return html.ToString();
        }

        private string GetCssStyles()
        {
            return @"
        * {
            margin: 0;
            padding: 0;
            box-sizing: border-box;
        }

        body {
            font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Oxygen, Ubuntu, Cantarell, sans-serif;
            line-height: 1.6;
            color: #333;
            background-color: #f5f5f5;
        }

        .container {
            max-width: 1200px;
            margin: 0 auto;
            background: white;
            min-height: 100vh;
        }

        header {
            background: linear-gradient(135deg, #1db954 0%, #1ed760 100%);
            color: white;
            padding: 2rem;
            text-align: center;
        }

        header h1 {
            font-size: 2.5rem;
            margin-bottom: 0.5rem;
        }

        header h2 {
            font-size: 1.5rem;
            font-weight: 300;
            margin-bottom: 0.5rem;
        }

        .sync-info {
            opacity: 0.9;
            font-size: 0.9rem;
        }

        section {
            padding: 2rem;
        }

        h3 {
            color: #1db954;
            margin-bottom: 1rem;
            font-size: 1.5rem;
        }

        .summary {
            background: #f8f9fa;
            border-bottom: 1px solid #e9ecef;
        }

        .stats {
            display: grid;
            grid-template-columns: repeat(auto-fit, minmax(200px, 1fr));
            gap: 1rem;
        }

        .stat-item {
            background: white;
            padding: 1rem;
            border-radius: 8px;
            box-shadow: 0 2px 4px rgba(0,0,0,0.1);
            display: flex;
            justify-content: space-between;
            align-items: center;
        }

        .stat-item.found {
            border-left: 4px solid #28a745;
        }

        .stat-item.missing {
            border-left: 4px solid #dc3545;
        }

        .label {
            font-weight: 600;
            color: #666;
        }

        .value {
            font-size: 1.2rem;
            font-weight: bold;
            color: #333;
        }

        table {
            width: 100%;
            border-collapse: collapse;
            margin-top: 1rem;
            background: white;
            border-radius: 8px;
            overflow: hidden;
            box-shadow: 0 2px 8px rgba(0,0,0,0.1);
        }

        th, td {
            padding: 1rem;
            text-align: left;
            border-bottom: 1px solid #e9ecef;
        }

        th {
            background: #f8f9fa;
            font-weight: 600;
            color: #495057;
        }

        tr:hover {
            background: #f8f9fa;
        }

        .spotify-link {
            background: #1db954;
            color: white;
            padding: 0.5rem 1rem;
            border-radius: 20px;
            text-decoration: none;
            font-size: 0.9rem;
            font-weight: 500;
            transition: background 0.2s;
        }

        .spotify-link:hover {
            background: #1ed760;
        }

        code {
            background: #f1f3f4;
            padding: 0.25rem 0.5rem;
            border-radius: 4px;
            font-family: 'Courier New', monospace;
            font-size: 0.9rem;
        }

        .more-info {
            text-align: center;
            font-style: italic;
            color: #666;
        }

        footer {
            background: #f8f9fa;
            text-align: center;
            padding: 1rem;
            color: #666;
            border-top: 1px solid #e9ecef;
        }

        .missing-tracks {
            border-bottom: 1px solid #e9ecef;
        }

        @media (max-width: 768px) {
            .container {
                margin: 0;
            }
            
            header {
                padding: 1rem;
            }
            
            header h1 {
                font-size: 2rem;
            }
            
            section {
                padding: 1rem;
            }
            
            .stats {
                grid-template-columns: 1fr;
            }
            
            th, td {
                padding: 0.5rem;
                font-size: 0.9rem;
            }
            
            table {
                font-size: 0.8rem;
            }
        }";
        }

        private string SanitizeFileName(string fileName)
        {
            var invalidChars = Path.GetInvalidFileNameChars();
            var sanitized = string.Join("_", fileName.Split(invalidChars, StringSplitOptions.RemoveEmptyEntries));
            return sanitized.Trim();
        }
    }
}