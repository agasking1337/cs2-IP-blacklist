# IP-blacklist

A CounterStrikeSharp plugin that blocks players connecting from specific countries. The plugin uses MaxMind's GeoLite2 Country database to detect a player's origin during authorization and kicks them before they can join the server.

## Installation
1. Download the latest release ZIP from the repository releases.

2. Extract the archive. Inside you will find a folder named `IP-blacklist` containing the plugin DLL and required files.

3. Upload the entire `IP-blacklist` folder to your server into:

   `csgo/addons/counterstrikesharp/plugins/`

4. Start the server once. CounterStrikeSharp will generate:

   `csgo/addons/counterstrikesharp/configs/plugins/IP-blacklist/IP-blacklist.json`

5. Edit `IP-blacklist.json` to set:

   - `blacklisted_country_codes` – ISO codes to block (e.g. `RU`, `IR`, `RO`).
   - `kick_message` – message shown to kicked players.

## How it works

1. When a client is authorized, the plugin reads their IP.
2. The IP is looked up in the GeoLite2 database (MaxMind GeoIP2).
3. If the resolved country code is in `blacklisted_country_codes`, the player is kicked with your configured message.
