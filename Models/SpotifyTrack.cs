using Newtonsoft.Json;
using System.IO;

namespace Spotify_Sync.Models
{
    public class SpotifyTrack
    {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;

        [JsonProperty("artists")]
        public List<SpotifyArtist> Artists { get; set; } = new List<SpotifyArtist>();

        [JsonProperty("external_urls")]
        public Dictionary<string, string> ExternalUrls { get; set; } = new Dictionary<string, string>();

        [JsonIgnore]
        public string SpotifyUrl => ExternalUrls.TryGetValue("spotify", out var url) ? url : string.Empty;

        [JsonIgnore]
        public string ArtistNames => string.Join(", ", Artists.Select(a => a.Name));

        [JsonIgnore]
        public string FileName => $"{Name}.mp3";

        [JsonIgnore]
        public string ExpectedFilename => SanitizeFileName(Name);

        private static string SanitizeFileName(string name)
        {
            var invalidChars = Path.GetInvalidFileNameChars();
            var sanitized = string.Join("", name.Split(invalidChars, StringSplitOptions.RemoveEmptyEntries));
            return sanitized.Trim();
        }
    }

    public class SpotifyArtist
    {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;
    }
}