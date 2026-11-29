using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Steamworks;
using UnityEngine;

namespace BetterCustomServer
{
    [BepInPlugin("errorawa.repo.customserver", "BetterCustomServer", "0.5.8")]
    public class BetterCustomServer : BaseUnityPlugin
    {
        internal const string DefaultRegion = "hk";
        internal static ConfigEntry<string> Region, GlobalId, ChinaId, VoiceId;
        internal static ConfigEntry<bool> UseVoice;
        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            Bind(Config);
            var harmony = new Harmony(Info.Metadata.GUID);
            try { harmony.PatchAll(typeof(BetterCustomServer).Assembly); }
            catch { harmony.UnpatchSelf(); throw; }
            SteamMatchmaking.OnLobbyCreated += LobbyConfigSync.OnCreated;
        }

        private void OnDestroy() => SteamMatchmaking.OnLobbyCreated -= LobbyConfigSync.OnCreated;

        private sealed class ServerRegions : AcceptableValueList<string>
        {
            internal ServerRegions() : base("asia", "au", "cae", "eu", "hk", "in", "jp", "ru", "rue", "za", "sa", "kr", "tr", "uae", "us", "usw", "ussc", "cn") { }

            public override object Clamp(object value)
            {
                string code = (value as string)?.Replace(" ", "");
                return IsValid(code) ? code : DefaultRegion;
            }
        }

        private static void Bind(ConfigFile config)
        {
            bool save = config.SaveOnConfigSet;
            config.SaveOnConfigSet = false;
            try
            {
                var oldChina = config.Bind("Server", "Use China Server", false, "");
                config.Remove(oldChina.Definition);
                config.Remove(config.Bind("Debug", "Language", "", "").Definition);
                config.Remove(config.Bind("Server", "Max Player Count", 8, "").Definition);
                config.Remove(config.Bind("Debug", "Log Output", true, "").Definition);
                GlobalId = config.Bind("Server", "Photon Pun Global AppId", "", "Your global Photon PUN application ID.");
                ChinaId = config.Bind("Server", "Photon Pun China AppId", "", "Your China PUN application ID for region cn. Falls back to Global in hk.");
                VoiceId = config.Bind("Server", "Photon Voice AppId", "", "Optional global Photon Voice application ID.");
                UseVoice = config.Bind("Server", "Use Voice Server", true, "Allow Photon Voice connections.");
                Region = config.Bind("Server", "Server Region", DefaultRegion, new ConfigDescription("Custom Photon region. cn uses China PUN and global Voice in hk.", new ServerRegions()));
                if (oldChina.Value) Region.Value = "cn";
                if (save) config.Save();
            }
            finally { config.SaveOnConfigSet = save; }
        }

        internal static string ReadId(ConfigEntry<string> entry, string directory, string filename)
        {
            string value = entry.Value?.Trim();
            if (string.IsNullOrEmpty(value))
            {
                string path = Path.Combine(directory, filename);
                if (File.Exists(path)) value = File.ReadAllText(path).Trim();
            }
            if (string.IsNullOrEmpty(value)) return null;
            if (Guid.TryParse(value, out Guid id) && id != Guid.Empty) return id.ToString();
            throw new FormatException(entry.Definition.Key);
        }

        internal static string Text(string chinese, string english)
        {
            if (LocalizationManager.instance)
            {
                string code = SemiFunc.LocaleGetCode();
                return string.Equals(code, "zh", StringComparison.OrdinalIgnoreCase) ||
                    (code != null && (code.StartsWith("zh-", StringComparison.OrdinalIgnoreCase) || code.StartsWith("zh_", StringComparison.OrdinalIgnoreCase))) ? chinese : english;
            }
            var system = Application.systemLanguage;
            return system == SystemLanguage.Chinese || system == SystemLanguage.ChineseSimplified || system == SystemLanguage.ChineseTraditional ? chinese : english;
        }
    }
}
