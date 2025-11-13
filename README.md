# CS2 Country Blacklist

A CounterStrikeSharp plugin that blocks players connecting from specific countries. The plugin uses MaxMind's GeoLite2 Country database to detect a player's origin during authorization and kicks them before they can join the server.

## Features

- Uses MaxMind GeoLite2 to map player IPs to ISO country codes
- Configurable blacklist of ISO 3166-1 alpha-2 codes (e.g., `RU`, `IR`)
- Customizable kick message with `{player}`, `{country}`, and `{ip}` placeholders
- Optional verbose logging for allowed connections
- Graceful handling of missing or outdated GeoIP databases

## Prerequisites

1. **CounterStrikeSharp** 1.0.346 or newer installed on your CS2 server.
2. **.NET 8 SDK** on the build machine (`dotnet --version` should report 8.0+ / 10.0 preview).
3. **GeoLite2 Country** database from MaxMind. You need a free MaxMind account and license key to download it. Place the `.mmdb` file where the plugin can read it.

## Configuration

1. Copy `config/cs2-country-blacklist.example.json` to your server's CounterStrikeSharp config folder:
   `csgo/addons/counterstrikesharp/configs/plugins/Cs2CountryBlacklist/cs2-country-blacklist.json`
2. Update the fields:
   - `geoip_database_path`: File path to `GeoLite2-Country.mmdb`. Relative paths resolve against the plugin directory. Example: `../../3rd_party/GeoLite2-Country.mmdb`.
   - `blacklisted_country_codes`: ISO codes to block.
   - `kick_message`: Optional message shown to the player. Tokens:
     - `{player}` ➜ player name
     - `{country}` ➜ ISO code
     - `{ip}` ➜ resolved IP (without port)
   - `log_allowed_connections`: Set `true` to emit debug logs for every allowed join.

If the GeoLite database is missing or unreadable, the plugin logs a warning and allows everyone until the issue is fixed.

## Building

```powershell
cd C:\path\to\cs2-IP-blacklist\src
 dotnet restore
 dotnet publish -c Release -o ..\build
```

Copy the contents of `build` (the DLL plus dependency files) into `csgo/addons/counterstrikesharp/plugins/Cs2CountryBlacklist/` on the server. Also copy `GeoLite2-Country.mmdb` to the location referenced in your config (for example the same folder).

## How It Works

1. When a client is authorized by Steam, the plugin grabs their IP from `CCSPlayerController`.
2. The IP is looked up in the GeoLite2 database using `MaxMind.GeoIP2`.
3. If the resulting ISO code is in your blacklist, the plugin executes `kickid` with the configured message and disconnects the player with `NETWORK_DISCONNECT_KICKED`.
4. Successful lookups for non-blacklisted countries optionally log at debug level.

## Notes

- Keep your GeoLite2 database fresh; MaxMind updates it weekly. Replace the `.mmdb` file and reload the plugin to pick up changes.
- Empty `blacklisted_country_codes` means nobody will be blocked.
- The repository already includes `3rd_party/GeoLite2-Country.mmdb`. Ensure you have the appropriate MaxMind license to use it on your server.

## Troubleshooting

- **`GeoLite2 database file was not found`**: The path in config is wrong or file permissions are missing.
- **Players are not kicked**: Confirm their ISO code is actually listed and the database contains their IP range.
- **Build errors about packages**: Run `dotnet restore` or ensure your NuGet feed can access `CounterStrikeSharp.API` and `MaxMind.GeoIP2`.
