using Spotify_Sync.Models;
using Newtonsoft.Json;
using System.IO;

namespace Spotify_Sync.Services
{
    public class ConfigurationService
    {
        private const string ConfigFileName = "config.json";
        private const string ExampleConfigFileName = "config.example.json";
        
        private static string ConfigFilePath => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ConfigFileName);
        private static string ExampleConfigFilePath => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ExampleConfigFileName);

        private AppConfiguration? _configuration;

        /// <summary>
        /// Gets the current configuration, loading it if necessary
        /// </summary>
        public async Task<AppConfiguration> GetConfigurationAsync()
        {
            if (_configuration == null)
            {
                _configuration = await LoadConfigurationAsync();
            }
            return _configuration;
        }

        /// <summary>
        /// Loads configuration from file or creates default if it doesn't exist
        /// </summary>
        private async Task<AppConfiguration> LoadConfigurationAsync()
        {
            try
            {
                if (File.Exists(ConfigFilePath))
                {
                    var json = await File.ReadAllTextAsync(ConfigFilePath);
                    var config = JsonConvert.DeserializeObject<AppConfiguration>(json);
                    return config ?? AppConfiguration.CreateDefault();
                }
                else
                {
                    // Create default configuration file and example
                    await CreateDefaultConfigurationFilesAsync();
                    return AppConfiguration.CreateDefault();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading configuration: {ex.Message}");
                return AppConfiguration.CreateDefault();
            }
        }

        /// <summary>
        /// Creates the default config.json and config.example.json files
        /// </summary>
        private async Task CreateDefaultConfigurationFilesAsync()
        {
            try
            {
                var defaultConfig = AppConfiguration.CreateDefault();
                var json = JsonConvert.SerializeObject(defaultConfig, Formatting.Indented);

                // Create the actual config file (will be ignored by git)
                await File.WriteAllTextAsync(ConfigFilePath, json);

                // Create the example config file (will be committed to git)
                var exampleJson = JsonConvert.SerializeObject(defaultConfig, Formatting.Indented);
                await File.WriteAllTextAsync(ExampleConfigFilePath, exampleJson);

                Console.WriteLine($"Created configuration files:");
                Console.WriteLine($"- {ConfigFileName} (add your actual Spotify Client ID here)");
                Console.WriteLine($"- {ExampleConfigFileName} (template for other developers)");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error creating configuration files: {ex.Message}");
            }
        }

        /// <summary>
        /// Saves the current configuration to file
        /// </summary>
        public async Task SaveConfigurationAsync(AppConfiguration configuration)
        {
            try
            {
                var json = JsonConvert.SerializeObject(configuration, Formatting.Indented);
                await File.WriteAllTextAsync(ConfigFilePath, json);
                _configuration = configuration;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error saving configuration: {ex.Message}");
            }
        }

        /// <summary>
        /// Checks if configuration is valid and shows helpful error messages
        /// </summary>
        public async Task<(bool IsValid, string ErrorMessage)> ValidateConfigurationAsync()
        {
            var config = await GetConfigurationAsync();
            
            if (string.IsNullOrEmpty(config.SpotifyClientId))
            {
                return (false, "Spotify Client ID is missing. Please add it to config.json");
            }

            if (config.SpotifyClientId == "YOUR_SPOTIFY_CLIENT_ID_HERE")
            {
                return (false, $"Please replace 'YOUR_SPOTIFY_CLIENT_ID_HERE' with your actual Spotify Client ID in {ConfigFileName}");
            }

            if (string.IsNullOrEmpty(config.RedirectUri))
            {
                return (false, "Redirect URI is missing in configuration");
            }

            return (true, string.Empty);
        }

        /// <summary>
        /// Opens the configuration file in the default text editor
        /// </summary>
        public void OpenConfigurationFile()
        {
            try
            {
                if (!File.Exists(ConfigFilePath))
                {
                    CreateDefaultConfigurationFilesAsync().Wait();
                }

                var startInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = ConfigFilePath,
                    UseShellExecute = true
                };
                System.Diagnostics.Process.Start(startInfo);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error opening configuration file: {ex.Message}");
            }
        }

        /// <summary>
        /// Gets the directory where configuration files are stored
        /// </summary>
        public string GetConfigurationDirectory()
        {
            return Path.GetDirectoryName(ConfigFilePath) ?? AppDomain.CurrentDomain.BaseDirectory;
        }

        /// <summary>
        /// Updates the redirect URI to use HTTP instead of HTTPS (useful for SSL issues)
        /// </summary>
        public async Task<bool> SwitchToHttpRedirectAsync()
        {
            try
            {
                var config = await GetConfigurationAsync();
                if (config.RedirectUri.StartsWith("https://"))
                {
                    config.RedirectUri = config.RedirectUri.Replace("https://", "http://");
                    await SaveConfigurationAsync(config);
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error switching to HTTP redirect: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Updates the redirect URI to use HTTPS instead of HTTP (recommended for security)
        /// </summary>
        public async Task<bool> SwitchToHttpsRedirectAsync()
        {
            try
            {
                var config = await GetConfigurationAsync();
                if (config.RedirectUri.StartsWith("http://"))
                {
                    config.RedirectUri = config.RedirectUri.Replace("http://", "https://");
                    await SaveConfigurationAsync(config);
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error switching to HTTPS redirect: {ex.Message}");
                return false;
            }
        }
    }
}