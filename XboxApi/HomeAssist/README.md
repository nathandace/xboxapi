# Home Assistant Integration for Xbox API (.NET)

This folder contains Home Assistant configuration files for integrating with the .NET Xbox API.

## Files

### `home-assistant-rest-config.yaml`
REST sensor configuration to add to your Home Assistant `configuration.yaml` file. This creates sensors for:
- Xbox Active Game
- Xbox Active Players  
- Xbox Cover Art
- Xbox Family, and one sensor per child
- API Health Status

### `home-assistant-dashboard-cards.yaml`
Lovelace dashboard card examples for displaying Xbox gaming data with various layouts:
- Family card showing what each person is playing
- Simple status cards
- Now playing cards with cover art
- Health monitoring cards
- Complete gaming dashboards

## Setup Instructions

### 1. Configure REST Sensors

1. Open your Home Assistant `configuration.yaml` file
2. Copy the contents of `home-assistant-rest-config.yaml`. If you already have a `rest:` section, add the entries to it instead of starting a second one
3. **Important:** Update the resource URLs to match your deployment:
   - Development: `http://localhost:5000`
   - Production: `http://your-pi-ip:5000` (replace with your Raspberry Pi IP)
4. Restart Home Assistant

### 2. Add Dashboard Cards

1. Go to your Home Assistant dashboard
2. Edit dashboard → Add Card → Manual Card
3. Copy the lines under one name (such as `xbox_family_card:`) from `home-assistant-dashboard-cards.yaml`, without the name itself
4. Paste into the card configuration
5. Save the card

### 3. Optional: Add a Home Screen Image

The complete dashboard example shows `xbox-home.png` when nobody is playing. To use it, add your own image with that name to your Home Assistant `www` folder.

## Available Sensors

After configuration, you'll have these sensors:

| Sensor | Description |
|--------|-------------|
| `sensor.xbox_active_game` | Currently playing game name |
| `sensor.xbox_active_players` | List of active players |
| `sensor.xbox_cover_art` | Game cover art URL |
| `sensor.xbox_family` | Number of family members in a game, with everyone in the `members` attribute |
| `sensor.xbox_child_example` | What one child is playing; copy it for each child and set their gamertag |
| `sensor.xbox_api_health` | API health status |

Each person in the `members` attribute has a `gamertag`, `role`, `state`, `game`, `deviceType`, `richPresence`, `coverArtUrl`, `profilePicUrl`, `currentGamerscore`, `totalGamerscore` and `lastSeen`. Anything unknown is `null`.

## Automation Examples

The game sensor says `No Game` when nobody is playing.

### Notify when someone starts playing
```yaml
automation:
  - alias: "Xbox Game Started"
    trigger:
      platform: state
      entity_id: sensor.xbox_active_game
      from: "No Game"
    condition:
      condition: template
      value_template: "{{ trigger.to_state.state not in ['unavailable', 'unknown'] }}"
    action:
      service: notify.mobile_app_your_phone
      data:
        message: "{{ states('sensor.xbox_active_players') }} started playing {{ trigger.to_state.state }}"
```

### Notify when a child is playing after bedtime
Copy the "Xbox Child Example" sensor for each child first. It shows the game, or `Online` or `Offline`.
```yaml
automation:
  - alias: "Xbox After Bedtime"
    trigger:
      - platform: state
        entity_id: sensor.xbox_child_example
        to: ~
      - platform: time
        at: "22:00:00"
    condition:
      - condition: time
        after: "21:59:00"
        before: "05:00:00"
      - condition: template
        value_template: "{{ states('sensor.xbox_child_example') not in ['Online', 'Offline', 'unavailable', 'unknown'] }}"
    action:
      service: notify.mobile_app_your_phone
      data:
        message: "Still playing {{ states('sensor.xbox_child_example') }} at {{ now().strftime('%I:%M %p') }}"
```

### Log gaming sessions
```yaml
automation:
  - alias: "Log Xbox Gaming Session"
    trigger:
      platform: state
      entity_id: sensor.xbox_active_game
      to: "No Game"
    condition:
      condition: template
      value_template: "{{ trigger.from_state.state not in ['No Game', 'unavailable', 'unknown'] }}"
    action:
      service: logbook.log
      data:
        name: Xbox Gaming
        message: "Finished playing {{ trigger.from_state.state }}"
```

## Troubleshooting

### Sensors show "unavailable"
- Check that the Xbox API is running on the specified IP/port
- Verify network connectivity between Home Assistant and the API
- Check the API health endpoint: `http://your-api-ip:5000/health`

### Cover art not displaying
- Some games and apps have no artwork on Xbox
- Check the Xbox API web interface at `http://your-api-ip:5000`
- Verify there's an active game being played

### API timeout errors
- Increase the `timeout` value in the REST configuration
- Check Xbox API logs for authentication issues
- Ensure Xbox Live tokens are valid

## Need Help?

1. Check the Xbox API web interface for status and configuration
2. Review Xbox API logs for errors
3. Test API endpoints manually using curl or browser
4. Verify Home Assistant logs for REST sensor errors