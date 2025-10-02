using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Spotify_Sync.Models;
using Spotify_Sync.Services;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Forms;

namespace Spotify_Sync.ViewModels
{
    public partial class AddMappingViewModel : ObservableObject
    {
        private readonly SpotifyService _spotifyService;
        private readonly MappingStore _mappingStore;
        private readonly FileService _fileService;

        [ObservableProperty]
        private string spotifyPlaylistUrl = string.Empty;

        [ObservableProperty]
        private string selectedPlaylistName = string.Empty;

        [ObservableProperty]
        private string selectedPlaylistId = string.Empty;

        [ObservableProperty]
        private string m3uFilePath = string.Empty;

        [ObservableProperty]
        private string languageFolderPath = string.Empty;

        [ObservableProperty]
        private bool autoSync = false;

        [ObservableProperty]
        private bool isLoading = false;

        [ObservableProperty]
        private string statusMessage = "Enter Spotify playlist URL or select from your playlists";

        [ObservableProperty]
        private ObservableCollection<SpotifyPlaylist> userPlaylists = new();

        [ObservableProperty]
        private SpotifyPlaylist? selectedUserPlaylist;

        [ObservableProperty]
        private bool createNewM3uFile = true;

        [ObservableProperty]
        private string newM3uFileName = string.Empty;

        public event EventHandler<bool>? MappingCompleted;

        public AddMappingViewModel(SpotifyService spotifyService, MappingStore mappingStore, FileService fileService)
        {
            _spotifyService = spotifyService;
            _mappingStore = mappingStore;
            _fileService = fileService;

            _ = LoadUserPlaylistsAsync();
        }

