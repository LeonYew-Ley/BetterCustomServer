using System;
using System.IO;
using BepInEx.Configuration;
using HarmonyLib;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Steamworks;
using Steamworks.Data;

namespace BetterCustomServer
{
    internal static class LobbyConfigSync
    {
        internal const string Key = "BCS.Config";
        private static readonly AccessTools.FieldRef<SteamLobbyManager, Lobby> CurrentLobby = AccessTools.FieldRefAccess<SteamLobbyManager, Lobby>("currentLobby");
        private static Lobby publishedLobby;

        internal enum Role { None, Owner, Member }

        internal static Role Classify(ulong lobby, ulong owner, ulong self)
        {
            if (lobby == 0 || owner == 0 || self == 0) return Role.None;
            return owner == self ? Role.Owner : Role.Member;
        }

        private static Role GetRole(Lobby lobby) => !SteamClient.IsValid || !lobby.Id.IsValid ? Role.None : Classify(lobby.Id, lobby.Owner.Id, SteamClient.SteamId);

        internal static void OnCreated(Result result, Lobby lobby)
        {
            if (BetterCustomServer.EnableMod.Value && result == Result.OK && GetRole(lobby) == Role.Owner) Publish(lobby, Local());
        }

        private static ServerConfig Local() => ServerConfig.Local(@"C:\", RegionMenu.LocalCustomRegion, BetterCustomServer.Log.LogWarning);

        private static void Publish(Lobby lobby, ServerConfig settings)
        {
            if (lobby.SetData(Key, settings.Serialize())) publishedLobby = lobby;
            else BetterCustomServer.Log.LogWarning("Steam rejected BCS.Config. Guests may not reach this server.");
        }

        internal static void ClearPublished()
        {
            if (GetRole(publishedLobby) == Role.Owner && !publishedLobby.DeleteData(Key))
                BetterCustomServer.Log.LogWarning("Steam could not remove BCS.Config from the current lobby.");
        }

        internal static void OnDataChanged(Lobby lobby)
        {
            if (!BetterCustomServer.EnableMod.Value && lobby.Id == publishedLobby.Id && !string.IsNullOrEmpty(Read(lobby))) ClearPublished();
        }

        private static string Read(Lobby lobby) => lobby.GetData(Key);

        internal static ServerConfig Resolve()
        {
            var lobby = SteamLobbyManager.instance && SteamClient.IsValid ? CurrentLobby(SteamLobbyManager.instance) : default;
            var role = GetRole(lobby);
            if (lobby.Id.IsValid && role == Role.None) return new ServerConfig();
            return Select(role, () => Read(lobby), Local, settings => Publish(lobby, settings), BetterCustomServer.Log.LogWarning);
        }

        internal static ServerConfig Select(Role role, Func<string> readMetadata, Func<ServerConfig> readLocal, Action<ServerConfig> publish, Action<string> warn)
        {
            if (!BetterCustomServer.EnableMod.Value) return new ServerConfig();
            if (role == Role.Member)
            {
                var remote = ServerConfig.Parse(readMetadata(), warn);
                if (remote != null) return remote;
                warn("Missing or invalid BCS.Config. Using native Photon lobby settings.");
                return new ServerConfig();
            }
            var local = readLocal();
            if (role == Role.Owner) publish(local);
            return local;
        }
    }

    internal sealed class ServerConfig
    {
        internal string Region, GameId, VoiceId;
        internal bool Custom => GameId != null;

        internal static ServerConfig Local(string directory, string customRegion, Action<string> warn)
        {
            if (customRegion == null) return new ServerConfig();
            bool china = customRegion == "cn";
            string id = LocalGameId(directory, china);
            if (id == null) return Fallback(customRegion, warn);
            return new ServerConfig {
                Region = customRegion, GameId = id,
                VoiceId = BetterCustomServer.UseVoice.Value ? LocalVoiceId(directory) : null
            };
        }

        internal static string LocalGameId(string directory, bool china, bool throwOnError = false) => ReadLocalId(china ? BetterCustomServer.ChinaId : BetterCustomServer.GlobalId,
            directory, china ? "PhotonPunChina.txt" : "PhotonPunGlobal.txt", throwOnError);

        internal static string LocalVoiceId(string directory, bool throwOnError = false) => ReadLocalId(BetterCustomServer.VoiceId, directory, "PhotonVoice.txt", throwOnError);

        private static ServerConfig Fallback(string region, Action<string> warn)
        {
            string key = (region == "cn" ? BetterCustomServer.ChinaId : BetterCustomServer.GlobalId).Definition.Key;
            warn($"custom.{region}: missing, invalid or unreadable {key}. Using native Photon in {region}.");
            return new ServerConfig { Region = region };
        }

        private static string ReadLocalId(ConfigEntry<string> entry, string directory, string file, bool throwOnError)
        {
            try { return BetterCustomServer.ReadId(entry, directory, file); }
            catch (Exception error) when (!throwOnError && (error is IOException || error is UnauthorizedAccessException || error is FormatException)) { return null; }
        }

        internal string Serialize()
        {
            var data = new JObject { ["mode"] = Custom ? "Custom" : "Official" };
            if (Region != null) data["region"] = Region;
            if (Custom)
            {
                data["gameAppId"] = GameId;
                data["voiceAppId"] = VoiceId ?? "";
            }
            return data.ToString(Formatting.None);
        }

        internal static ServerConfig Parse(string json, Action<string> warn)
        {
            if (string.IsNullOrWhiteSpace(json) || json.Length > 2048) return null;
            try
            {
                var data = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                if (data["mode"]?.Type != JTokenType.String) return null;
                string mode = (string)data["mode"];
                var code = data["region"];
                if (code != null && (code.Type != JTokenType.String || Array.IndexOf(BetterCustomServer.RegionCodes, (string)code) < 0)) return null;
                string region = (string)code;
                if (mode == "Official") return new ServerConfig { Region = region };
                if (mode != "Custom" || region == null) return null;
                string game = ParseId(data["gameAppId"]);
                if (game == null) return Fallback(region, warn);
                return new ServerConfig { Region = region, GameId = game, VoiceId = ParseId(data["voiceAppId"]) };
            }
            catch (JsonException) { return null; }
        }

        private static string ParseId(JToken token) => token?.Type == JTokenType.String && Guid.TryParseExact((string)token, "D", out Guid id) && id != Guid.Empty ? id.ToString() : null;
    }
}
