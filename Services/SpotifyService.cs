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
        private readonly ConfigurationService _configService;
        private SpotifyClient? _spotify;
        private string? _accessToken;
        private string? _refreshToken;
        private DateTime _tokenExpiry;
        private AppConfiguration? _config;

        public SpotifyService()
        {
            _configService = new ConfigurationService();
        }

        public bool IsAuthenticated => _spotify != null && !string.IsNullOrEmpty(_accessToken) && DateTime.Now < _tokenExpiry;

        /// <summary>
        /// Gets the current configuration, ensuring it's loaded
        /// </summary>
        private async Task<AppConfiguration> GetConfigAsync()
        {
            if (_config == null)
            {
                _config = await _configService.GetConfigurationAsync();
            }
            return _config;
        }

        public async Task<bool> AuthenticateAsync()
        {
            try
            {
                // Validate configuration first
                var (isValid, errorMessage) = await _configService.ValidateConfigurationAsync();
                if (!isValid)
                {
                    throw new InvalidOperationException($"Configuration error: {errorMessage}");
                }

                // Check if we have valid stored tokens
                if (await LoadStoredTokensAsync())
                {
                    return true;
                }

                var config = await GetConfigAsync();

                // Generate PKCE parameters
                var codeVerifier = GenerateCodeVerifier();
                var codeChallenge = GenerateCodeChallenge(codeVerifier);

                // Build authorization URL
                var authUrl = $"https://accounts.spotify.com/authorize?" +
                    $"client_id={config.SpotifyClientId}&" +
                    $"response_type=code&" +
                    $"redirect_uri={Uri.EscapeDataString(config.RedirectUri)}&" +
                    $"code_challenge_method=S256&" +
                    $"code_challenge={codeChallenge}&" +
                    $"scope=playlist-read-private%20playlist-read-collaborative";

                // Start local server to listen for callback
                var authCode = await GetAuthorizationCodeAsync(authUrl, config);
                
                if (string.IsNullOrEmpty(authCode))
                {
                    return false;
                }

                // Exchange authorization code for tokens
                return await ExchangeAuthorizationCodeAsync(authCode, codeVerifier, config);
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("Failed to start HTTPS listener"))
            {
                // Provide user-friendly message about HTTPS issues
                throw new InvalidOperationException(
                    "HTTPS authentication failed. Please try one of these solutions:\n\n" +
                    "1. Run the application as Administrator (recommended)\n" +
                    "2. Change your Spotify app redirect URI to: http://localhost:5000/callback\n" +
                    "   and update your config.json file accordingly\n" +
                    "3. Contact support if the issue persists\n\n" +
                    $"Technical details: {ex.Message}");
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

        /// <summary>
        /// Opens the configuration file for editing
        /// </summary>
        public void OpenConfigurationFile()
        {
            _configService.OpenConfigurationFile();
        }

        /// <summary>
        /// Gets helpful setup information for first-time users
        /// </summary>
        public async Task<string> GetSetupInformationAsync()
        {
            var (isValid, errorMessage) = await _configService.ValidateConfigurationAsync();
            
            if (isValid)
            {
                return "Configuration is valid and ready to use!";
            }

            var configDir = _configService.GetConfigurationDirectory();
            return $"{errorMessage}\n\n" +
                   $"Configuration file location: {Path.Combine(configDir, "config.json")}\n" +
                   $"Example file location: {Path.Combine(configDir, "config.example.json")}\n\n" +
                   $"To get your Spotify Client ID:\n" +
                   $"1. Go to https://developer.spotify.com/dashboard\n" +
                   $"2. Create a new app\n" +
                   $"3. Set redirect URI to: https://localhost:5000/callback\n" +
                   $"4. Copy your Client ID and paste it in config.json\n\n" +
                   $"Note: If you get HTTPS/SSL certificate errors:\n" +
                   $"- Try running the application as Administrator\n" +
                   $"- Or change redirect URI to: http://localhost:5000/callback\n" +
                   $"- Make sure the redirect URI in Spotify matches exactly";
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

        private async Task<string> GetAuthorizationCodeAsync(string authUrl, AppConfiguration config)
        {
            var listener = new HttpListener();
            
            // Determine if we're using HTTP or HTTPS based on the redirect URI
            bool useHttps = config.RedirectUri.StartsWith("https://");
            string prefix = useHttps ? "https://localhost:5000/" : "http://localhost:5000/";
            
            listener.Prefixes.Add(prefix);
            
            try
            {
                listener.Start();
            }
            catch (Exception ex) when (useHttps)
            {
                // If HTTPS fails, provide helpful error message
                throw new InvalidOperationException(
                    "Failed to start HTTPS listener. This might be due to SSL certificate issues. " +
                    "You can either:\n" +
                    "1. Run the application as Administrator, or\n" +
                    "2. Change your Spotify app redirect URI to use HTTP: http://localhost:5000/callback\n" +
                    "3. Set up a localhost SSL certificate\n\n" +
                    $"Original error: {ex.Message}");
            }

            // Open browser
            Process.Start(new ProcessStartInfo
            {
                FileName = authUrl,
                UseShellExecute = true
            });

            var tcs = new TaskCompletionSource<string>();
            
            // Set timeout
            var timeoutTask = Task.Delay(config.TimeoutMs);
            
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
                        ? $"<html><body style='font-family: Arial, sans-serif; text-align: center; padding: 50px;'>" +
                          $"<h1 style='color: #dc3545;'>Authorization Failed</h1>" +
                          $"<p>Error: {error}</p>" +
                          $"<p>You can close this window and try again.</p></body></html>"
                        : "<html><body style='font-family: Arial, sans-serif; text-align: center; padding: 50px;'>" +
                          "<h1 style='color: #1db954;'>Authorization Successful!</h1>" +
                          "<p>You can close this window and return to the application.</p>" +
                          "<script>setTimeout(() => window.close(), 3000);</script></body></html>";
                    
                    var buffer = Encoding.UTF8.GetBytes(responseString);
                    response.ContentLength64 = buffer.Length;
                    response.ContentType = "text/html";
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
                    try
                    {
                        listener.Stop();
                    }
                    catch { /* Ignore cleanup errors */ }
                }
            }, null);

            var completedTask = await Task.WhenAny(tcs.Task, timeoutTask);
            
            if (completedTask == timeoutTask)
            {
                try
                {
                    listener.Stop();
                }
                catch { /* Ignore cleanup errors */ }
                return string.Empty;
            }

            return await tcs.Task;
        }

        private async Task<bool> ExchangeAuthorizationCodeAsync(string authCode, string codeVerifier, AppConfiguration config)
        {
            using var httpClient = new HttpClient();
            
            var tokenRequest = new List<KeyValuePair<string, string>>
            {
                new("grant_type", "authorization_code"),
                new("code", authCode),
                new("redirect_uri", config.RedirectUri),
                new("client_id", config.SpotifyClientId),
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
                var spotifyConfig = SpotifyClientConfig.CreateDefault().WithToken(_accessToken);
                _spotify = new SpotifyClient(spotifyConfig);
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
                    var spotifyConfig = SpotifyClientConfig.CreateDefault().WithToken(_accessToken);
                    _spotify = new SpotifyClient(spotifyConfig);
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
                var config = await GetConfigAsync();
                using var httpClient = new HttpClient();
                
                var tokenRequest = new List<KeyValuePair<string, string>>
                {
                    new("grant_type", "refresh_token"),
                    new("refresh_token", _refreshToken),
                    new("client_id", config.SpotifyClientId)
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
                    var spotifyConfig = SpotifyClientConfig.CreateDefault().WithToken(_accessToken);
                    _spotify = new SpotifyClient(spotifyConfig);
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