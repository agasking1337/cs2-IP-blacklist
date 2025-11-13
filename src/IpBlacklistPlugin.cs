using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Entities;
using CounterStrikeSharp.API.Modules.Utils;
using CounterStrikeSharp.API.ValveConstants.Protobuf;
using MaxMind.GeoIP2;
using MaxMind.GeoIP2.Exceptions;
using Microsoft.Extensions.Logging;

namespace IpBlacklist;

public sealed class IpBlacklistPlugin : BasePlugin, IPluginConfig<IpBlacklistConfig>
{
    private readonly object _databaseLock = new();
    private DatabaseReader? _databaseReader;
    private HashSet<string> _blockedCountries = new(StringComparer.OrdinalIgnoreCase);

    public IpBlacklistConfig Config { get; set; } = new();

    public override string ModuleName => "IP-blacklist";
    public override string ModuleVersion => "1.0.0";
    public override string ModuleAuthor => "aga";
    public override string ModuleDescription => "Removes players from configured countries using MaxMind GeoLite2";

    public override void Load(bool hotReload)
    {
        Logger.LogInformation("Loading IP-blacklist plugin (hotReload: {HotReload}).", hotReload);
        RegisterListener<Listeners.OnClientAuthorized>(OnClientAuthorized);
    }

    public override void Unload(bool hotReload)
    {
        base.Unload(hotReload);
        DisposeDatabase();
    }

