using System;
using System.Reflection;
using UnityEngine;

namespace BetterCustomServer
{
    internal sealed class MenuLibSettings
    {
        internal const string Guid = "nickklmao.menulib";
        private const string Title = "Custom Regions";
        private readonly MethodInfo register, button, popup, toggle, addRow, open, close;
        private bool available = true;

        private MenuLibSettings(Assembly assembly)
        {
            var api = assembly.GetType("MenuLib.MenuAPI", true);
            var builder = api.GetNestedType("BuilderDelegate");
            if (builder == null) throw new MissingMemberException(api.FullName, "BuilderDelegate");
            register = Require(api, "AddElementToSettingsMenu", true, typeof(void), builder);
            button = Require(api, "CreateREPOButton", true, typeof(Component), typeof(string), typeof(Action), typeof(Transform), typeof(Vector2));
            popup = Require(api, "CreateREPOPopupPage", true, typeof(Component), typeof(string), typeof(bool), typeof(bool), typeof(float), typeof(Vector2?));
            toggle = Require(api, "CreateREPOToggle", true, typeof(Component), typeof(string), typeof(Action<bool>), typeof(Transform), typeof(Vector2), typeof(string), typeof(string), typeof(bool));
            var page = popup.ReturnType;
            addRow = Require(page, "AddElementToScrollView", false, typeof(void), typeof(RectTransform), typeof(Vector2), typeof(float), typeof(float));
            open = Require(page, "OpenPage", false, typeof(void), typeof(bool));
            close = Require(page, "ClosePage", false, typeof(void), typeof(bool));
        }

        private static MethodInfo Require(Type type, string name, bool isStatic, Type returnType, params Type[] parameters)
        {
            var flags = BindingFlags.Public | BindingFlags.ExactBinding | (isStatic ? BindingFlags.Static : BindingFlags.Instance);
            var method = type.GetMethod(name, flags, null, parameters, null);
            if (method == null || method.ContainsGenericParameters || !returnType.IsAssignableFrom(method.ReturnType))
                throw new MissingMethodException(type.FullName, name);
            return method;
        }

        internal static void TryRegister(Component plugin)
        {
            if (!plugin) return;
            try { new MenuLibSettings(plugin.GetType().Assembly).Register(); }
            catch (Exception) { }
        }

        private void Register()
        {
            var builder = Delegate.CreateDelegate(register.GetParameters()[0].ParameterType, this, nameof(BuildSettings));
            register.Invoke(null, new object[] { builder });
        }

        private void BuildSettings(Transform parent)
        {
            if (parent) TryRun(() => CreateButton(Title, Open, parent, new Vector2(240f, 18f)));
        }

        private void CreateButton(string label, Action action, Transform parent, Vector2 position) =>
            button.Invoke(null, new object[] { label, action, parent, position });

        private void Open()
        {
            Component page = null;
            if (!TryRun(() =>
            {
                page = popup.Invoke(null, new object[] { Title, false, true, 2f, null }) as Component;
                if (!page) throw new InvalidOperationException();
                Populate(page);
                open.Invoke(page, new object[] { false });
            }) && page) UnityEngine.Object.Destroy(page.gameObject);
        }

        private void Populate(Component page)
        {
            foreach (var code in BetterCustomServer.RegionCodes)
            {
                var entry = BetterCustomServer.Regions[code];
                Action<bool> set = enabled => entry.Value = enabled;
                var row = toggle.Invoke(null, new object[] { "custom." + code, set, page.transform, Vector2.zero, "ON", "OFF", entry.Value }) as Component;
                var rect = row ? row.transform as RectTransform : null;
                if (!rect) throw new InvalidOperationException();
                addRow.Invoke(page, new object[] { rect, Vector2.zero, 0f, 0f });
            }
            CreateButton("Back", () => Close(page), page.transform, new Vector2(66f, 18f));
        }

        private void Close(Component page)
        {
            if (page && !TryRun(() => close.Invoke(page, new object[] { false }))) UnityEngine.Object.Destroy(page.gameObject);
        }

        private bool TryRun(Action action)
        {
            if (!available) return false;
            try { action(); }
            catch (Exception) { available = false; }
            return available;
        }
    }
}
