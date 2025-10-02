using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Spotify_Sync.Models;
using Spotify_Sync.Services;
using Spotify_Sync.Views;
using System.Collections.ObjectModel;
using System.Windows;

namespace Spotify_Sync.ViewModels
{
    public partial class MainViewModel : ObservableObject
    {
        private readonly SpotifyService _spotifyService;
        private readonly MappingStore _mappingStore;
        private readonly FileService _fileService;
        private readonly ConfigurationService _configurationService;

        [ObservableProperty]
        private ObservableCollection<PlaylistMapping> mappings = new();

        [ObservableProperty]
        private PlaylistMapping? selectedMapping;

        [ObservableProperty]
        private bool isAuthenticated;

        [ObservableProperty]
        private bool isLoading;

        [ObservableProperty]
        private string statusMessage = "Ready";

        public MainViewModel()
        {
            _spotifyService = new SpotifyService();
            _mappingStore = new MappingStore();
            _fileService = new FileService();
            _configurationService = new ConfigurationService();

            _ = InitializeAsync();
        }

        private async Task InitializeAsync()
        {
            IsLoading = true;
            StatusMessage = "Initializing...";

            try
            {
                // Check configuration first
                var setupInfo = await _spotifyService.GetSetupInformationAsync();
                if (setupInfo.Contains("Configuration error"))
                {
                    StatusMessage = "Configuration required - Click 'Setup' to configure Spotify Client ID";
                }
                else
                {
                    // Try to authenticate automatically
                    StatusMessage = "Attempting automatic authentication...";
                    try
                    {
                        var authSuccess = await _spotifyService.AuthenticateAsync();
                        IsAuthenticated = authSuccess;
                        
                        if (authSuccess)
                        {
                            StatusMessage = "Successfully authenticated with Spotify";
                        }
                        else
                        {
                            StatusMessage = "Authentication required - Click 'Authenticate' to log in to Spotify";
                        }
                    }
                    catch (Exception authEx)
                    {
                        // Don't show error for automatic authentication failure
                        IsAuthenticated = false;
                        StatusMessage = "Authentication required - Click 'Authenticate' to log in to Spotify";
                        Console.WriteLine($"Automatic authentication failed: {authEx.Message}");
                    }
                }

                // Load existing mappings
                StatusMessage = "Loading mappings...";
                var mappings = await _mappingStore.LoadMappingsAsync();
                Mappings.Clear();
                foreach (var mapping in mappings)
                {
                    Mappings.Add(mapping);
                }

                // Auto-sync if authenticated and there are auto-sync mappings
                if (IsAuthenticated)
                {
                    var autoSyncMappings = _mappingStore.GetAutoSyncMappings();
                    if (autoSyncMappings.Any())
                    {
                        StatusMessage = $"Auto-syncing {autoSyncMappings.Count} playlist(s)...";
                        foreach (var mapping in autoSyncMappings)
                        {
                            await SyncMappingAsync(mapping);
                        }
                    }
                }

                // Set final status message
                if (IsAuthenticated)
                {
                    StatusMessage = Mappings.Any() ? "Ready" : "Ready - Click 'Add Mapping' to get started";
                }
                else if (setupInfo.Contains("Configuration error"))
                {
                    StatusMessage = "Configuration required - Click 'Setup' to configure";
                }
                else
                {
                    StatusMessage = "Click 'Authenticate' to connect to Spotify";
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error initializing: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task AuthenticateSpotifyAsync()
        {
            IsLoading = true;
            StatusMessage = "Authenticating with Spotify...";

            try
            {
                var success = await _spotifyService.AuthenticateAsync();
                IsAuthenticated = success;
                StatusMessage = success ? "Successfully authenticated with Spotify" : "Failed to authenticate with Spotify";
                
                if (!success)
                {
                    var setupInfo = await _spotifyService.GetSetupInformationAsync();
                    if (setupInfo.Contains("Configuration error"))
                    {
                        StatusMessage = "Configuration error - Click 'Setup' to configure Spotify Client ID";
                    }
                    else
                    {
                        StatusMessage = "Authentication failed - Check your Spotify app redirect URI settings";
                    }
                }
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("HTTPS authentication failed"))
            {
                // Handle HTTPS-specific errors with detailed guidance
                var result = System.Windows.MessageBox.Show(
                    ex.Message + "\n\nWould you like to open the setup guide?",
                    "HTTPS Authentication Issue",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (result == MessageBoxResult.Yes)
                {
                    await OpenConfigurationAsync();
                }
                
                StatusMessage = "Authentication failed - HTTPS issue. Click 'Setup' for help.";
                IsAuthenticated = false;
            }
            catch (Exception ex) when (ex.Message.Contains("INVALID_CLIENT") || ex.Message.Contains("redirect URI"))
            {
                // Handle redirect URI errors specifically
                var result = System.Windows.MessageBox.Show(
                    "INVALID_CLIENT Error: Redirect URI mismatch detected.\n\n" +
                    "This usually means:\n" +
                    "1. Your Spotify app redirect URI doesn't match your config.json\n" +
                    "2. There might be typos or extra spaces\n" +
                    "3. You need to wait a few minutes for Spotify changes to take effect\n\n" +
                    "Would you like to open the setup guide to fix this?",
                    "Redirect URI Configuration Issue",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (result == MessageBoxResult.Yes)
                {
                    await OpenConfigurationAsync();
                }
                
                StatusMessage = "Authentication failed - Redirect URI mismatch. Click 'Setup' to fix.";
                IsAuthenticated = false;
            }
            catch (Exception ex)
            {
                StatusMessage = $"Authentication error: {ex.Message}";
                IsAuthenticated = false;
                
                if (ex.Message.Contains("Configuration error"))
                {
                    StatusMessage = "Configuration required - Click 'Setup' button to configure Spotify Client ID";
                }
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task OpenConfigurationAsync()
        {
            try
            {
                var setupInfo = await _spotifyService.GetSetupInformationAsync();
                
                var result = System.Windows.MessageBox.Show(
                    $"{setupInfo}\n\nWould you like to open the configuration file now?",
                    "Spotify Configuration Setup",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Information);

                if (result == MessageBoxResult.Yes)
                {
                    _spotifyService.OpenConfigurationFile();
                    StatusMessage = "Configuration file opened. Please restart the application after making changes.";
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error opening configuration: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task AddMappingAsync()
        {
            if (!IsAuthenticated)
            {
                // Try to authenticate first
                await AuthenticateSpotifyAsync();
                if (!IsAuthenticated)
                {
                    System.Windows.MessageBox.Show("Please authenticate with Spotify first.", "Authentication Required", 
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }

            var addMappingWindow = new AddMappingWindow();
            var viewModel = new AddMappingViewModel(_spotifyService, _mappingStore, _fileService);
            addMappingWindow.DataContext = viewModel;

            if (addMappingWindow.ShowDialog() == true)
            {
                // Refresh mappings
                var mappings = await _mappingStore.LoadMappingsAsync();
                Mappings.Clear();
                foreach (var mapping in mappings)
                {
                    Mappings.Add(mapping);
                }
                StatusMessage = "Mapping added successfully";
            }
        }

        [RelayCommand]
        private async Task SyncSelectedAsync()
        {
            if (SelectedMapping == null)
            {
                System.Windows.MessageBox.Show("Please select a mapping to sync.", "No Selection", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!IsAuthenticated)
            {
                // Try to authenticate first
                await AuthenticateSpotifyAsync();
                if (!IsAuthenticated)
                {
                    System.Windows.MessageBox.Show("Please authenticate with Spotify first.", "Authentication Required", 
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }

            await SyncMappingAsync(SelectedMapping);
        }

        [RelayCommand]
        private async Task SyncAllAsync()
        {
            if (!Mappings.Any())
            {
                System.Windows.MessageBox.Show("No mappings to sync.", "No Mappings", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!IsAuthenticated)
            {
                // Try to authenticate first
                await AuthenticateSpotifyAsync();
                if (!IsAuthenticated)
                {
                    System.Windows.MessageBox.Show("Please authenticate with Spotify first.", "Authentication Required", 
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }

            IsLoading = true;
            var totalMappings = Mappings.Count;
            var syncedCount = 0;

            try
            {
                foreach (var mapping in Mappings)
                {
                    StatusMessage = $"Syncing {mapping.SpotifyPlaylistName} ({++syncedCount}/{totalMappings})...";
                    await SyncMappingAsync(mapping);
                }

                StatusMessage = $"Successfully synced {syncedCount} playlist(s)";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error during sync: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task ViewPlaylistDetailsAsync()
        {
            if (SelectedMapping == null)
            {
                System.Windows.MessageBox.Show("Please select a mapping to view details.", "No Selection", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!IsAuthenticated)
            {
                // Try to authenticate first
                await AuthenticateSpotifyAsync();
                if (!IsAuthenticated)
                {
                    System.Windows.MessageBox.Show("Please authenticate with Spotify first.", "Authentication Required", 
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }

            var detailWindow = new PlaylistDetailWindow();
            var viewModel = new PlaylistDetailViewModel(_spotifyService, _mappingStore, _fileService, 
                _configurationService, SelectedMapping);
            detailWindow.DataContext = viewModel;
            detailWindow.Show();
        }

        [RelayCommand]
        private async Task PlaylistDoubleClickAsync()
        {
            // Same logic as ViewPlaylistDetailsAsync but triggered by double-click
            await ViewPlaylistDetailsAsync();
        }

        [RelayCommand]
        private async Task RemoveMappingAsync()
        {
            if (SelectedMapping == null)
            {
                System.Windows.MessageBox.Show("Please select a mapping to remove.", "No Selection", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var result = System.Windows.MessageBox.Show($"Are you sure you want to remove the mapping for '{SelectedMapping.SpotifyPlaylistName}'?", 
                "Confirm Removal", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    await _mappingStore.RemoveMappingAsync(SelectedMapping.SpotifyPlaylistId);
                    Mappings.Remove(SelectedMapping);
                    SelectedMapping = null;
                    StatusMessage = "Mapping removed successfully";
                }
                catch (Exception ex)
                {
                    StatusMessage = $"Error removing mapping: {ex.Message}";
                }
            }
        }

        [RelayCommand]
        private void ToggleAutoSync()
        {
            if (SelectedMapping == null) return;

            try
            {
                SelectedMapping.AutoSync = !SelectedMapping.AutoSync;
                // Note: In a real implementation, you'd want to save this change to persistent storage
                StatusMessage = $"Auto-sync {(SelectedMapping.AutoSync ? "enabled" : "disabled")} for {SelectedMapping.SpotifyPlaylistName}";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error updating auto-sync: {ex.Message}";
            }
        }

        private async Task SyncMappingAsync(PlaylistMapping mapping)
        {
            try
            {
                StatusMessage = $"Syncing {mapping.SpotifyPlaylistName}...";

                // Get Spotify tracks
                var spotifyTracks = await _spotifyService.GetPlaylistTracksAsync(mapping.SpotifyPlaylistId);
                if (!spotifyTracks.Any())
                {
                    StatusMessage = $"No tracks found for {mapping.SpotifyPlaylistName}";
                    return;
                }

                // Get local MP3 files
                var localMp3Files = _fileService.ScanMp3Files(mapping.LanguageFolderPath);

                // Sync and get results
                var syncResult = _fileService.SyncPlaylist(spotifyTracks, localMp3Files, mapping.SpotifyPlaylistName);
                syncResult.M3uFilePath = mapping.M3uFilePath;

                // Get configuration to determine path type
                var config = await _configurationService.GetConfigurationAsync();

                // Write M3U playlist using configuration preference
                await _fileService.WriteM3uPlaylistAsync(mapping.M3uFilePath, syncResult.FoundTracksList, 
                    mapping.LanguageFolderPath, useRelativePaths: config.UseRelativePathsInM3u);

                StatusMessage = $"Synced {mapping.SpotifyPlaylistName}: {syncResult.FoundTracks}/{syncResult.TotalTracks} tracks found";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error syncing {mapping.SpotifyPlaylistName}: {ex.Message}";
            }
        }
    }
}