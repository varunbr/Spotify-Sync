using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Spotify_Sync.Models;
using Spotify_Sync.Services;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace Spotify_Sync.ViewModels
{
    public partial class PlaylistDetailViewModel : ObservableObject
    {
        private readonly SpotifyService _spotifyService;
        private readonly MappingStore _mappingStore;
        private readonly FileService _fileService;
        private readonly ReportService _reportService;
        private readonly ConfigurationService _configurationService;

        [ObservableProperty]
        private PlaylistMapping mapping;

        [ObservableProperty]
        private SyncResult? lastSyncResult;

        [ObservableProperty]
        private ObservableCollection<SpotifyTrack> missingTracks = new();

        [ObservableProperty]
        private ObservableCollection<SpotifyTrack> foundTracks = new();

        [ObservableProperty]
        private bool isLoading = false;

        [ObservableProperty]
        private string statusMessage = "Ready";

        [ObservableProperty]
        private int totalTracks;

        [ObservableProperty]
        private int foundTracksCount;

        [ObservableProperty]
        private int missingTracksCount;

        [ObservableProperty]
        private double successRate;

        [ObservableProperty]
        private string lastSyncTime = "Never";

        public PlaylistDetailViewModel(SpotifyService spotifyService, MappingStore mappingStore, 
            FileService fileService, ConfigurationService configurationService, PlaylistMapping mapping)
        {
            _spotifyService = spotifyService;
            _mappingStore = mappingStore;
            _fileService = fileService;
            _reportService = new ReportService();
            _configurationService = configurationService;
            Mapping = mapping;

            _ = InitializeAsync();
        }

        private async Task InitializeAsync()
        {
            StatusMessage = "Loading playlist details...";
            await SyncPlaylistAsync();
        }

        [RelayCommand]
        private async Task SyncPlaylistAsync()
        {
            try
            {
                IsLoading = true;
                StatusMessage = "Syncing playlist...";

                // Get Spotify tracks
                var spotifyTracks = await _spotifyService.GetPlaylistTracksAsync(Mapping.SpotifyPlaylistId);
                if (!spotifyTracks.Any())
                {
                    StatusMessage = "No tracks found in playlist";
                    return;
                }

                // Get local MP3 files
                var localMp3Files = _fileService.ScanMp3Files(Mapping.LanguageFolderPath);

                // Sync and get results
                var syncResult = _fileService.SyncPlaylist(spotifyTracks, localMp3Files, Mapping.SpotifyPlaylistName);
                syncResult.M3uFilePath = Mapping.M3uFilePath;

                // Get configuration to determine path type
                var config = await _configurationService.GetConfigurationAsync();

                // Write M3U playlist using configuration preference
                await _fileService.WriteM3uPlaylistAsync(Mapping.M3uFilePath, syncResult.FoundTracksList, 
                    Mapping.LanguageFolderPath, useRelativePaths: config.UseRelativePathsInM3u);

                // Update UI
                LastSyncResult = syncResult;
                UpdateSyncStats();

                MissingTracks.Clear();
                foreach (var track in syncResult.MissingTracksList)
                {
                    MissingTracks.Add(track);
                }

                FoundTracks.Clear();
                foreach (var track in syncResult.FoundTracksList)
                {
                    FoundTracks.Add(track);
                }

                LastSyncTime = DateTime.Now.ToString("MMM dd, yyyy hh:mm tt");
                StatusMessage = $"Sync completed: {syncResult.FoundTracks}/{syncResult.TotalTracks} tracks found";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error syncing playlist: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task ToggleAutoSyncAsync()
        {
            try
            {
                Mapping.AutoSync = !Mapping.AutoSync;
                await _mappingStore.UpdateMappingAsync(Mapping);
                StatusMessage = $"Auto-sync {(Mapping.AutoSync ? "enabled" : "disabled")}";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error updating auto-sync: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task ExportReportAsync()
        {
            if (LastSyncResult == null)
            {
                System.Windows.MessageBox.Show("Please sync the playlist first to generate a report.", "No Sync Data", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                IsLoading = true;
                StatusMessage = "Generating report...";

                var reportPath = await _reportService.GenerateHtmlReportAsync(LastSyncResult, Mapping.LanguageFolderPath);
                
                if (!string.IsNullOrEmpty(reportPath))
                {
                    StatusMessage = $"Report generated: {reportPath}";
                    
                    var result = System.Windows.MessageBox.Show($"Report generated successfully!\n\nLocation: {reportPath}\n\nWould you like to open it in your browser?",
                        "Report Generated", MessageBoxButton.YesNo, MessageBoxImage.Information);
                    
                    if (result == MessageBoxResult.Yes)
                    {
                        _reportService.OpenReportInBrowser(reportPath);
                    }
                }
                else
                {
                    StatusMessage = "Failed to generate report";
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error generating report: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private void OpenSpotifyPlaylist()
        {
            try
            {
                var url = $"https://open.spotify.com/playlist/{Mapping.SpotifyPlaylistId}";
                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error opening Spotify playlist: {ex.Message}";
            }
        }

        [RelayCommand]
        private void OpenMusicFolder()
        {
            try
            {
                if (Directory.Exists(Mapping.LanguageFolderPath))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "explorer.exe",
                        Arguments = Mapping.LanguageFolderPath,
                        UseShellExecute = true
                    });
                }
                else
                {
                    StatusMessage = "Music folder does not exist";
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error opening music folder: {ex.Message}";
            }
        }

        [RelayCommand]
        private void OpenM3uFile()
        {
            try
            {
                if (File.Exists(Mapping.M3uFilePath))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = Mapping.M3uFilePath,
                        UseShellExecute = true
                    });
                }
                else
                {
                    StatusMessage = "M3U file does not exist. Sync the playlist first.";
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error opening M3U file: {ex.Message}";
            }
        }

        [RelayCommand]
        private void OpenSpotifyTrack(SpotifyTrack track)
        {
            try
            {
                if (!string.IsNullOrEmpty(track.SpotifyUrl))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = track.SpotifyUrl,
                        UseShellExecute = true
                    });
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error opening Spotify track: {ex.Message}";
            }
        }

        [RelayCommand]
        private void CopyTrackName(SpotifyTrack track)
        {
            try
            {
                System.Windows.Clipboard.SetText(track.ExpectedFilename);
                StatusMessage = $"Copied '{track.ExpectedFilename}' to clipboard";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error copying track name: {ex.Message}";
            }
        }

        [RelayCommand]
        private void SearchTrackOnline(SpotifyTrack track)
        {
            try
            {
                var searchQuery = Uri.EscapeDataString($"{track.ArtistNames} {track.Name}");
                var searchUrl = $"https://www.google.com/search?q={searchQuery}";
                
                Process.Start(new ProcessStartInfo
                {
                    FileName = searchUrl,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error searching for track: {ex.Message}";
            }
        }

        private void UpdateSyncStats()
        {
            if (LastSyncResult != null)
            {
                TotalTracks = LastSyncResult.TotalTracks;
                FoundTracksCount = LastSyncResult.FoundTracks;
                MissingTracksCount = LastSyncResult.MissingTracks;
                SuccessRate = TotalTracks > 0 ? (double)FoundTracksCount / TotalTracks * 100 : 0;
            }
            else
            {
                TotalTracks = 0;
                FoundTracksCount = 0;
                MissingTracksCount = 0;
                SuccessRate = 0;
            }
        }
    }
}