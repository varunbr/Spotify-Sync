using Spotify_Sync.Models;
using SpotifyAPI.Web;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;

namespace Spotify_Sync.Services
{
    public class SpotifyService
    {
        private const string ClientId = "YOUR_SPOTIFY_CLIENT_ID"; // Replace with your Spotify Client ID
        private const string RedirectUri = "http://localhost:5000/callback";
        private const int TimeoutMs = 60000; // 60 seconds timeout
        
        private SpotifyClient? _spotify;
        private string? _accessToken;
        private string? _refreshToken;
        private DateTime _tokenExpiry;

        public bool IsAuthenticated => _spotify != null && !string.IsNullOrEmpty(_accessToken) && DateTime.Now < _tokenExpiry;

        public async Task<bool> AuthenticateAsync()
        {
            try
            {
                // Check if we have valid stored tokens
                if (await LoadStoredTokensAsync())
                {
                    return true;
                }

                // Generate PKCE parameters
                var codeVerifier = GenerateCodeVerifier();
                var codeChallenge = GenerateCodeChallenge(codeVerifier);

                // Build authorization URL
                var authUrl = $"https://accounts.spotify.com/authorize?" +
                    $"client_id={ClientId}&" +
                    $"response_type=code&" +
                    $"redirect_uri={Uri.EscapeDataString(RedirectUri)}&" +
                    $"code_challenge_method=S256&" +
                    $"code_challenge={codeChallenge}&" +
                    $"scope=playlist-read-private%20playlist-read-collaborative";

                // Start local server to listen for callback
                var authCode = await GetAuthorizationCodeAsync(authUrl);
                
                if (string.IsNullOrEmpty(authCode))
                {
                    return false;
                }

                // Exchange authorization code for tokens
                return await ExchangeAuthorizationCodeAsync(authCode, codeVerifier);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Authentication failed: {ex.Message}");
                return false;
            }
        }

        public async Task<List<SpotifyPlaylist>> GetPlaylistsAsync()
        {
            if (!IsAuthenticated)
            {
                throw new InvalidOperationException("Not authenticated. Call AuthenticateAsync first.");
            }

            try
            {
                var playlists = new List<SpotifyPlaylist>();
                
                // Get current user's playlists
                var response = await _spotify!.Playlists.CurrentUsers();
                
                if (response.Items != null)
                {
                    foreach (var playlist in response.Items)
                    {
                        playlists.Add(new SpotifyPlaylist
                        {
                            Id = playlist.Id ?? string.Empty,
                            Name = playlist.Name ?? string.Empty,
                            Description = playlist.Description ?? string.Empty,
                            ExternalUrls = playlist.ExternalUrls?.ToDictionary(kv => kv.Key, kv => kv.Value) ?? new Dictionary<string, string>(),
                            Tracks = new SpotifyPlaylistTracks { Total = playlist.Tracks?.Total ?? 0 }
                        });
                    }
                }

                return playlists;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to get playlists: {ex.Message}");
                return new List<SpotifyPlaylist>();
            }
        }

        public async Task<List<SpotifyTrack>> GetPlaylistTracksAsync(string playlistId)
        {
            if (!IsAuthenticated)
            {
                throw new InvalidOperationException("Not authenticated. Call AuthenticateAsync first.");
            }

            try
            {
                var tracks = new List<SpotifyTrack>();
                
                var response = await _spotify!.Playlists.GetItems(playlistId);
                
                if (response.Items != null)
                {
                    foreach (var item in response.Items)
                    {
                        if (item.Track is FullTrack track)
                        {
                            tracks.Add(new SpotifyTrack
                            {
                                Id = track.Id ?? string.Empty,
                                Name = track.Name ?? string.Empty,
                                Artists = track.Artists?.Select(a => new SpotifyArtist
                                {
                                    Id = a.Id ?? string.Empty,
                                    Name = a.Name ?? string.Empty
                                }).ToList() ?? new List<SpotifyArtist>(),
                                ExternalUrls = track.ExternalUrls?.ToDictionary(kv => kv.Key, kv => kv.Value) ?? new Dictionary<string, string>()
                            });
                        }
                    }
                }

                return tracks;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to get playlist tracks: {ex.Message}");
                return new List<SpotifyTrack>();
            }
        }

