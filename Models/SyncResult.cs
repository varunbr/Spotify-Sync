namespace Spotify_Sync.Models
{
    public class SyncResult
    {
        public string PlaylistName { get; set; } = string.Empty;
        public int TotalTracks { get; set; }
        public int FoundTracks { get; set; }
        public int MissingTracks => TotalTracks - FoundTracks;
        public List<SpotifyTrack> FoundTracksList { get; set; } = new List<SpotifyTrack>();
        public List<SpotifyTrack> MissingTracksList { get; set; } = new List<SpotifyTrack>();
        public string M3uFilePath { get; set; } = string.Empty;
        public DateTime SyncDateTime { get; set; } = DateTime.Now;
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
    }
}