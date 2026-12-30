# Xbox API

See what everyone in your Xbox family group is playing, how long they have played, and how late they stopped. One parent signs in, and nobody else has to. It runs on a Raspberry Pi or any computer, with a web page and an API for Home Assistant.

## 🛠️ Prerequisites

### Development
- .NET 9 SDK
- Visual Studio 2022 or VS Code

### Raspberry Pi Deployment
- Raspberry Pi 4 (recommended) with a 64-bit OS
- SSH access to the Pi, and Bash on your computer (Git Bash on Windows)
- Nothing to install on the Pi, because the app is deployed with .NET included

## 📦 Quick Start

### Local Development

1. **Clone and navigate to project folder**:
   ```bash
   git clone https://github.com/nathandace/xboxapi.git
   cd xboxapi/XboxApi
   ```

2. **Run the application**:
   ```bash
   dotnet run
   ```

3. **Open Management UI**: http://localhost:5000

   **API reference**: http://localhost:5000/swagger, also linked at the bottom of the page. It is generated from the code

## 👤 User Authentication

The app reads Xbox Live with a Microsoft account that you sign in on its page.

### Adding Your First User

1. **Open the page**: Navigate to http://localhost:5000
2. **Click "Sign in with Microsoft"**: This shows a short code and opens a Microsoft sign-in window
3. **Sign in as a parent**: Enter the code if Microsoft asks for it. You can also open the link on another device. Check the account shown, because Microsoft may pick whichever one the browser already uses
4. **Done**: The page notices when you finish and shows your family

### Authentication Notes

- **Staying Signed In**: The app renews its sign-in by itself. If Microsoft ever refuses, the page says so and offers "Sign in again"
- **Family**: Sign in once as a parent. Everyone in your Xbox family group is then monitored without signing in themselves
- **Hidden Members**: If someone always looks offline, their privacy settings may be hiding them from you. Add them as a friend or change that setting
- **Multiple Users**: To monitor people outside your family group, add their accounts by repeating the process

### Raspberry Pi Deployment

1. **Update deployment script** with your Pi's IP:
   ```bash
   nano deploy.sh
   # Update PI_HOST and PI_NAME, and PI_USER and PI_PATH if your username is not admin
   ```

2. **Deploy to Pi**:
   ```bash
   ./deploy.sh
   ```

   This updates only the app. Sign-ins (`tokens.json`) and play history (`history.json`) on the Pi are left alone, so on a new Pi, sign in on its page after deploying.

3. **Access API**: http://YOUR_PI_IP:5000

## 🔧 API Endpoints

### Authentication
- `POST /auth/device` - Start sign-in; returns the code to enter, the page to enter it on, and a `flowId`
- `POST /auth/device/poll?flowId={flowId}` - Check the sign-in every `interval` seconds until `status` is `complete`
- `GET /auth/status?username={username}` - Check auth status
- `POST /auth/refresh?username={username}` - Refresh tokens

### Xbox Data
- `GET /xbox/profile/{username}` - Get Xbox profile
- `GET /xbox/presence/{username}` - Get Xbox presence
- `GET /xbox/friends/{username}` - Get friends' Xbox user ids (Xbox does not send their names here)
- `GET /xbox/games/{name}` - Get recent games and the gamerscore earned in each
- `GET /xbox/status/{username}` - Get profile, presence and recent games together
- `GET /xbox/status` - **Main endpoint for Home Assistant**
- `GET /xbox/family` - What each family member is doing, on any device, with their profile picture and gamerscore in that game
- `GET /xbox/history?days={days}` - Who played what and when, up to 90 days back
- `GET /xbox/status-all` - Get profile and presence for every signed-in account
- `GET /xbox/game/{gameId}/players` - Get players in specific game

`{username}` is a signed-in account, as listed by `/api/users`. `{name}` can also be the gamertag of anyone in the family group.

### User Management
- `GET /api/users` - List authenticated users
- `DELETE /api/users/{username}` - Remove user

### System
- `GET /health` - Whether the app is running, and how many sign-ins are valid

## 📊 Home Assistant Integration

Configure your Home Assistant to use the Xbox API:

```yaml
rest:
  - resource: "http://YOUR_PI_IP:5000/xbox/status"
    scan_interval: 60
    timeout: 30
    sensor:
      - name: "Xbox Active Game"
        value_template: "{{ value_json.activeGame.name }}"
```

For detailed Home Assistant configuration examples and dashboard cards, see the [Home Assistant Integration Guide](XboxApi/HomeAssist/README.md).

## 🛠️ Development