        public static string ExtractPlaylistIdFromUrl(string url)
        {
            try
            {
                // Handle different Spotify URL formats
                if (url.Contains("open.spotify.com"))
                {
                    var uri = new Uri(url);
                    var parts = uri.AbsolutePath.Split('/');
                    var playlistIndex = Array.IndexOf(parts, "playlist");
                    if (playlistIndex >= 0 && playlistIndex + 1 < parts.Length)
                    {
                        return parts[playlistIndex + 1].Split('?')[0];
                    }
                }
                else if (url.StartsWith("spotify:playlist:"))
                {
                    return url.Replace("spotify:playlist:", "");
                }
                
                return url; // Assume it's already an ID
            }
            catch
            {
                return url; // Return as-is if parsing fails
            }
        }

        private async Task<string> GetAuthorizationCodeAsync(string authUrl)
        {
            var listener = new HttpListener();
            listener.Prefixes.Add("http://localhost:5000/");
            listener.Start();

            // Open browser
            Process.Start(new ProcessStartInfo
            {
                FileName = authUrl,
                UseShellExecute = true
            });

            var tcs = new TaskCompletionSource<string>();
            
            // Set timeout
            var timeoutTask = Task.Delay(TimeoutMs);
            
            listener.BeginGetContext(async (result) =>
            {
                try
                {
                    var context = listener.EndGetContext(result);
                    var request = context.Request;
                    var response = context.Response;

                    var code = request.QueryString["code"];
                    var error = request.QueryString["error"];

                    // Send response to browser
                    var responseString = error != null 
                        ? "<html><body><h1>Authorization failed</h1></body></html>"
                        : "<html><body><h1>Authorization successful! You can close this window.</h1></body></html>";
                    
                    var buffer = Encoding.UTF8.GetBytes(responseString);
                    response.ContentLength64 = buffer.Length;
                    await response.OutputStream.WriteAsync(buffer, 0, buffer.Length);
                    response.OutputStream.Close();

                    tcs.SetResult(code ?? string.Empty);
                }
                catch (Exception ex)
                {
                    tcs.SetException(ex);
                }
                finally
                {
                    listener.Stop();
                }
            }, null);

            var completedTask = await Task.WhenAny(tcs.Task, timeoutTask);
            
            if (completedTask == timeoutTask)
            {
                listener.Stop();
                return string.Empty;
            }

            return await tcs.Task;
        }

        private async Task<bool> ExchangeAuthorizationCodeAsync(string authCode, string codeVerifier)
        {
            using var httpClient = new HttpClient();
            
            var tokenRequest = new List<KeyValuePair<string, string>>
            {
                new("grant_type", "authorization_code"),
                new("code", authCode),
                new("redirect_uri", RedirectUri),
                new("client_id", ClientId),
                new("code_verifier", codeVerifier)
            };

            var response = await httpClient.PostAsync("https://accounts.spotify.com/api/token", 
                new FormUrlEncodedContent(tokenRequest));

            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            var responseContent = await response.Content.ReadAsStringAsync();
            var tokenResponse = Newtonsoft.Json.JsonConvert.DeserializeObject<dynamic>(responseContent);

            _accessToken = tokenResponse?.access_token;
            _refreshToken = tokenResponse?.refresh_token;
            var expiresIn = (int)(tokenResponse?.expires_in ?? 3600);
            _tokenExpiry = DateTime.Now.AddSeconds(expiresIn - 300); // Refresh 5 minutes early

            if (!string.IsNullOrEmpty(_accessToken))
            {
                var config = SpotifyClientConfig.CreateDefault().WithToken(_accessToken);
                _spotify = new SpotifyClient(config);
                await SaveTokensAsync();
                return true;
            }

            return false;
        }

