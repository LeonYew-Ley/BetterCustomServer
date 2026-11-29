using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using ExitGames.Client.Photon;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace BetterCustomServer
{
    internal sealed class RegionLatency : MonoBehaviour
    {
        internal const string Probing = "…";
        private const int ParallelPings = 4;
        private const float DiscoverySeconds = 8f, PingSeconds = 8f, MenuBudgetSeconds = 45f;
        private static int runningPings;
        internal readonly Dictionary<string, MenuElementRegion> Rows = new Dictionary<string, MenuElementRegion>();
        private readonly List<LoadBalancingClient> clients = new List<LoadBalancingClient>(2);
        private readonly Queue<Region> pending = new Queue<Region>();
        private readonly List<Probe> active = new List<Probe>(ParallelPings);

        private sealed class Probe
        {
            private static readonly Action<RegionPinger, bool> SetAborted = AccessTools.MethodDelegate<Action<RegionPinger, bool>>(
                AccessTools.PropertySetter(typeof(RegionPinger), nameof(RegionPinger.Aborted)));
            internal readonly Region Region;
            internal readonly float Deadline = Time.realtimeSinceStartup + PingSeconds;
            private readonly RegionPinger pinger;
            internal volatile bool Complete;

            internal Probe(Region region)
            {
                Region = region;
                pinger = new RegionPinger(region, OnDone);
            }

            internal bool Start() => pinger.Start();

            internal void Cancel()
            {
                if (!Complete) SetAborted(pinger, true);
            }

            private void OnDone(Region region)
            {
                Complete = true;
                Interlocked.Decrement(ref runningPings);
            }
        }

        private IEnumerator Start()
        {
            if (!BetterCustomServer.EnableMod.Value) yield break;
            var server = PhotonNetwork.PhotonServerSettings;
            var settings = server ? server.AppSettings : null;
            var deadline = Time.realtimeSinceStartup + MenuBudgetSeconds;
            if (settings != null)
            {
                bool china = Rows.ContainsKey("cn");
                if (Rows.Count > (china ? 1 : 0)) StartCoroutine(Discover(false, settings));
                if (china) StartCoroutine(Discover(true, settings));
            }
            while (BetterCustomServer.EnableMod.Value && Time.realtimeSinceStartup < deadline && (clients.Count > 0 || pending.Count > 0 || active.Count > 0))
            {
                UpdatePings();
                while (pending.Count > 0 && Volatile.Read(ref runningPings) < ParallelPings)
                    StartPing(pending.Dequeue());
                yield return null;
            }
            ReleaseResources();
            foreach (var entry in Rows)
                if (entry.Value && entry.Value.textPing.text == Probing) SetResult(entry.Key, int.MaxValue);
        }

        private void UpdatePings()
        {
            for (int index = active.Count - 1; index >= 0; index--)
            {
                var probe = active[index];
                bool complete = probe.Complete;
                if (!complete && Time.realtimeSinceStartup < probe.Deadline) continue;
                if (!complete) probe.Cancel();
                SetResult(probe.Region.Code, complete ? probe.Region.Ping : int.MaxValue);
                active.RemoveAt(index);
            }
        }

        private void StartPing(Region region)
        {
            Interlocked.Increment(ref runningPings);
            try
            {
                var probe = new Probe(region);
                if (probe.Start())
                {
                    active.Add(probe);
                    return;
                }
            }
            catch (Exception error) { BetterCustomServer.Log.LogDebug(error.GetType().Name); }
            Interlocked.Decrement(ref runningPings);
            SetResult(region.Code, int.MaxValue);
        }

        private IEnumerator Discover(bool china, AppSettings settings)
        {
            var offered = new HashSet<string>();
            string id = ServerConfig.LocalGameId(@"C:\", china);
            if (id == null || PhotonRoute.IsStockId(id, settings))
            {
                MarkUnavailable(china, offered);
                yield break;
            }
            var client = new LoadBalancingClient(settings.Protocol) {
                AppId = id, NameServerHost = PhotonRoute.NameServer(china), ProxyServerAddress = settings.ProxyServer
            };
            clients.Add(client);
            try
            {
                var deadline = Time.realtimeSinceStartup + DiscoverySeconds;
                bool connected = TryConnect(client);
                while (BetterCustomServer.EnableMod.Value && connected && client.State != ClientState.Disconnected && Time.realtimeSinceStartup < deadline)
                {
                    if (!TryPoll(client, out var regions)) break;
                    if (regions != null)
                    {
                        foreach (var region in regions)
                            if (region?.Code != null && (region.Code == "cn") == china && Rows.ContainsKey(region.Code) && offered.Add(region.Code)) pending.Enqueue(region);
                        break;
                    }
                    yield return null;
                }
            }
            finally
            {
                if (clients.Remove(client)) Disconnect(client);
            }
            MarkUnavailable(china, offered);
        }

        private static bool TryConnect(LoadBalancingClient client)
        {
            try { return client.ConnectToNameServer(); }
            catch (Exception error)
            {
                BetterCustomServer.Log.LogDebug(error.GetType().Name);
                return false;
            }
        }

        private static bool TryPoll(LoadBalancingClient client, out List<Region> regions)
        {
            try
            {
                client.Service();
                regions = client.RegionHandler?.EnabledRegions;
                return true;
            }
            catch (Exception error)
            {
                BetterCustomServer.Log.LogDebug(error.GetType().Name);
                regions = null;
                return false;
            }
        }

        private static void Disconnect(LoadBalancingClient client)
        {
            try { client.Disconnect(); }
            catch (Exception error) { BetterCustomServer.Log.LogDebug(error.GetType().Name); }
            try
            {
                var peer = client.LoadBalancingPeer;
                if (peer != null && peer.PeerState != PeerStateValue.Disconnected) peer.StopThread();
            }
            catch (Exception error) { BetterCustomServer.Log.LogDebug(error.GetType().Name); }
        }

        private void MarkUnavailable(bool china, HashSet<string> offered)
        {
            foreach (var code in Rows.Keys)
                if ((code == "cn") == china && !offered.Contains(code)) SetResult(code, int.MaxValue);
        }

        private void SetResult(string code, int latency)
        {
            var row = Rows[code];
            if (!row) return;
            bool failed = latency >= RegionPinger.MaxMillisecondsPerPing || latency == RegionPinger.PingWhenFailed || latency > 999;
            string ping = failed ? ">999" : latency.ToString();
            row.textPing.text = row.parentPage.localizedPingText.GetLocalizedString(new object[] { new { ping } });
            row.textPing.color = failed ? new Color(0.8f, 0.2f, 0.2f) : latency < 50 ? new Color(0.2f, 0.8f, 0.2f) : latency < 100 ? new Color(0.8f, 0.8f, 0.2f) : new Color(0.8f, 0.4f, 0.2f);
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            ReleaseResources();
        }

        private void ReleaseResources()
        {
            foreach (var client in clients) Disconnect(client);
            clients.Clear();
            pending.Clear();
            foreach (var probe in active) probe.Cancel();
            active.Clear();
        }
    }
}