    public void OnConfigParsed(IpBlacklistConfig config)
    {
        Config = config;
        _blockedCountries = config.BlacklistedCountryCodes
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .Select(code => code.Trim().ToUpperInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Logger.LogInformation(
            "Country blacklist config parsed. GeoIP path: {GeoIpPath}, blacklisted countries: {Count}, log_allowed_connections: {LogAllowedConnections}.",
            config.GeoIpDatabasePath,
            _blockedCountries.Count,
            config.LogAllowedConnections);

        if (_blockedCountries.Count == 0)
        {
            Logger.LogWarning("Country blacklist is empty. Nobody will be blocked until you update the config.");
        }

        TryLoadDatabase();
    }

    private void OnClientAuthorized(int playerSlot, SteamID steamId)
    {
        if (_blockedCountries.Count == 0)
        {
            if (Config.LogAllowedConnections)
            {
                Logger.LogInformation("OnClientAuthorized called for slot {Slot}, but blacklist is empty.", playerSlot);
            }
            return;
        }

        var reader = _databaseReader;
        if (reader is null)
        {
            if (Config.LogAllowedConnections)
            {
                Logger.LogInformation("GeoIP database not loaded. Skipping authorization check for slot {Slot}.", playerSlot);
            }

            return;
        }

        var player = Utilities.GetPlayerFromSlot(playerSlot);
        if (player is null || !player.IsValid)
        {
            if (Config.LogAllowedConnections)
            {
                Logger.LogInformation("OnClientAuthorized: no valid player found for slot {Slot}.", playerSlot);
            }
            return;
        }

        var ipAddress = player.IpAddress;
        if (string.IsNullOrWhiteSpace(ipAddress))
        {
            if (Config.LogAllowedConnections)
            {
                Logger.LogInformation("OnClientAuthorized: player {Player} has no IP address.", player.PlayerName);
            }
            return;
        }

        if (Config.LogAllowedConnections)
        {
            Logger.LogInformation("OnClientAuthorized: processing player {Player} ({SteamId}) with IP {IpAddress}.",
                player.PlayerName,
                player.AuthorizedSteamID?.SteamId64,
                ipAddress);
        }

        if (!TryResolveCountry(reader, ipAddress, out var countryCode))
        {
            if (Config.LogAllowedConnections)
            {
                Logger.LogInformation("Unable to resolve geo information for {Player} ({IpAddress}).", player.PlayerName, ipAddress);
            }

            return;
        }

        if (Config.LogAllowedConnections)
        {
            Logger.LogInformation("Resolved IP {IpAddress} for player {Player} to country {Country}.", ipAddress, player.PlayerName, countryCode);
        }

        if (!_blockedCountries.Contains(countryCode))
        {
            if (Config.LogAllowedConnections)
            {
                Logger.LogInformation("Allowing {Player} from {Country}.", player.PlayerName, countryCode);
            }

            return;
        }

        KickPlayer(player, countryCode, ipAddress);
    }

    private bool TryResolveCountry(DatabaseReader reader, string ip, out string countryCode)
    {
        countryCode = string.Empty;
        if (!TryParseIp(ip, out var address) || address is null)
        {
            return false;
        }

        try
        {
            var response = reader.Country(address);
            var isoCode = response?.Country?.IsoCode;
            if (string.IsNullOrEmpty(isoCode))
            {
                return false;
            }

            countryCode = isoCode.ToUpperInvariant();
            return true;
        }
        catch (AddressNotFoundException)
        {
            return false;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Failed to resolve GeoIP data for {Ip}.", ip);
            return false;
        }
    }

    private static bool TryParseIp(string input, out IPAddress? address)
    {
        address = IPAddress.None;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var candidate = input.Trim();
        if (candidate.StartsWith("[", StringComparison.Ordinal))
        {
            var closing = candidate.IndexOf(']');
            if (closing > 1)
            {
                candidate = candidate.Substring(1, closing - 1);
            }
        }
        else
        {
            var colonIndex = candidate.LastIndexOf(':');
            if (colonIndex > -1)
            {
                candidate = candidate[..colonIndex];
            }
        }

        return IPAddress.TryParse(candidate, out address);
    }

    private void KickPlayer(CCSPlayerController player, string countryCode, string ipAddress)
    {
        var message = BuildKickMessage(player, countryCode, ipAddress);
        Logger.LogInformation("Blocking {Player} ({SteamId}) from {Country} ({Ip}).", player.PlayerName, player.AuthorizedSteamID?.SteamId64, countryCode, ipAddress);

        var sanitizedMessage = message.Replace('"', '\'');
        Server.ExecuteCommand($"kickid {player.UserId} \"{sanitizedMessage}\"");
        player.Disconnect(NetworkDisconnectionReason.NETWORK_DISCONNECT_KICKED);
    }

    private string BuildKickMessage(CCSPlayerController player, string countryCode, string ipAddress)
    {
        if (string.IsNullOrWhiteSpace(Config.KickMessage))
        {
            return $"Connections from {countryCode} are blocked.";
        }

        return Config.KickMessage
            .Replace("{player}", player.PlayerName ?? "unknown", StringComparison.OrdinalIgnoreCase)
            .Replace("{country}", countryCode, StringComparison.OrdinalIgnoreCase)
            .Replace("{ip}", ipAddress, StringComparison.OrdinalIgnoreCase);
    }

    private void TryLoadDatabase()
    {
        lock (_databaseLock)
        {
            DisposeDatabase();

            var resolvedPath = ResolveDatabasePath(Config.GeoIpDatabasePath);
            if (!File.Exists(resolvedPath))
            {
                Logger.LogWarning("GeoLite2 database file was not found at {Path}.", resolvedPath);
                return;
            }

            try
            {
                _databaseReader = new DatabaseReader(resolvedPath);
                Logger.LogInformation("Loaded GeoLite2 database from {Path}.", resolvedPath);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Unable to load GeoLite2 database from {Path}.", resolvedPath);
                _databaseReader = null;
            }
        }
    }

    private string ResolveDatabasePath(string configuredPath)
    {
        if (Path.IsPathRooted(configuredPath))
        {
            return configuredPath;
        }

        return Path.Combine(ModuleDirectory, configuredPath);
    }

    private void DisposeDatabase()
    {
        lock (_databaseLock)
        {
            _databaseReader?.Dispose();
            _databaseReader = null;
        }
    }
}
