using Newtonsoft.Json;
using Spotify_Sync.Models;
using System.IO;

namespace Spotify_Sync.Services
{
    public class MappingStore
    {
        private readonly string _mappingsFilePath;
        private List<PlaylistMapping> _mappings;

        public MappingStore()
        {
            var appDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SpotifyLocalSync");
            Directory.CreateDirectory(appDataPath);
            _mappingsFilePath = Path.Combine(appDataPath, "mappings.json");
            _mappings = new List<PlaylistMapping>();
        }

        public async Task<List<PlaylistMapping>> LoadMappingsAsync()
        {
            try
            {
                if (!File.Exists(_mappingsFilePath))
                {
                    _mappings = new List<PlaylistMapping>();
                    return _mappings;
                }

                var json = await File.ReadAllTextAsync(_mappingsFilePath);
                _mappings = JsonConvert.DeserializeObject<List<PlaylistMapping>>(json) ?? new List<PlaylistMapping>();
                return _mappings;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading mappings: {ex.Message}");
                _mappings = new List<PlaylistMapping>();
                return _mappings;
            }
        }

        public async Task<bool> SaveMappingsAsync()
        {
            try
            {
                var json = JsonConvert.SerializeObject(_mappings, Formatting.Indented);
                await File.WriteAllTextAsync(_mappingsFilePath, json);
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error saving mappings: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> AddMappingAsync(PlaylistMapping mapping)
        {
            try
            {
                // Check if mapping already exists
                var existingMapping = _mappings.FirstOrDefault(m => m.SpotifyPlaylistId == mapping.SpotifyPlaylistId);
                if (existingMapping != null)
                {
                    // Update existing mapping
                    existingMapping.SpotifyPlaylistName = mapping.SpotifyPlaylistName;
                    existingMapping.M3uFilePath = mapping.M3uFilePath;
                    existingMapping.LanguageFolderPath = mapping.LanguageFolderPath;
                    existingMapping.AutoSync = mapping.AutoSync;
                }
                else
                {
                    // Add new mapping
                    _mappings.Add(mapping);
                }

                return await SaveMappingsAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error adding mapping: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> RemoveMappingAsync(string spotifyPlaylistId)
        {
            try
            {
                var mapping = _mappings.FirstOrDefault(m => m.SpotifyPlaylistId == spotifyPlaylistId);
                if (mapping != null)
                {
                    _mappings.Remove(mapping);
                    return await SaveMappingsAsync();
                }
                return true; // Nothing to remove
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error removing mapping: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> UpdateMappingAsync(PlaylistMapping mapping)
        {
            try
            {
                var existingMapping = _mappings.FirstOrDefault(m => m.SpotifyPlaylistId == mapping.SpotifyPlaylistId);
                if (existingMapping != null)
                {
                    existingMapping.SpotifyPlaylistName = mapping.SpotifyPlaylistName;
                    existingMapping.M3uFilePath = mapping.M3uFilePath;
                    existingMapping.LanguageFolderPath = mapping.LanguageFolderPath;
                    existingMapping.AutoSync = mapping.AutoSync;
                    return await SaveMappingsAsync();
                }
                return false; // Mapping not found
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating mapping: {ex.Message}");
                return false;
            }
        }

        public PlaylistMapping? GetMapping(string spotifyPlaylistId)
        {
            return _mappings.FirstOrDefault(m => m.SpotifyPlaylistId == spotifyPlaylistId);
        }

        public List<PlaylistMapping> GetAllMappings()
        {
            return new List<PlaylistMapping>(_mappings);
        }

        public List<PlaylistMapping> GetAutoSyncMappings()
        {
            return _mappings.Where(m => m.AutoSync).ToList();
        }

        public bool MappingExists(string spotifyPlaylistId)
        {
            return _mappings.Any(m => m.SpotifyPlaylistId == spotifyPlaylistId);
        }

        public bool ValidateMapping(PlaylistMapping mapping)
        {
            return !string.IsNullOrWhiteSpace(mapping.SpotifyPlaylistId) &&
                   !string.IsNullOrWhiteSpace(mapping.SpotifyPlaylistName) &&
                   !string.IsNullOrWhiteSpace(mapping.M3uFilePath) &&
                   !string.IsNullOrWhiteSpace(mapping.LanguageFolderPath);
        }
    }
}