        private async Task<bool> LoadStoredTokensAsync()
        {
            try
            {
                var appDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SpotifyLocalSync");
                var tokenFile = Path.Combine(appDataPath, "tokens.json");

                if (!File.Exists(tokenFile))
                {
                    return false;
                }

                var tokenData = await File.ReadAllTextAsync(tokenFile);
                var tokens = Newtonsoft.Json.JsonConvert.DeserializeObject<dynamic>(tokenData);

                _accessToken = tokens?.access_token;
                _refreshToken = tokens?.refresh_token;
                _tokenExpiry = tokens?.expires_at != null ? DateTime.Parse((string)tokens.expires_at) : DateTime.Now;

                if (DateTime.Now >= _tokenExpiry && !string.IsNullOrEmpty(_refreshToken))
                {
                    return await RefreshTokenAsync();
                }

                if (!string.IsNullOrEmpty(_accessToken) && DateTime.Now < _tokenExpiry)
                {
                    var config = SpotifyClientConfig.CreateDefault().WithToken(_accessToken);
                    _spotify = new SpotifyClient(config);
                    return true;
                }

                return false;
            }
            catch
            {
                return false;
            }
        }

        private async Task<bool> RefreshTokenAsync()
        {
            if (string.IsNullOrEmpty(_refreshToken))
            {
                return false;
            }

            try
            {
                using var httpClient = new HttpClient();
                
                var tokenRequest = new List<KeyValuePair<string, string>>
                {
                    new("grant_type", "refresh_token"),
                    new("refresh_token", _refreshToken),
                    new("client_id", ClientId)
                };

                var response = await httpClient.PostAsync("https://accounts.spotify.com/api/token", 
                    new FormUrlEncodedContent(tokenRequest));

                if (!response.IsSuccessStatusCode)
                {
                    return false;
                }

                var responseContent = await response.Content.ReadAsStringAsync();
                var tokenResponse = Newtonsoft.Json.JsonConvert.DeserializeObject<dynamic>(responseContent);

                _accessToken = tokenResponse?.access_token;
                if (tokenResponse?.refresh_token != null)
                {
                    _refreshToken = tokenResponse.refresh_token;
                }
                
                var expiresIn = (int)(tokenResponse?.expires_in ?? 3600);
                _tokenExpiry = DateTime.Now.AddSeconds(expiresIn - 300);

                if (!string.IsNullOrEmpty(_accessToken))
                {
                    var config = SpotifyClientConfig.CreateDefault().WithToken(_accessToken);
                    _spotify = new SpotifyClient(config);
                    await SaveTokensAsync();
                    return true;
                }

                return false;
            }
            catch
            {
                return false; 
            }
        }

        private async Task SaveTokensAsync()
        {
            try
            {
                var appDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SpotifyLocalSync");
                Directory.CreateDirectory(appDataPath);

                var tokenFile = Path.Combine(appDataPath, "tokens.json");
                var tokenData = new
                {
                    access_token = _accessToken,
                    refresh_token = _refreshToken,
                    expires_at = _tokenExpiry.ToString("O")
                };

                await File.WriteAllTextAsync(tokenFile, Newtonsoft.Json.JsonConvert.SerializeObject(tokenData, Newtonsoft.Json.Formatting.Indented));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to save tokens: {ex.Message}");
            }
        }

        private static string GenerateCodeVerifier()
        {
            const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~";
            var random = new Random();
            return new string(Enumerable.Repeat(chars, 128).Select(s => s[random.Next(s.Length)]).ToArray());
        }

        private static string GenerateCodeChallenge(string codeVerifier)
        {
            using var sha256 = SHA256.Create();
            var hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(codeVerifier));
            return Convert.ToBase64String(hash)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }
    }
}