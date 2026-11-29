using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BetterCustomServer
{
    [HarmonyPatch]
    internal static class RegionMenu
    {
        private static class Native
        {
            internal static readonly AccessTools.FieldRef<MenuElementRegion, string> RowCode = AccessTools.FieldRefAccess<MenuElementRegion, string>("regionCode");
            internal static readonly AccessTools.FieldRef<DataDirector, string> NativeSelection = AccessTools.FieldRefAccess<DataDirector, string>("networkRegion");
            internal static readonly AccessTools.FieldRef<MenuManager, string> HoverSelection = AccessTools.FieldRefAccess<MenuManager, string>("lastHoverMenuID");
        }

        private const string CustomPrefix = "custom.";
        private const float RowSpacing = 32f;
        private static string selectedCustom;
        private static string previousNativeRegion;
        internal static bool Discovering { get; private set; }

        internal static string CustomCode(string selection)
        {
            if (selection == null || !selection.StartsWith(CustomPrefix, StringComparison.Ordinal)) return null;
            string code = selection.Substring(CustomPrefix.Length);
            return Array.IndexOf(BetterCustomServer.RegionCodes, code) >= 0 ? code : null;
        }

        private static bool IsEnabled(string code) => BetterCustomServer.EnableMod.Value && code != null && BetterCustomServer.Regions[code].Value;

        internal static string LocalCustomRegion => IsEnabled(selectedCustom) && DataDirector.instance &&
            Native.NativeSelection(DataDirector.instance) == selectedCustom ? selectedCustom : null;

        [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyBefore("najvlad.najlobby"), HarmonyPatch(typeof(MenuPageRegions), nameof(MenuPageRegions.PickRegion))]
        private static void Pick(ref string _region)
        {
            var code = CustomCode(_region);
            if (IsEnabled(code) && DataDirector.instance)
            {
                var current = Native.NativeSelection(DataDirector.instance);
                if (selectedCustom == null || current != selectedCustom) previousNativeRegion = current;
            }
            selectedCustom = IsEnabled(code) ? code : null;
            if (code != null) _region = BetterCustomServer.EnableMod.Value ? code : "";
        }

        internal static void ResetSelection()
        {
            if (selectedCustom != null && DataDirector.instance && Native.NativeSelection(DataDirector.instance) == selectedCustom)
                Native.NativeSelection(DataDirector.instance) = previousNativeRegion;
            selectedCustom = null;
            previousNativeRegion = null;
        }

        [HarmonyTranspiler, HarmonyPatch(typeof(MenuPageRegions), "GetRegions", MethodType.Enumerator)]
        private static IEnumerable<CodeInstruction> List(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod, ILGenerator generator)
        {
            var connect = AccessTools.DeclaredMethod(typeof(PhotonNetwork), nameof(PhotonNetwork.ConnectUsingSettings), Type.EmptyTypes);
            var connectForDiscovery = AccessTools.DeclaredMethod(typeof(RegionMenu), nameof(ConnectForDiscovery));
            var disconnect = AccessTools.DeclaredMethod(typeof(PhotonNetwork), nameof(PhotonNetwork.Disconnect), Type.EmptyTypes);
            var recalculate = AccessTools.DeclaredMethod(typeof(MenuScrollBox), "RecalculateScrollHeight");
            var page = AccessTools.Field(__originalMethod.DeclaringType, "<>4__this");
            var code = new List<CodeInstruction>(instructions.MethodReplacer(connect, connectForDiscovery));
            int discoveryStart = code.FindIndex(instruction => instruction.Calls(disconnect));
            int discoveryEnd = code.FindLastIndex(instruction => instruction.Calls(disconnect));
            int discoveryConnect = code.FindIndex(instruction => instruction.Calls(connectForDiscovery));
            int scroll = code.FindIndex(instruction => instruction.Calls(recalculate));
            var scroller = AccessTools.Field(typeof(MenuPageRegions), nameof(MenuPageRegions.menuScrollBox));
            if (page?.FieldType != typeof(MenuPageRegions) || discoveryStart < 0 || discoveryConnect <= discoveryStart ||
                discoveryEnd <= discoveryConnect || scroll != discoveryEnd + 4 || !code[discoveryEnd + 2].LoadsField(scroller))
            {
                BetterCustomServer.Log.LogWarning("Region menu layout changed. Using the native region list.");
                return code;
            }

            var layout = generator.DefineLabel();
            code[discoveryEnd + 1].labels.Add(layout);
            var loadIterator = new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(code[discoveryStart]);
            code.InsertRange(discoveryStart, new[] {
                loadIterator,
                new CodeInstruction(OpCodes.Ldfld, page),
                CodeInstruction.Call(typeof(RegionMenu), nameof(TryShowCustomRows)),
                new CodeInstruction(OpCodes.Brtrue, layout)
            });
            return code;
        }

        private static bool ConnectForDiscovery()
        {
            if (!BetterCustomServer.EnableMod.Value) return PhotonNetwork.ConnectUsingSettings();
            Discovering = true;
            try { return PhotonNetwork.ConnectUsingSettings(); }
            finally { Discovering = false; }
        }

        private static bool TryShowCustomRows(MenuPageRegions page)
        {
            var settings = PhotonNetwork.PhotonServerSettings;
            var codes = CustomCodes(@"C:\", settings ? settings.AppSettings : null, BetterCustomServer.Log.LogWarning);
            if (codes == null) return false;

            var position = page.transformStartPosition.position;
            var parent = page.transformStartPosition.parent;
            var probes = page.gameObject.AddComponent<RegionLatency>();
            foreach (string code in codes)
            {
                probes.Rows.Add(code, CreateCustomRow(page, position, parent, code));
                position.y -= RowSpacing;
            }
            Native.HoverSelection(MenuManager.instance) = SemiFunc.MenuGetSelectableID(probes.Rows[codes[0]].gameObject);
            page.loadingGraphics.SetDone();
            BetterCustomServer.Log.LogDebug($"Showing {codes.Count} custom regions.");
            return true;
        }

        internal static List<string> CustomCodes(string directory, AppSettings stock, Action<string> warn)
        {
            if (!BetterCustomServer.EnableMod.Value) return null;
            var codes = new List<string>(EnabledCodes());
            string reason = "all 18 Custom Regions are disabled";
            if (codes.Count > 0)
            {
                try
                {
                    string global = ServerConfig.LocalGameId(directory, false, throwOnError: true);
                    string china = ServerConfig.LocalGameId(directory, true, throwOnError: true);
                    if (BetterCustomServer.UseVoice.Value) ServerConfig.LocalVoiceId(directory, throwOnError: true);
                    bool hasGlobal = global != null && (stock == null || !PhotonRoute.IsStockId(global, stock));
                    bool hasChina = china != null && (stock == null || !PhotonRoute.IsStockId(china, stock));
                    codes.RemoveAll(code => code == "cn" ? !hasChina : !hasGlobal);
                    if (codes.Count > 0) return codes;
                    reason = "no usable PUN AppId for the enabled regions";
                }
                catch (FormatException error) { reason = $"invalid {error.Message}"; }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                { reason = $"could not read a local AppId ({error.GetType().Name})"; }
            }
            warn($"Using the native region list: {reason}.");
            return null;
        }

        private static MenuElementRegion CreateCustomRow(MenuPageRegions page, Vector3 position, Transform parent, string code)
        {
            var row = Object.Instantiate(page.regionPrefab, position, Quaternion.identity, parent).GetComponent<MenuElementRegion>();
            row.parentPage = page;
            Native.RowCode(row) = CustomPrefix + code;
            row.textName.text = Native.RowCode(row);
            row.textName.isRightToLeftText = false;
            row.textName.alignment = TextAlignmentOptions.MidlineLeft;
            row.textPing.alignment = TextAlignmentOptions.MidlineRight;
            row.textPing.text = RegionLatency.Probing;
            return row;
        }

        internal static IEnumerable<string> EnabledCodes()
        {
            foreach (var code in BetterCustomServer.RegionCodes)
                if (IsEnabled(code)) yield return code;
        }
    }
}
