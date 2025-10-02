using Newtonsoft.Json;

namespace Spotify_Sync.Models
{
    public class SpotifyPlaylist
    {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;

        [JsonProperty("description")]
        public string Description { get; set; } = string.Empty;

        [JsonProperty("external_urls")]
        public Dictionary<string, string> ExternalUrls { get; set; } = new Dictionary<string, string>();

        [JsonIgnore]
        public string SpotifyUrl => ExternalUrls.TryGetValue("spotify", out var url) ? url : string.Empty;

        [JsonProperty("tracks")]
        public SpotifyPlaylistTracks Tracks { get; set; } = new SpotifyPlaylistTracks();
    }

    public class SpotifyPlaylistTracks
    {
        [JsonProperty("total")]
        public int Total { get; set; }
    }
}