### Project Structure
```
XboxApi/
├── Controllers/          # API controllers
├── Services/            # Sign-in, Xbox API calls and play history
├── Models/              # Data models and responses
├── HomeAssist/          # Home Assistant configuration files
└── wwwroot/             # The web page
XboxApi.Tests/           # Tests, with Microsoft and Xbox Live stubbed
deploy.sh                # Deploys to a Raspberry Pi
```

### Key Services
- `XboxAuthService`: Microsoft sign-in, and storing and renewing tokens
- `XboxApiService`: Xbox Live calls, the family group, cover art and pictures
- `HistoryRecorder` and `HistoryService`: Check once a minute, and keep the play history

### Running the Tests
From the repository folder. No Xbox account is needed.
```bash
dotnet test
```

### Adding New Features
1. Create models in `Models/`
2. Add service methods in `Services/`
3. Create controller endpoints in `Controllers/`
4. Add tests in `XboxApi.Tests/`
5. Update this file and `XboxApi/HomeAssist/` if they describe what you changed

## 🐳 Production Deployment

The deployment script creates a systemd service with:
- Automatic start with the Pi, and restart on failure
- A 200 MB memory limit
- Logs in the systemd journal

### Service Management
```bash
# Check status
sudo systemctl status xbox-api-dotnet

# View logs
sudo journalctl -u xbox-api-dotnet -f

# Restart service
sudo systemctl restart xbox-api-dotnet

# Stop service
sudo systemctl stop xbox-api-dotnet
```

## 🎮 Web Management Interface

The Xbox API includes a built-in web interface for easy management:

### Features
- **Playing Now**: Each person's game, how long they have been playing, their total for today, and their gamerscore in that game. Updates every minute
- **Everyone Else**: When they were last seen, on what, and how long they played today
- **Play History**: A timeline of each day, with the hours after midnight shaded, so a late night stands out. Select a person's row for exact times
- **Accounts**: Add or remove Microsoft accounts, with a warning if one needs to sign in again
- **Light and Dark**: Follows your device until you use the button at the top, which each device remembers
- **Pictures**: Cover art and profile pictures from Xbox, with nothing to set up

### Play History
- A break shorter than 10 minutes, such as changing games, counts as playing
- The app checks once a minute and records only while it is running, so times are accurate to about a minute
- A day runs from 5 AM to 5 AM, so playing past midnight counts towards the evening before
- A game left open on a console that is still on counts as playing
- History is kept for 90 days in `history.json`, next to `tokens.json`. Delete that file while the app is stopped to erase it
- The API has no login, so anyone on your network can read it. Do not expose the app to the internet

## 📝 Logging

The app logs to the console, which systemd keeps on the Pi. See them with `sudo journalctl -u xbox-api-dotnet -f`.

- **Information**: Normal operations, including every request. Requests can include usernames, which may be email addresses
- **Warning**: Retries, rejected tokens, and pictures or gamerscore that could not be read
- **Error**: Failed operations, exceptions

## 🚨 Troubleshooting

### Common Issues:

1. **Authentication Failed**:
   - Check under Settings that the right Xbox account was signed in
   - Finish signing in within 15 minutes, before the code expires
   - Try clearing browser cookies for Microsoft login
   - If the popup was blocked, use the link shown next to the code

2. **Service won't start**:
   ```bash
   sudo journalctl -u xbox-api-dotnet --no-pager -l
   ```

3. **High memory usage**:
   ```bash
   ps -o rss= -C XboxApi
   # Memory in KB. About 145000 is normal, and systemd restarts the app if it goes over its 200 MB limit
   ```

4. **Connection errors**:
   ```bash
   curl http://localhost:5000/health
   # Checks that the app is running, not that Xbox Live can be reached
   ```

5. **Token issues**:
   ```bash
   curl http://localhost:5000/api/users
   # Check user authentication status
   ```

6. **Cover art or gamerscore missing**:
   - Some games and apps have no artwork on Xbox. The page shows the player's profile picture instead
   - Apps such as YouTube have no gamerscore, and privacy settings can hide it

7. **Recent games empty for a family member**:
   - Their privacy settings may be hiding them from you

## 📈 Performance

Measured on a Raspberry Pi:
- **Memory**: About 145 MB
- **Response Time**: A few milliseconds when cached, which lasts 30 seconds. Otherwise usually under a second, while it asks Xbox
- **Startup Time**: About 1 second

## 🤝 Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md).

### Contributors
- [JarwienNL](https://github.com/JarwienNL) worked out how to fix recent games, and suggested profile pictures and game progress

## 📄 License

MIT License

---

**Need Help?** Check the health endpoint first, then review the logs.