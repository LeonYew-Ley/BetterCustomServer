using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Photon.Pun;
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
        }

        private const string CustomPrefix = "custom.";
        private const float RowSpacing = 32f;
        private static string selectedCustom;
        internal static bool Discovering { get; private set; }

        internal static string CustomCode(string selection)
        {
            if (selection == null || !selection.StartsWith(CustomPrefix, StringComparison.Ordinal)) return null;
            string code = selection.Substring(CustomPrefix.Length);
            return Array.IndexOf(BetterCustomServer.RegionCodes, code) >= 0 ? code : null;
        }

        private static bool IsEnabled(string code) => code != null && BetterCustomServer.Regions[code].Value;

        internal static string LocalCustomRegion => IsEnabled(selectedCustom) && DataDirector.instance &&
            Native.NativeSelection(DataDirector.instance) == selectedCustom ? selectedCustom : null;

        [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyBefore("najvlad.najlobby"), HarmonyPatch(typeof(MenuPageRegions), nameof(MenuPageRegions.PickRegion))]
        private static void Pick(ref string _region)
        {
            var code = CustomCode(_region);
            selectedCustom = IsEnabled(code) ? code : null;
            if (code != null) _region = code;
        }

        [HarmonyTranspiler, HarmonyPatch(typeof(MenuPageRegions), "GetRegions", MethodType.Enumerator)]
        private static IEnumerable<CodeInstruction> List(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var connect = AccessTools.DeclaredMethod(typeof(PhotonNetwork), nameof(PhotonNetwork.ConnectUsingSettings), Type.EmptyTypes);
            var connectForDiscovery = AccessTools.DeclaredMethod(typeof(RegionMenu), nameof(ConnectForDiscovery));
            var disconnect = AccessTools.DeclaredMethod(typeof(PhotonNetwork), nameof(PhotonNetwork.Disconnect), Type.EmptyTypes);
            var appendRows = AccessTools.DeclaredMethod(typeof(RegionMenu), nameof(AppendCustomRows));
            var iterator = __originalMethod.DeclaringType;
            var page = AccessTools.Field(iterator, "<>4__this");
            var position = AccessTools.Field(iterator, "<_position>5__2");
            if (page?.FieldType != typeof(MenuPageRegions) || position?.FieldType != typeof(Vector3)) appendRows = null;

            bool discoveryStarted = false;
            foreach (var instruction in instructions.MethodReplacer(connect, connectForDiscovery))
            {
                yield return instruction;
                if (instruction.Calls(connectForDiscovery)) discoveryStarted = true;
                if (!discoveryStarted || appendRows == null || !instruction.Calls(disconnect)) continue;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldfld, page);
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldfld, position);
                yield return new CodeInstruction(OpCodes.Call, appendRows);
                appendRows = null;
            }
        }

        private static bool ConnectForDiscovery()
        {
            Discovering = true;
            try { return PhotonNetwork.ConnectUsingSettings(); }
            finally { Discovering = false; }
        }

        private static void AppendCustomRows(MenuPageRegions page, Vector3 position)
        {
            if (!page || !page.transformStartPosition || !page.regionPrefab || page.GetComponent<RegionLatency>()) return;
            var parent = page.transformStartPosition.parent;
            RegionLatency probes = null;
            foreach (string code in EnabledCodes())
            {
                if (!probes) probes = page.gameObject.AddComponent<RegionLatency>();
                position.y -= RowSpacing;
                probes.Rows.Add(code, CreateCustomRow(page, position, parent, code));
            }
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
