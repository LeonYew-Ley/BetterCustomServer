using System;
using System.Runtime.CompilerServices;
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
        internal static string NameServer(bool china) => china ? "ns.photonengine.cn" : "ns.photonengine.io";

        internal static bool IsStockId(string id, AppSettings stock) => string.Equals(id, stock.AppIdRealtime, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(id, stock.AppIdVoice, StringComparison.OrdinalIgnoreCase);
        internal static PhotonRoute FromConfig(bool voice, ServerConfig config)
        {
            if (!config.Custom) return new PhotonRoute { Region = config.Region };
            bool china = config.Region == "cn";
            return new PhotonRoute {
                AppId = voice ? config.VoiceId : config.GameId,
                Region = voice && china ? BetterCustomServer.DefaultRegion : config.Region,
                China = !voice && china,
                Disabled = voice && (config.VoiceId == null || !BetterCustomServer.UseVoice.Value)
            };
        }

        internal AppSettings Apply(AppSettings original, bool voice)
        {
            if (AppId == null && (Region == null || original.FixedRegion == Region)) return original;
            var copy = original.CopyTo(new AppSettings());
            copy.FixedRegion = Region;
            if (AppId == null) return copy;
            if (voice) copy.AppIdVoice = AppId;
            else copy.AppIdRealtime = AppId;
            copy.Server = NameServer(China);
            copy.Port = 0;
            copy.UseNameServer = true;
            copy.AuthMode = AuthModeOption.AuthOnce;
            return copy;
        }
    }

    [HarmonyPatch]
    internal static class PhotonPatches
    {
        private static ServerConfig gameSettings = new ServerConfig();
        private sealed class HostOverride
        {
            internal string Original, Applied;
        }
        private static readonly ConditionalWeakTable<LoadBalancingClient, HostOverride> Hosts = new ConditionalWeakTable<LoadBalancingClient, HostOverride>();

        private static void RestoreHost(LoadBalancingClient client)
        {
            if (!Hosts.TryGetValue(client, out var previous)) return;
            if (client.NameServerHost == previous.Applied) client.NameServerHost = previous.Original;
            Hosts.Remove(client);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(LoadBalancingClient), nameof(LoadBalancingClient.ConnectUsingSettings))]
        private static bool Connect(LoadBalancingClient __instance, ref AppSettings appSettings)
        {
            bool voice = __instance is LoadBalancingTransport && __instance.ClientType == ClientAppType.Voice;
            if ((!voice && __instance != PhotonNetwork.NetworkingClient) || appSettings == null) return true;
            RestoreHost(__instance);
            if (!voice && RegionMenu.Discovering) return true;
            if (!voice) gameSettings = LobbyConfigSync.Resolve();
            var route = PhotonRoute.FromConfig(voice, gameSettings);
            if (route.Disabled) return false;
            if (route.AppId == null)
            {
                appSettings = route.Apply(appSettings, voice);
                return true;
            }
            var stock = PhotonNetwork.PhotonServerSettings.AppSettings;
            if (PhotonRoute.IsStockId(route.AppId, stock))
            {
                BetterCustomServer.Log.LogError(BetterCustomServer.Text("请使用自己的 Photon AppId。", "Use your own Photon AppId."));
                return false;
            }
            if (!PlatformManager.instance || !PlatformManager.instance.IsInitialised()) return false;
            appSettings = route.Apply(appSettings, voice);
            Hosts.Add(__instance, new HostOverride { Original = __instance.NameServerHost, Applied = appSettings.Server });
            __instance.AuthValues = new AuthenticationValues(PlatformManager.instance.GetPlatformUserId());
            return true;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(VoiceFollowClient), "ConnectOrJoinVoice")]
        private static bool AllowVoice(VoiceFollowClient __instance) => !(__instance is PunVoiceClient) || !PhotonRoute.FromConfig(true, gameSettings).Disabled;
    }
}
