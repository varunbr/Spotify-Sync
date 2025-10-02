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
                int offset = 0;
                const int limit = 50; // Maximum allowed by Spotify API
                
                Console.WriteLine("Fetching user playlists...");
                
                while (true)
                {
                    // Get current user's playlists with pagination - using request object approach
                    var request = new PlaylistCurrentUsersRequest
                    {
                        Limit = limit,
                        Offset = offset
                    };
                    
                    var response = await _spotify!.Playlists.CurrentUsers(request);
                    
                    if (response.Items == null || !response.Items.Any())
                    {
                        break; // No more playlists
                    }
                    
                    Console.WriteLine($"Retrieved {response.Items.Count()} playlists (offset: {offset}, total: {response.Total})");
                    
                    // Process the current batch of playlists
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
                    
                    // Check if we've retrieved all playlists
                    if (playlists.Count >= response.Total || response.Items.Count() < limit)
                    {
                        break; // We've got all playlists or received less than the limit (indicating last page)
                    }
                    
                    // Move to next page
                    offset += limit;
                }

                Console.WriteLine($"? Successfully retrieved {playlists.Count} total playlists");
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
                int offset = 0;
                const int limit = 50; // Maximum allowed by Spotify API
                
                Console.WriteLine($"Fetching tracks for playlist {playlistId}...");
                
                while (true)
                {
                    // Get playlist items with pagination - using request object approach
                    var request = new PlaylistGetItemsRequest
                    {
                        Limit = limit,
                        Offset = offset,
                        Market = "US"
                    };
                    
                    var response = await _spotify!.Playlists.GetItems(playlistId, request);
                    
                    if (response.Items == null || !response.Items.Any())
                    {
                        break; // No more items
                    }
                    
                    Console.WriteLine($"Retrieved {response.Items.Count()} tracks (offset: {offset}, total: {response.Total})");
                    
                    // Process the current batch of tracks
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
                        // Note: We could also handle episodes here if needed
                        // else if (item.Track is FullEpisode episode) { ... }
                    }
                    
                    // Check if we've retrieved all tracks
                    if (tracks.Count >= response.Total || response.Items.Count() < limit)
                    {
                        break; // We've got all tracks or received less than the limit (indicating last page)
                    }
                    
                    // Move to next page
                    offset += limit;
                }

                Console.WriteLine($"? Successfully retrieved {tracks.Count} total tracks from playlist");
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
                   $"SPOTIFY APP SETUP (New Security Requirements):\n" +
                   $"1. Go to https://developer.spotify.com/dashboard\n" +
                   $"2. Create a new app or edit existing\n" +
                   $"3. ?? IMPORTANT: Spotify NO LONGER ALLOWS 'localhost'\n" +
                   $"4. Use these EXACT redirect URIs (IPv4/IPv6 loopback only):\n" +
                   $"   • http://127.0.0.1:8080/callback  (recommended)\n" +
                   $"   • http://127.0.0.1:3000/callback\n" +
                   $"   • http://127.0.0.1:8888/callback\n" +
                   $"   • https://127.0.0.1:8080/callback (requires admin)\n" +
                   $"   • http://[::1]:8080/callback (IPv6 alternative)\n" +
                   $"5. Copy your Client ID to config.json\n" +
                   $"6. Make sure redirect URI in config.json EXACTLY matches Spotify app\n\n" +
                   $"SPOTIFY SECURITY REQUIREMENTS:\n" +
                   $"? Must use explicit IPv4 (127.0.0.1) or IPv6 ([::1])\n" +
                   $"? 'localhost' is NO LONGER ALLOWED\n" +
                   $"? HTTPS allowed for loopback addresses\n" +
                   $"? HTTP allowed for loopback addresses\n" +
                   $"\n" +
                   $"If you get 'redirect URI not accepted':\n" +
                   $"- Double-check you're using 127.0.0.1 (not localhost)\n" +
                   $"- Try different ports: 8080, 3000, 8888, 5000\n" +
                   $"- Wait 5-10 minutes after changing Spotify settings\n" +
                   $"- Ensure exact match between Spotify app and config.json";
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
            
            // Extract details from the redirect URI
            var uri = new Uri(config.RedirectUri);
            bool useHttps = uri.Scheme == "https";
            
            // Spotify requires explicit IPv4 (127.0.0.1) or IPv6 ([::1]) loopback addresses
            // localhost is no longer allowed
            string host = uri.Host;
            int port = uri.Port;
            string path = uri.AbsolutePath;
            
            if (string.IsNullOrEmpty(path) || path == "/")
            {
                path = "/callback"; // Default callback path
            }
            
            string prefix = $"{uri.Scheme}://{host}:{port}{path}";
            if (!prefix.EndsWith("/"))
                prefix += "/";
            
            listener.Prefixes.Add(prefix);
            
            try
            {
                listener.Start();
                Console.WriteLine($"Started HTTP listener on: {prefix}");
            }
            catch (Exception ex) when (useHttps)
            {
                throw new InvalidOperationException(
                    "Failed to start HTTPS listener. Try one of these solutions:\n" +
                    "1. Run the application as Administrator\n" +
                    "2. Use HTTP instead: http://127.0.0.1:8080/callback\n" +
                    "3. Try a different port: http://127.0.0.1:3000/callback\n\n" +
                    $"Original error: {ex.Message}");
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"Failed to start HTTP listener on {host}:{port}. " +
                    "The port might be in use. Try these Spotify-compliant alternatives:\n" +
                    "• http://127.0.0.1:3000/callback\n" +
                    "• http://127.0.0.1:8888/callback\n" +
                    "• http://127.0.0.1:5000/callback\n" +
                    "• https://127.0.0.1:8080/callback (requires admin)\n\n" +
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

                    Console.WriteLine($"Received callback from: {request.RemoteEndPoint} to {request.Url}");

                    var code = request.QueryString["code"];
                    var error = request.QueryString["error"];
                    var errorDescription = request.QueryString["error_description"];

                    // Send response to browser
                    string responseString;
                    if (error != null)
                    {
                        Console.WriteLine($"OAuth Error: {error} - {errorDescription}");
                        responseString = CreateErrorResponseHtml(error, errorDescription ?? "No error description provided");
                    }
                    else if (!string.IsNullOrEmpty(code))
                    {
                        Console.WriteLine($"? Received authorization code successfully");
                        responseString = CreateSuccessResponseHtml();
                    }
                    else
                    {
                        Console.WriteLine("? No authorization code received");
                        responseString = CreateNoCodeResponseHtml();
                    }
                    
                    await SendHttpResponse(response, responseString);
                    tcs.SetResult(code ?? string.Empty);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error handling callback: {ex.Message}");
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
                Console.WriteLine("? Authentication timed out");
                try
                {
                    listener.Stop();
                }
                catch { /* Ignore cleanup errors */ }
                return string.Empty;
            }

            return await tcs.Task;
        }

        private static async Task SendHttpResponse(HttpListenerResponse response, string html)
        {
            var buffer = Encoding.UTF8.GetBytes(html);
            response.ContentLength64 = buffer.Length;
            response.ContentType = "text/html; charset=utf-8";
            response.StatusCode = 200;
            response.Headers.Add("Cache-Control", "no-cache, no-store, must-revalidate");
            response.Headers.Add("Pragma", "no-cache");
            response.Headers.Add("Expires", "0");
            
            await response.OutputStream.WriteAsync(buffer, 0, buffer.Length);
            response.OutputStream.Close();
        }

        private static string CreateSuccessResponseHtml()
        {
            return @"
                <html>
                <head>
                    <title>Spotify Authentication - Success</title>
                    <meta charset='utf-8'>
                    <style>
                        body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Arial, sans-serif; 
                               background: linear-gradient(135deg, #1DB954, #1ed760); 
                               margin: 0; padding: 40px; min-height: 100vh; display: flex; align-items: center; justify-content: center; }
                        .container { background: white; padding: 40px; border-radius: 12px; box-shadow: 0 8px 32px rgba(0,0,0,0.1); 
                                   text-align: center; max-width: 400px; width: 100%; }
                        h1 { color: #1DB954; margin-bottom: 20px; font-size: 24px; }
                        .icon { font-size: 48px; margin-bottom: 20px; }
                        p { color: #333; line-height: 1.5; margin: 0 0 20px 0; }
                        .timer { color: #666; font-size: 14px; }
                    </style>
                </head>
                <body>
                    <div class='container'>
                        <div class='icon'>?</div>
                        <h1>Authentication Successful!</h1>
                        <p>You have successfully authenticated with Spotify.</p>
                        <p>You can now close this window and return to the Spotify Sync application.</p>
                        <p class='timer'>This window will close automatically in <span id='countdown'>5</span> seconds...</p>
                    </div>
                    <script>
                        let countdown = 5;
                        const timer = setInterval(() => {
                            countdown--;
                            document.getElementById('countdown').textContent = countdown;
                            if (countdown <= 0) {
                                clearInterval(timer);
                                try { window.close(); } catch(e) { console.log('Cannot close window automatically'); }
                            }
                        }, 1000);
                    </script>
                </body>
                </html>";
        }

        private static string CreateErrorResponseHtml(string error, string errorDescription)
        {
            return $@"
                <html>
                <head>
                    <title>Spotify Authentication - Error</title>
                    <meta charset='utf-8'>
                    <style>
                        body {{ font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Arial, sans-serif; 
                               background: linear-gradient(135deg, #dc3545, #c82333); 
                               margin: 0; padding: 40px; min-height: 100vh; display: flex; align-items: center; justify-content: center; }}
                        .container {{ background: white; padding: 40px; border-radius: 12px; box-shadow: 0 8px 32px rgba(0,0,0,0.1); 
                                   text-align: center; max-width: 500px; width: 100%; }}
                        h1 {{ color: #dc3545; margin-bottom: 20px; font-size: 24px; }}
                        .icon {{ font-size: 48px; margin-bottom: 20px; }}
                        p {{ color: #333; line-height: 1.5; margin: 0 0 15px 0; }}
                        .error-details {{ background: #f8f9fa; padding: 15px; border-radius: 6px; margin: 20px 0; 
                                        border-left: 4px solid #dc3545; text-align: left; }}
                        .error-code {{ font-family: monospace; color: #dc3545; font-weight: bold; }}
                    </style>
                </head>
                <body>
                    <div class='container'>
                        <div class='icon'>?</div>
                        <h1>Authentication Failed</h1>
                        <div class='error-details'>
                            <p><strong>Error:</strong> <span class='error-code'>{error}</span></p>
                            {(string.IsNullOrEmpty(errorDescription) ? "" : $"<p><strong>Details:</strong> {errorDescription}</p>")}
                        </div>
                        <p>Please close this window and try the authentication process again.</p>
                        <p><em>Check your Spotify app configuration and redirect URI settings.</em></p>
                    </div>
                </body>
                </html>";
        }

        private static string CreateNoCodeResponseHtml()
        {
            return @"
                <html>
                <head>
                    <title>Spotify Authentication - No Code</title>
                    <meta charset='utf-8'>
                    <style>
                        body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Arial, sans-serif; 
                               background: linear-gradient(135deg, #ffc107, #ffca28); 
                               margin: 0; padding: 40px; min-height: 100vh; display: flex; align-items: center; justify-content: center; }
                        .container { background: white; padding: 40px; border-radius: 12px; box-shadow: 0 8px 32px rgba(0,0,0,0.1); 
                                   text-align: center; max-width: 400px; width: 100%; }
                        h1 { color: #ff6f00; margin-bottom: 20px; font-size: 24px; }
                        .icon { font-size: 48px; margin-bottom: 20px; }
                        p { color: #333; line-height: 1.5; margin: 0 0 15px 0; }
                    </style>
                </head>
                <body>
                    <div class='container'>
                        <div class='icon'>??</div>
                        <h1>No Authorization Code</h1>
                        <p>No authorization code was received from Spotify.</p>
                        <p>Please close this window and try the authentication process again.</p>
                    </div>
                </body>
                </html>";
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