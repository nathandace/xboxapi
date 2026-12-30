# Xbox API

A robust, production-ready .NET Web API for Xbox Live authentication and data retrieval with improved reliability, performance, and maintainability.

## 🛠️ Prerequisites

### Development
- .NET SDK
- Visual Studio 2022 or VS Code

### Raspberry Pi Deployment
- Raspberry Pi 4 (recommended) with ARM64 OS
- .NET Runtime (automatically handled by deployment script)

## 📦 Quick Start

### Local Development

1. **Clone and navigate to project folder**:
   ```bash
   cd XboxApi
   ```

2. **Run the application**:
   ```bash
   dotnet run
   ```

3. **Open Management UI**: http://localhost:5000

   **Alternative**: View API documentation at http://localhost:5000/swagger

## 👤 User Authentication

The Xbox API requires users to authenticate with their Microsoft accounts to access Xbox Live data. The built-in web interface makes this process straightforward.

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
   # Update PI_HOST and PI_NAME variables
   ```

2. **Deploy to Pi**:
   ```bash
   ./deploy.sh
   ```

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
- `GET /xbox/friends/{username}` - Get friends list
- `GET /xbox/games/{username}` - Get recent games
- `GET /xbox/status/{username}` - Get comprehensive status
- `GET /xbox/status` - **Main endpoint for Home Assistant**
- `GET /xbox/family` - What each family member is doing, on any device
- `GET /xbox/history?days={days}` - Who played what and when, up to 90 days back
- `GET /xbox/status-all` - Get all users' status
- `GET /xbox/game/{gameId}/players` - Get players in specific game

### User Management
- `GET /api/users` - List authenticated users
- `DELETE /api/users/{username}` - Remove user

### System
- `GET /health` - Health check
- `GET /metrics` - Performance metrics
- `GET /api/config` - Get cover art configuration
- `PUT /api/config` - Update cover art configuration

## 🏥 Health Monitoring

The API includes comprehensive health monitoring:

```bash
# Check overall health
curl http://localhost:5000/health

# Get detailed metrics
curl http://localhost:5000/metrics
```

### Metrics Include:
- Request statistics (total, success, failure rates)
- Response times and performance
- Memory usage and garbage collection
- HTTP client connection pooling stats
- Cache hit rates
- Token refresh statistics

## 📊 Home Assistant Integration

Configure your Home Assistant to use the Xbox API:

```yaml
rest:
  - resource: "http://192.168.1.10:5000/xbox/status"
    scan_interval: 60
    timeout: 30
    headers:
      User-Agent: "Home Assistant Xbox Integration"
```

For detailed Home Assistant configuration examples and dashboard cards, see the [Home Assistant Integration Guide](XboxApi/HomeAssist/README.md).

## 🛠️ Development

### Project Structure
```
XboxApi/
├── Controllers/          # API controllers
├── Services/            # Business logic and Xbox API calls
├── Models/              # Data models and responses
├── HomeAssist/          # Home Assistant configuration files
└── wwwroot/             # Static web files
```

### Key Services
- `XboxAuthService`: Token management and OAuth flow
- `XboxApiService`: Xbox Live API calls with retry policies
- `MetricsService`: Performance and usage tracking
- `XboxApiHealthCheck`: Service health monitoring

### Adding New Features
1. Create models in `Models/`
2. Add service methods in `Services/`
3. Create controller endpoints in `Controllers/`
4. Update health checks if needed

## 🐳 Production Deployment

The deployment script creates a systemd service with:
- Automatic restart on failure
- Resource limits
- Log rotation
- Service monitoring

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
- **Family**: What everyone in your Xbox family group is doing now, updated every minute
- **Play History**: Who played what, for how long, and when they stopped each night
- **Accounts**: Add or remove Microsoft accounts, with a warning if one needs to sign in again
- **Cover Art**: Optional Giant Bomb API key for game artwork

### Play History
- The app checks once a minute and records only while it is running, so times are accurate to about a minute
- A day runs from 5 AM to 5 AM, so playing past midnight counts towards the evening before
- A game left open on a console that is still on counts as playing
- History is kept for 90 days in `history.json`, next to `tokens.json`. Delete that file while the app is stopped to erase it
- The API has no login, so anyone on your network can read it. Do not expose the app to the internet

### Cover Art Configuration
1. Get a free API key from [Giant Bomb API](https://www.giantbomb.com/api/)
2. Enter it under "Settings", then "Cover art"
3. Save to show game covers on the page and in Home Assistant

## 📝 Logging

Logs are written to:
- **Console**: Structured logs during development
- **systemd**: Available via `journalctl` in production

### Log Levels:
- **Information**: Normal operations
- **Warning**: Retry attempts, circuit breaker events
- **Error**: Failed operations, exceptions
- **Debug**: Detailed HTTP requests (development only)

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
   curl http://localhost:5000/metrics
   # Check memory section
   ```

4. **Connection errors**:
   ```bash
   curl http://localhost:5000/health
   # Check Xbox API health status
   ```

5. **Token issues**:
   ```bash
   curl http://localhost:5000/api/users
   # Check user authentication status
   ```

6. **Cover art not working**:
   - Verify Giant Bomb API key is valid and saved
   - Check that "Enable Cover Art" is turned on
   - Some games may not have cover art available

## 📈 Performance

Typical performance characteristics:
- **Memory**: 30-60MB under normal load
- **Response Time**: <100ms for cached responses
- **Startup Time**: <5 seconds
- **Connection Pool**: Automatically managed, no manual cleanup needed

## 🤝 Contributing

1. Fork the repository
2. Create a feature branch
3. Make your changes
4. Test thoroughly
5. Submit a pull request

## 📄 License

MIT License

---

**Need Help?** Check the health endpoint first, then review the logs. The API includes comprehensive error reporting and diagnostics.