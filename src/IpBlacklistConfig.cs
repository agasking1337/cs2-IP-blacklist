using System.Collections.Generic;
using System.Text.Json.Serialization;
using CounterStrikeSharp.API.Core;

namespace IpBlacklist;

public sealed class IpBlacklistConfig : IBasePluginConfig
{
    [JsonPropertyName("version")]
    public int Version { get; set; } = 1;

    [JsonPropertyName("geoip_database_path")]
    public string GeoIpDatabasePath { get; set; } = "GeoLite2-Country.mmdb";

    [JsonPropertyName("blacklisted_country_codes")]
    public List<string> BlacklistedCountryCodes { get; set; } =
    [
        "RU",
        "CN",
        "TR"
    ];

    [JsonPropertyName("kick_message")]
    public string KickMessage { get; set; } = "Connections from {country} are blocked on this server.";

    [JsonPropertyName("log_allowed_connections")]
    public bool LogAllowedConnections { get; set; } = false;
}
