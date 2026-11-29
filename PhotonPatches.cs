using System;
using System.IO;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using Photon.Voice;
using Photon.Voice.PUN;
using Platforms;

namespace BetterCustomServer
{
    internal sealed class PhotonRoute
    {
        internal string AppId;
        internal string Region;
        internal bool China;
        internal bool Disabled;
        internal bool ChinaIdMissing;

        internal static PhotonRoute FromConfig(bool voice, ServerConfig config)
        {
            string region = config.Region;
            bool china = region == "cn";
            if (voice)
            {
                return new PhotonRoute { AppId = config.VoiceId, Region = china ? BetterCustomServer.DefaultRegion : region,
                    Disabled = config.VoiceId == null || !BetterCustomServer.UseVoice.Value };
            }
            string id = china ? config.ChinaId : null;
            bool missing = china && id == null;
            return new PhotonRoute { AppId = id ?? config.GlobalId, Region = missing ? BetterCustomServer.DefaultRegion : region,
                China = china && !missing, ChinaIdMissing = missing };
        }

        internal AppSettings Apply(AppSettings original, bool voice, bool discoverRegions)
        {
            var copy = original.CopyTo(new AppSettings());
            if (voice) copy.AppIdVoice = AppId;
            else copy.AppIdRealtime = AppId;
            copy.FixedRegion = discoverRegions ? "" : Region;
            copy.Server = China ? "ns.photonengine.cn" : "ns.photonengine.io";
            copy.Port = 0;
            copy.UseNameServer = true;
            copy.AuthMode = AuthModeOption.AuthOnce;
            return copy;
        }
    }

    [HarmonyPatch]
    internal static class PhotonPatches
    {
        private static PhotonRoute Read(bool voice)
        {
            try { return PhotonRoute.FromConfig(voice, LobbyConfigSync.Resolve(!voice)); }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is FormatException)
            {
                BetterCustomServer.Log.LogWarning(BetterCustomServer.Text("Photon AppId 无效或无法读取。", "Invalid or unreadable Photon AppId."));
                return new PhotonRoute { Disabled = true };
            }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(LoadBalancingClient), nameof(LoadBalancingClient.ConnectUsingSettings))]
        private static bool Connect(LoadBalancingClient __instance, ref AppSettings appSettings)
        {
            bool voice = __instance is LoadBalancingTransport && __instance.ClientType == ClientAppType.Voice;
            if ((!voice && __instance != PhotonNetwork.NetworkingClient) || appSettings == null) return true;
            var route = Read(voice);
            if (route.Disabled) return false;
            if (route.ChinaIdMissing) BetterCustomServer.Log.LogWarning(BetterCustomServer.Text("缺少国区 PUN AppId，尝试使用国际区配置。", "China PUN AppId missing. Falling back to global settings."));
            if (route.AppId == null)
            {
                if (appSettings.IsDefaultNameServer && __instance.NameServerHost == "ns.photonengine.cn") __instance.NameServerHost = "ns.photonengine.io";
                return true;
            }
            var stock = PhotonNetwork.PhotonServerSettings.AppSettings;
            if (string.Equals(route.AppId, stock.AppIdRealtime, StringComparison.OrdinalIgnoreCase) || string.Equals(route.AppId, stock.AppIdVoice, StringComparison.OrdinalIgnoreCase))
            {
                BetterCustomServer.Log.LogError(BetterCustomServer.Text("请使用自己的 Photon AppId。", "Use your own Photon AppId."));
                return false;
            }
            if (!PlatformManager.instance || !PlatformManager.instance.IsInitialised()) return false;
            bool discover = !voice && string.IsNullOrEmpty(appSettings.FixedRegion) && UnityEngine.Object.FindFirstObjectByType<MenuPageRegions>();
            appSettings = route.Apply(appSettings, voice, discover);
            __instance.AuthValues = new AuthenticationValues(PlatformManager.instance.GetPlatformUserId());
            return true;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(VoiceFollowClient), "ConnectOrJoinVoice")]
        private static bool AllowVoice(VoiceFollowClient __instance) => !(__instance is PunVoiceClient) || !Read(true).Disabled;
    }
}
