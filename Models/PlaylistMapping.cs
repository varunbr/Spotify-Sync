using Newtonsoft.Json;
using System.IO;

namespace Spotify_Sync.Models
{
    public class PlaylistMapping
    {
        [JsonProperty("spotifyPlaylistId")]
        public string SpotifyPlaylistId { get; set; } = string.Empty;

        [JsonProperty("spotifyPlaylistName")]
        public string SpotifyPlaylistName { get; set; } = string.Empty;

        [JsonProperty("m3uFilePath")]
        public string M3uFilePath { get; set; } = string.Empty;

        [JsonProperty("languageFolderPath")]
        public string LanguageFolderPath { get; set; } = string.Empty;

        [JsonProperty("autoSync")]
        public bool AutoSync { get; set; } = false;

        [JsonIgnore]
        public string M3uFileName 
        { 
            get => Path.GetFileName(M3uFilePath); 
            set { } // Add empty setter to prevent binding exceptions
        }

        [JsonIgnore]
        public string LanguageFolderName 
        { 
            get => Path.GetFileName(LanguageFolderPath); 
            set { } // Add empty setter to prevent binding exceptions
        }
    }
}