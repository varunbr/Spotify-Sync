using Newtonsoft.Json;

namespace Spotify_Sync.Models
{
    public class AppConfiguration
    {
        [JsonProperty("spotifyClientId")]
        public string SpotifyClientId { get; set; } = string.Empty;

        [JsonProperty("redirectUri")]
        public string RedirectUri { get; set; } = "https://localhost:5000/callback";

        [JsonProperty("timeoutMs")]
        public int TimeoutMs { get; set; } = 60000;

        /// <summary>
        /// Creates a default configuration with placeholder values
        /// </summary>
        public static AppConfiguration CreateDefault()
        {
            return new AppConfiguration
            {
                SpotifyClientId = "YOUR_SPOTIFY_CLIENT_ID_HERE",
                RedirectUri = "https://localhost:5000/callback",
                TimeoutMs = 60000
            };
        }

        /// <summary>
        /// Validates if the configuration has all required values
        /// </summary>
        public bool IsValid()
        {
            return !string.IsNullOrEmpty(SpotifyClientId) && 
                   SpotifyClientId != "YOUR_SPOTIFY_CLIENT_ID_HERE" &&
                   !string.IsNullOrEmpty(RedirectUri);
        }
    }
}