using Spotify_Sync.Models;
using System.IO;

namespace Spotify_Sync.Services
{
    public class FileService
    {
        public List<string> ScanMp3Files(string folderPath)
        {
            try
            {
                if (!Directory.Exists(folderPath))
                {
                    return new List<string>();
                }

                return Directory.GetFiles(folderPath, "*.mp3", SearchOption.TopDirectoryOnly)
                    .Select(Path.GetFileNameWithoutExtension)
                    .Where(name => !string.IsNullOrEmpty(name))
                    .Cast<string>()
                    .ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error scanning MP3 files: {ex.Message}");
                return new List<string>();
            }
        }

        public async Task<bool> WriteM3uPlaylistAsync(string m3uFilePath, List<SpotifyTrack> foundTracks, string musicFolderPath, bool useRelativePaths = false)
        {
            try
            {
                var lines = new List<string> { "#EXTM3U" };

                foreach (var track in foundTracks)
                {
                    string filePath;
                    
                    if (useRelativePaths)
                    {
                        // Use relative path from M3U file location to music file
                        var musicFolderName = Path.GetFileName(musicFolderPath);
                        filePath = $"{musicFolderName}/{track.ExpectedFilename}.mp3";
                    }
                    else
                    {
                        // Use absolute path
                        filePath = Path.Combine(musicFolderPath, $"{track.ExpectedFilename}.mp3");
                    }
                    
                    lines.Add(filePath);
                }

                // Ensure directory exists
                var directory = Path.GetDirectoryName(m3uFilePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                await File.WriteAllLinesAsync(m3uFilePath, lines);
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error writing M3U file: {ex.Message}");
                return false;
            }
        }

        public async Task<List<string>> ReadM3uPlaylistAsync(string m3uFilePath)
        {
            try
            {
                if (!File.Exists(m3uFilePath))
                {
                    return new List<string>();
                }

                var lines = await File.ReadAllLinesAsync(m3uFilePath);
                // Return all non-empty lines that don't start with # (filter out #EXTM3U and other metadata)
                return lines.Where(line => !string.IsNullOrWhiteSpace(line) && !line.StartsWith("#")).ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error reading M3U file: {ex.Message}");
                return new List<string>();
            }
        }

        public SyncResult SyncPlaylist(List<SpotifyTrack> spotifyTracks, List<string> localMp3Files, string playlistName)
        {
            var result = new SyncResult
            {
                PlaylistName = playlistName,
                TotalTracks = spotifyTracks.Count
            };

            var foundTracks = new List<SpotifyTrack>();
            var missingTracks = new List<SpotifyTrack>();

            foreach (var track in spotifyTracks)
            {
                // Case-insensitive exact match
                var matchFound = localMp3Files.Any(mp3 => 
                    string.Equals(mp3, track.ExpectedFilename, StringComparison.OrdinalIgnoreCase));

                if (matchFound)
                {
                    foundTracks.Add(track);
                }
                else
                {
                    missingTracks.Add(track);
                }
            }

            result.FoundTracksList = foundTracks;
            result.MissingTracksList = missingTracks;
            result.FoundTracks = foundTracks.Count;
            result.Success = true;

            return result;
        }

        public bool ValidateM3uPath(string m3uFilePath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(m3uFilePath))
                {
                    return false;
                }

                var directory = Path.GetDirectoryName(m3uFilePath);
                if (string.IsNullOrEmpty(directory))
                {
                    return false;
                }

                var extension = Path.GetExtension(m3uFilePath);
                return string.Equals(extension, ".m3u", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public bool ValidateMusicFolderPath(string folderPath)
        {
            try
            {
                return !string.IsNullOrWhiteSpace(folderPath) && 
                       (Directory.Exists(folderPath) || Directory.Exists(Path.GetDirectoryName(folderPath)));
            }
            catch
            {
                return false;
            }
        }

        public string GetRelativePath(string filePath, string basePath)
        {
            try
            {
                var fileUri = new Uri(filePath);
                var baseUri = new Uri(basePath + Path.DirectorySeparatorChar);
                return Uri.UnescapeDataString(baseUri.MakeRelativeUri(fileUri).ToString())
                    .Replace('/', Path.DirectorySeparatorChar);
            }
            catch
            {
                return filePath;
            }
        }
    }
}