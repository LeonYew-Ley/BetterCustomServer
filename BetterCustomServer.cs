using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Steamworks;
using UnityEngine;

namespace BetterCustomServer
{
    [BepInPlugin("errorawa.repo.customserver", "BetterCustomServer", "0.5.11")]
    [BepInDependency(MenuLibSettings.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    public class BetterCustomServer : BaseUnityPlugin
    {
        internal const string DefaultRegion = "hk";
        internal static readonly string[] RegionCodes = { "asia", "au", "cae", "eu", "hk", "in", "jp", "ru", "rue", "za", "sa", "kr", "tr", "uae", "us", "usw", "ussc", "cn" };
        internal static ConfigEntry<string> GlobalId, ChinaId, VoiceId;
        internal static ConfigEntry<bool> UseVoice;
        internal static ConfigEntry<bool> EnableMod;
        internal static readonly Dictionary<string, ConfigEntry<bool>> Regions = new Dictionary<string, ConfigEntry<bool>>();
        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            Bind(Config);
            var harmony = new Harmony(Info.Metadata.GUID);
            try { harmony.PatchAll(typeof(BetterCustomServer).Assembly); }
            catch { harmony.UnpatchSelf(); throw; }
            SteamMatchmaking.OnLobbyCreated += LobbyConfigSync.OnCreated;
            SteamMatchmaking.OnLobbyDataChanged += LobbyConfigSync.OnDataChanged;
            EnableMod.SettingChanged += OnEnableModChanged;
            if (Chainloader.PluginInfos.TryGetValue(MenuLibSettings.Guid, out var menuLib)) MenuLibSettings.TryRegister(menuLib?.Instance);
        }

        private void OnDestroy()
        {
            SteamMatchmaking.OnLobbyCreated -= LobbyConfigSync.OnCreated;
            SteamMatchmaking.OnLobbyDataChanged -= LobbyConfigSync.OnDataChanged;
            EnableMod.SettingChanged -= OnEnableModChanged;
        }

        private static void OnEnableModChanged(object sender, EventArgs args)
        {
            if (EnableMod.Value) return;
            RegionMenu.ResetSelection();
            PhotonPatches.ResetRoute();
            LobbyConfigSync.ClearPublished();
        }

        private static void Bind(ConfigFile config)
        {
            bool save = config.SaveOnConfigSet;
            config.SaveOnConfigSet = false;
            try
            {
                config.Remove(config.Bind("Server", "Use China Server", false, "").Definition);
                config.Remove(config.Bind("Debug", "Language", "", "").Definition);
                config.Remove(config.Bind("Server", "Max Player Count", 8, "").Definition);
                config.Remove(config.Bind("Debug", "Log Output", true, "").Definition);
                EnableMod = config.Bind("Server", "Enable Mod", true, "Enable custom regions, Photon routing and lobby sync. Reopen the region menu after changing this setting.");
                GlobalId = config.Bind("Server", "Photon Pun Global AppId", "", "Your global Photon PUN application ID.");
                ChinaId = config.Bind("Server", "Photon Pun China AppId", "", "Your China PUN application ID for custom.cn.");
                VoiceId = config.Bind("Server", "Photon Voice AppId", "", "Optional global Photon Voice application ID.");
                UseVoice = config.Bind("Server", "Use Voice Server", true, "Allow custom Photon Voice connections.");
                foreach (string code in RegionCodes)
                    Regions[code] = config.Bind("Custom Regions", code, code == "hk" || code == "cn", $"Show custom.{code} in the region menu.");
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
