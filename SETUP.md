# Spotify Sync Application - Setup Instructions

## Important: Spotify App Registration Required

Before using this application, you need to register your app with Spotify and update the Client ID:

### 1. Register Your App with Spotify

1. Go to [Spotify Developer Dashboard](https://developer.spotify.com/dashboard)
2. Log in with your Spotify account
3. Click "Create an App"
4. Fill in the app details:
   - App Name: "Spotify Sync" (or your preferred name)
   - App Description: "Local playlist synchronization tool"
5. Click "Create"
6. In your app settings, add the redirect URI: `http://localhost:5000/callback`

### 2. Update the Client ID

1. Open `Services/SpotifyService.cs`
2. Replace `YOUR_SPOTIFY_CLIENT_ID` on line 12 with your actual Client ID from the Spotify Dashboard
3. Save the file

```csharp
private const string ClientId = "your_actual_client_id_here";
```

### 3. Required Scopes

The application requests these Spotify scopes:
- `playlist-read-private` - Read private playlists
- `playlist-read-collaborative` - Read collaborative playlists

### 4. Features Overview

- **Authentication**: OAuth 2.0 with PKCE for secure Spotify access
- **Playlist Mapping**: Link Spotify playlists to local .m3u files
- **Auto-Sync**: Automatically sync playlists on startup
- **Missing Track Reports**: Generate HTML reports for missing songs
- **File Management**: Works with your existing MP3 collection organized in folders

### 5. Usage Flow

1. **Authenticate**: Click "Authenticate" to connect to Spotify
2. **Add Mapping**: Create mappings between Spotify playlists and local music folders
3. **Sync**: Manually sync or enable auto-sync for playlists
4. **Review**: Check sync results and export missing track reports

### 6. File Structure

The app expects your music to be organized like:
```
Music/
??? Kannada/
?   ??? Song1.mp3
?   ??? Song2.mp3
??? Hindi/
?   ??? Song3.mp3
?   ??? Song4.mp3
??? Favourites.m3u
??? Reports/
    ??? Playlist_Report_20241201.html
```

### 7. Data Storage

- **Mappings**: `%APPDATA%\SpotifyLocalSync\mappings.json`
- **Tokens**: `%APPDATA%\SpotifyLocalSync\tokens.json`
- **Reports**: `Music\Reports\` folder

### 8. Building and Running

1. Install dependencies (already added via NuGet):
   - SpotifyAPI.Web
   - Newtonsoft.Json  
   - CommunityToolkit.Mvvm

2. Update the Spotify Client ID (step 2 above)

3. Build and run:
   ```bash
   dotnet build
   dotnet run
   ```

The application will open and you can start by authenticating with Spotify.

## Support

For issues with Spotify authentication, check:
1. Your Client ID is correct
2. Redirect URI is exactly `http://localhost:5000/callback`
3. Your Spotify app is not in development mode restrictions

Happy syncing! ??