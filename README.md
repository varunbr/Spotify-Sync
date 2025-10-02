# Spotify Sync - Local Playlist Manager

?? A WPF application that syncs your Spotify playlists with local MP3 files and generates M3U playlists.

## Features

- **?? Secure Spotify Authentication** - OAuth 2.0 with PKCE
- **?? Local Music Integration** - Scan folders for MP3 files
- **?? Simple M3U Playlist Generation** - Create clean playlists with just file paths
- **?? Configurable Path Types** - Choose between relative or absolute paths in M3U files
- **?? Auto-Sync Capabilities** - Keep playlists up to date
- **?? Detailed Reporting** - Track missing songs and sync status
- **?? Modern UI** - Clean WPF interface with Spotify's green theme

## M3U File Format

This application generates **M3U playlist files** with the standard `#EXTM3U` header followed by file paths.

### Default Format (Relative Paths)

```
#EXTM3U
English/Yummy.mp3
English/Worth It (feat. Kid Ink).mp3
Kannada/Song1.mp3
```

### Absolute Paths Format

```
#EXTM3U
C:\Users\YourName\Music\English\Yummy.mp3
C:\Users\YourName\Music\English\Worth It (feat. Kid Ink).mp3
C:\Users\YourName\Music\Kannada\Song1.mp3
```

### Configuration

You can control the path format in your `config.json`:

```json
{
  "spotifyClientId": "your_client_id",
  "redirectUri": "http://127.0.0.1:8080/callback",
  "timeoutMs": 60000,
  "useRelativePathsInM3u": true
}
```

- **`true`** (default): Creates portable M3U files with relative paths
- **`false`**: Creates M3U files with absolute paths to your music files

## Setup Instructions

### 1. Get Your Spotify Client ID

