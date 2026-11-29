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

        internal enum Role { None, Owner, Member }

        internal static Role Classify(ulong lobby, ulong owner, ulong self)
        {
            if (lobby == 0 || owner == 0 || self == 0) return Role.None;
            return owner == self ? Role.Owner : Role.Member;
        }

        private static Role GetRole(Lobby lobby) => !SteamClient.IsValid || !lobby.Id.IsValid ? Role.None : Classify(lobby.Id, lobby.Owner.Id, SteamClient.SteamId);

        internal static void OnCreated(Result result, Lobby lobby)
        {
            if (result != Result.OK || GetRole(lobby) != Role.Owner) return;
            try { Publish(lobby, ServerConfig.Local(@"C:\")); }
            catch (Exception error) when (error is IOException || error is FormatException || error is UnauthorizedAccessException)
            {
                BetterCustomServer.Log.LogWarning(BetterCustomServer.Text("本地 Photon 配置无效，未同步至大厅。", "Invalid local Photon configuration. Lobby settings were not published."));
            }
        }

        private static void Publish(Lobby lobby, ServerConfig settings)
        {
            if (!lobby.SetData(Key, settings.Serialize())) BetterCustomServer.Log.LogWarning(BetterCustomServer.Text("Steam 未接受大厅配置，房员可能会使用本地配置。", "Steam did not accept the lobby settings. Guests may use their local configuration."));
        }

        internal static ServerConfig Resolve(bool gameConnect)
        {
            var lobby = SteamLobbyManager.instance && SteamClient.IsValid ? CurrentLobby(SteamLobbyManager.instance) : default;
            return Select(GetRole(lobby), () => lobby.GetData(Key), () => ServerConfig.Local(@"C:\"),
                gameConnect ? (Action<ServerConfig>)(settings => Publish(lobby, settings)) : null);
        }

        internal static ServerConfig Select(Role role, Func<string> readMetadata, Func<ServerConfig> readLocal, Action<ServerConfig> publish)
        {
            if (role == Role.Member)
            {
                var remote = ServerConfig.Parse(readMetadata());
                if (remote != null) return remote;
            }
            var local = readLocal();
            if (role == Role.Owner) publish?.Invoke(local);
            return local;
        }
    }

    internal sealed class ServerConfig
    {
        internal string GlobalId, ChinaId, VoiceId, Region;

        internal static ServerConfig Local(string directory)
        {
            string region = BetterCustomServer.Region.Value;
            string china = ReadLocalId(BetterCustomServer.ChinaId, directory, "PhotonPunChina.txt", region == "cn");
            return new ServerConfig
            {
                Region = region, ChinaId = china,
                GlobalId = ReadLocalId(BetterCustomServer.GlobalId, directory, "PhotonPunGlobal.txt", region != "cn" || china == null),
                VoiceId = BetterCustomServer.UseVoice.Value ? ReadLocalId(BetterCustomServer.VoiceId, directory, "PhotonVoice.txt", false) : null
            };
        }

        private static string ReadLocalId(ConfigEntry<string> entry, string directory, string file, bool needed)
        {
            try { return BetterCustomServer.ReadId(entry, directory, file); }
            catch (Exception error) when (!needed && (error is IOException || error is UnauthorizedAccessException || error is FormatException)) { return null; }
        }

        internal string Serialize() => new JObject {
            ["globalAppId"] = GlobalId ?? "", ["chinaAppId"] = ChinaId ?? "", ["voiceAppId"] = VoiceId ?? "",
            ["region"] = Region, ["china"] = Region == "cn"
        }.ToString(Formatting.None);

        internal static ServerConfig Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json) || json.Length > 2048) return null;
            try
            {
                var data = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                if (data["region"]?.Type != JTokenType.String || data["china"]?.Type != JTokenType.Boolean) return null;
                string region = (string)data["region"];
                if (!BetterCustomServer.Region.Description.AcceptableValues.IsValid(region) || (bool)data["china"] != (region == "cn")) return null;
                if (!TryId(data["globalAppId"], out string global) || !TryId(data["chinaAppId"], out string china) || !TryId(data["voiceAppId"], out string voice)) return null;
                return new ServerConfig { Region = region, GlobalId = global, ChinaId = china, VoiceId = voice };
            }
            catch (JsonException) { return null; }
        }

        private static bool TryId(JToken token, out string value)
        {
            value = null;
            if (token?.Type != JTokenType.String) return false;
            string text = ((string)token).Trim();
            if (text.Length == 0) return true;
            if (!Guid.TryParseExact(text, "D", out Guid id) || id == Guid.Empty) return false;
            value = id.ToString();
            return true;
        }
    }
}