        private async Task LoadUserPlaylistsAsync()
        {
            try
            {
                IsLoading = true;
                StatusMessage = "Loading your playlists...";

                var playlists = await _spotifyService.GetPlaylistsAsync();
                UserPlaylists.Clear();
                foreach (var playlist in playlists)
                {
                    UserPlaylists.Add(playlist);
                }

                StatusMessage = $"Loaded {playlists.Count} playlists";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error loading playlists: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        partial void OnSelectedUserPlaylistChanged(SpotifyPlaylist? value)
        {
            if (value != null)
            {
                SelectedPlaylistId = value.Id;
                SelectedPlaylistName = value.Name;
                SpotifyPlaylistUrl = value.SpotifyUrl;
                
                // Auto-suggest M3U filename
                if (CreateNewM3uFile && string.IsNullOrEmpty(NewM3uFileName))
                {
                    NewM3uFileName = SanitizeFileName(value.Name);
                }
            }
        }

        partial void OnSpotifyPlaylistUrlChanged(string value)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    var playlistId = SpotifyService.ExtractPlaylistIdFromUrl(value);
                    if (!string.IsNullOrEmpty(playlistId) && playlistId != SelectedPlaylistId)
                    {
                        SelectedPlaylistId = playlistId;
                        // Clear playlist name - it will be fetched when validating
                        SelectedPlaylistName = string.Empty;
                        SelectedUserPlaylist = null;
                    }
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"Invalid playlist URL: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task ValidatePlaylistAsync()
        {
            if (string.IsNullOrWhiteSpace(SelectedPlaylistId))
            {
                StatusMessage = "Please enter a Spotify playlist URL or select a playlist";
                return;
            }

            try
            {
                IsLoading = true;
                StatusMessage = "Validating playlist...";

                var tracks = await _spotifyService.GetPlaylistTracksAsync(SelectedPlaylistId);
                if (tracks.Any())
                {
                    if (string.IsNullOrEmpty(SelectedPlaylistName))
                    {
                        // Try to get playlist name from user playlists
                        var userPlaylist = UserPlaylists.FirstOrDefault(p => p.Id == SelectedPlaylistId);
                        SelectedPlaylistName = userPlaylist?.Name ?? "Unknown Playlist";
                    }

                    StatusMessage = $"Valid playlist: {SelectedPlaylistName} ({tracks.Count} tracks)";

                    // Auto-suggest M3U filename if not set
                    if (CreateNewM3uFile && string.IsNullOrEmpty(NewM3uFileName))
                    {
                        NewM3uFileName = SanitizeFileName(SelectedPlaylistName);
                    }
                }
                else
                {
                    StatusMessage = "Playlist not found or has no tracks";
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error validating playlist: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private void BrowseM3uFile()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Select M3U Playlist File",
                Filter = "M3U Playlist Files (*.m3u)|*.m3u|All Files (*.*)|*.*",
                CheckFileExists = false
            };

            if (dialog.ShowDialog() == true)
            {
                M3uFilePath = dialog.FileName;
                CreateNewM3uFile = false;
            }
        }

        [RelayCommand]
        private void BrowseMusicFolder()
        {
            var dialog = new FolderBrowserDialog
            {
                Description = "Select Music Folder (Language Folder)",
                ShowNewFolderButton = true
            };

            if (dialog.ShowDialog() == DialogResult.OK)
            {
                LanguageFolderPath = dialog.SelectedPath;

                // Auto-suggest M3U path based on music folder
                if (CreateNewM3uFile && !string.IsNullOrEmpty(NewM3uFileName))
                {
                    var musicDir = Directory.GetParent(LanguageFolderPath)?.FullName;
                    if (!string.IsNullOrEmpty(musicDir))
                    {
                        M3uFilePath = Path.Combine(musicDir, $"{NewM3uFileName}.m3u");
                    }
                }
            }
        }

        [RelayCommand]
        private async Task SaveMappingAsync()
        {
            if (!ValidateInputs())
            {
                return;
            }

            try
            {
                IsLoading = true;
                StatusMessage = "Saving mapping...";

                // Determine final M3U file path
                var finalM3uPath = M3uFilePath;
                if (CreateNewM3uFile && !string.IsNullOrEmpty(NewM3uFileName) && !string.IsNullOrEmpty(LanguageFolderPath))
                {
                    var musicDir = Directory.GetParent(LanguageFolderPath)?.FullName;
                    if (!string.IsNullOrEmpty(musicDir))
                    {
                        finalM3uPath = Path.Combine(musicDir, $"{NewM3uFileName}.m3u");
                    }
                }

                var mapping = new PlaylistMapping
                {
                    SpotifyPlaylistId = SelectedPlaylistId,
                    SpotifyPlaylistName = SelectedPlaylistName,
                    M3uFilePath = finalM3uPath,
                    LanguageFolderPath = LanguageFolderPath,
                    AutoSync = AutoSync
                };

                var success = await _mappingStore.AddMappingAsync(mapping);
                if (success)
                {
                    StatusMessage = "Mapping saved successfully!";
                    MappingCompleted?.Invoke(this, true);
                }
                else
                {
                    StatusMessage = "Failed to save mapping";
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error saving mapping: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private void Cancel()
        {
            MappingCompleted?.Invoke(this, false);
        }

        private bool ValidateInputs()
        {
            if (string.IsNullOrWhiteSpace(SelectedPlaylistId))
            {
                StatusMessage = "Please enter a valid Spotify playlist URL";
                return false;
            }

            if (string.IsNullOrWhiteSpace(SelectedPlaylistName))
            {
                StatusMessage = "Please validate the playlist first";
                return false;
            }

            if (string.IsNullOrWhiteSpace(LanguageFolderPath) || !Directory.Exists(LanguageFolderPath))
            {
                StatusMessage = "Please select a valid music folder";
                return false;
            }

            if (CreateNewM3uFile)
            {
                if (string.IsNullOrWhiteSpace(NewM3uFileName))
                {
                    StatusMessage = "Please enter a name for the new M3U file";
                    return false;
                }
            }
            else
            {
                if (string.IsNullOrWhiteSpace(M3uFilePath) || !_fileService.ValidateM3uPath(M3uFilePath))
                {
                    StatusMessage = "Please select a valid M3U file path";
                    return false;
                }
            }

            // Check if mapping already exists
            if (_mappingStore.MappingExists(SelectedPlaylistId))
            {
                var result = System.Windows.MessageBox.Show($"A mapping for this playlist already exists. Do you want to update it?",
                    "Mapping Exists", MessageBoxButton.YesNo, MessageBoxImage.Question);
                
                if (result != MessageBoxResult.Yes)
                {
                    return false;
                }
            }

            return true;
        }

        private string SanitizeFileName(string fileName)
        {
            var invalidChars = Path.GetInvalidFileNameChars();
            var sanitized = string.Join("_", fileName.Split(invalidChars, StringSplitOptions.RemoveEmptyEntries));
            return sanitized.Trim();
        }
    }
}