1. Go to the [Spotify Developer Dashboard](https://developer.spotify.com/dashboard)
2. Log in with your Spotify account
3. Click **"Create App"**
4. Fill in the app details:
   - **App Name**: `Spotify Sync` (or any name you prefer)
   - **App Description**: `Local playlist synchronization app`
   - **Redirect URI**: `http://127.0.0.1:8080/callback` ?? **Must be exact IPv4 loopback address**
   - **Which API/SDKs are you planning to use?**: Select **Web API**
5. Click **"Save"**
6. Copy your **Client ID** from the app settings page

### 2. Configure the Application

#### Option A: Use the Setup Button (Recommended)
1. Run the application
2. Click the **"Setup"** button in the top-right corner
3. Follow the instructions in the dialog
4. Click **"Yes"** to open the configuration file
5. Replace `YOUR_SPOTIFY_CLIENT_ID_HERE` with your actual Client ID
6. Optionally, set `useRelativePathsInM3u` to control M3U path format
7. Save the file and restart the application

#### Option B: Manual Configuration
1. Copy `config.example.json` to `config.json`
2. Edit `config.json` and replace `YOUR_SPOTIFY_CLIENT_ID_HERE` with your Client ID:
   ```json
   {
     "spotifyClientId": "your_actual_client_id_here",
     "redirectUri": "http://127.0.0.1:8080/callback",
     "timeoutMs": 60000,
     "useRelativePathsInM3u": true
   }
   ```
3. Save the file

### 3. Run the Application

1. Build and run the application
2. Click **"Authenticate"** to log in to Spotify
3. Grant the necessary permissions in your browser
4. Start creating playlist mappings!

## Usage

### Creating a Playlist Mapping

1. Click **"Add Mapping"** in the main window
2. Select a Spotify playlist (by URL or from your playlists)
3. Choose your local music folder containing MP3 files
4. Configure the M3U file location and name
5. Enable auto-sync if desired
6. Click **"Save Mapping"**

### Syncing Playlists

- **Manual Sync**: Select a mapping and click "Sync Selected" or "Sync All"
- **Auto Sync**: Enable auto-sync for mappings to sync automatically on startup
- **View Details**: Click "View Details" to see which tracks were found/missing

## File Structure

```
Spotify Sync/
??? config.json              # Your configuration (not in git)
??? config.example.json       # Template configuration (in git)
??? Models/                   # Data models
??? Services/                 # Business logic
??? ViewModels/              # MVVM ViewModels  
??? Views/                   # WPF Windows and UserControls
??? README.md               # This file
```

## Configuration File

The `config.json` file contains your configuration:

```json
{
  "spotifyClientId": "your_client_id",
  "redirectUri": "http://127.0.0.1:8080/callback", 
  "timeoutMs": 60000,
  "useRelativePathsInM3u": true
}
```

?? **Security Note**: The `config.json` file is excluded from git to protect your Client ID.

## Troubleshooting

### ?? "INVALID_CLIENT: Insecure redirect URI" Error (UPDATED SPOTIFY REQUIREMENTS)

**Spotify has updated their security requirements and NO LONGER ALLOWS `localhost`:**

1. **? CORRECT - Use IPv4 loopback address**:
   - Go to https://developer.spotify.com/dashboard
   - Click your app ? "Edit Settings"
   - Use EXACTLY: `http://127.0.0.1:8080/callback`
   - ? NOT `localhost` - this will be rejected

2. **Alternative compliant redirect URIs** (update both Spotify app AND config.json):
   - `http://127.0.0.1:3000/callback`
   - `http://127.0.0.1:8888/callback`
   - `http://127.0.0.1:5000/callback`
   - `https://127.0.0.1:8080/callback` (requires Administrator rights)
   - `http://[::1]:8080/callback` (IPv6 alternative)

3. **Security Requirements from Spotify**:
   - ? Must use explicit IPv4 (`127.0.0.1`) or IPv6 (`[::1]`)
   - ? `localhost` is **NO LONGER ALLOWED**
   - ? HTTPS is allowed for loopback addresses
   - ? HTTP is allowed for loopback addresses

4. **Your config.json must match exactly**:
   ```json
   {
     "spotifyClientId": "your_actual_client_id",
     "redirectUri": "http://127.0.0.1:8080/callback",
     "timeoutMs": 60000
   }
   ```

5. **Wait 5-10 minutes** after changing Spotify app settings

### "This redirect URI is not secure" Error
- **Use HTTPS**: `https://localhost:5000/callback` (recommended)
- **Alternative HTTP URIs** (if HTTPS doesn't work):
    - `http://localhost:8080/callback`
    - `http://localhost:3000/callback` 
    - `http://localhost:8888/callback`
  - **Double-check spelling** - Make sure there are no typos or extra spaces
  - **Wait a few minutes** after saving changes in Spotify Developer Dashboard

### SSL Certificate / HTTPS Issues
- **Run as Administrator** - Right-click your application and "Run as administrator"
- **Use HTTP fallback** - Change redirect URI to `http://localhost:5000/callback` in both:
  - Your Spotify app settings
  - Your `config.json` file
- **Check Windows Firewall** - Ensure localhost connections are allowed

### "Configuration Required" Error
- Make sure you've created `config.json` with your actual Spotify Client ID
- Verify the Client ID is correct (no extra spaces or characters)
- Check that the redirect URI in your Spotify app matches exactly: `http://localhost:8888/callback`

### Authentication Fails
- Ensure your Spotify app has the redirect URI set correctly
- Try re-authenticating by clicking the "Authenticate" button again
- Check that your Client ID is valid and the app is not in development mode restrictions

### No Playlists Found
- Make sure you've granted the necessary permissions during authentication
- Some playlists might be private - check your Spotify privacy settings
- Try re-authenticating to refresh permissions

### MP3 Files Not Found
- Ensure your MP3 files are in the specified folder
- Check that filenames match the expected format (usually "Artist - Song Title.mp3")
- Verify the music folder path is correct and accessible

## Development

### Requirements
- .NET 8.0
- Visual Studio 2022 or VS Code
- Spotify Developer Account

### Building
```bash
dotenv restore
dotnet build
```

### Contributing
1. Fork the repository
2. Create your feature branch
3. Ensure `config.json` is not committed (it's in `.gitignore`)
4. Submit a pull request

## License

[Your License Here]

## Support

If you encounter issues:
1. Check the troubleshooting section above
2. Ensure your configuration is correct
3. Create an issue on GitHub with error details