using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ObenseuerRecipeMarker;

/// <summary>
/// Search box above the first recipe of a station's recipe list (oven, mashing barrel, ...). Typing hides the
/// recipes whose name, or the item they make, doesn't match, so a recipe can be picked by name.
/// </summary>
internal class RecipeListSearch : MonoBehaviour
{
    private const string ControlName = "RecipeMarkerRecipeListSearch";
    internal static bool Typing;
    private static string text = "";
    private static string filter = "";
    private static RecipeListUI activeList;
    private static GUIStyle field, placeholder, clear;

    internal static void Init(GameObject host, Harmony harmony)
    {
        try
        {
            harmony.Patch(AccessTools.Method(typeof(RecipeListUI), nameof(RecipeListUI.UpdateRecipes)),
                postfix: new HarmonyMethod(typeof(RecipeListSearch), nameof(UpdatePostfix)) { priority = Priority.Last });
            host.AddComponent<RecipeListSearch>();
            Plugin.LogInfo("[RecipeMarker] Recipe list search ready.");
        }
        catch (Exception e) { Plugin.LogInfo("[RecipeMarker] Recipe list search failed to start: " + e.Message); }
    }

    // After the list is rebuilt, hide the recipes that don't match the current search.
    private static void UpdatePostfix(RecipeListUI __instance)
    {
        try
        {
            activeList = __instance;
            ApplyTo(__instance);
        }
        catch (Exception e) { Debug.LogWarning("[RecipeMarker] Recipe list search: " + e.Message); }
    }

    private static void ApplyTo(RecipeListUI list)
    {
        var buttons = Patches.RecipeButtonsField.GetValue(list) as List<GameObject>;
        if (buttons == null) return;
        foreach (GameObject go in buttons)
        {
            if (go == null) continue;
            var rb = go.GetComponent<RecipeButton>();
            if (rb == null || rb.recipe == null) continue;
            go.SetActive(filter.Length == 0 || Matches(rb.recipe));
        }
    }

    private static bool Matches(Recipe r)
    {
        if (r.Name != null && r.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        string outTitle = r.GetMainOutput()?.Item?.Title;
        return outTitle != null && outTitle.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void OnGUI()
    {
        RecipeListUI list = activeList;
        if (list == null || !list.gameObject.activeInHierarchy)
        {
            Typing = false;
            if (filter.Length > 0) { filter = ""; text = ""; }
            return;
        }

        // Anchor to the scroll area, not to the first visible recipe: that one changes when the list scrolls,
        // which made the box jump. The scroll area stays put, so the box does too.
        RectTransform anchor = null;
        Transform scroll = list.transform.parent;
        while (scroll != null && scroll.GetComponent("ScrollRect") == null) scroll = scroll.parent;
        if (scroll != null) anchor = scroll as RectTransform;
        if (anchor == null) anchor = list.transform as RectTransform;
        if (anchor == null) return;

        var corners = new Vector3[4];
        anchor.GetWorldCorners(corners);
        Canvas canvas = anchor.GetComponentInParent<Canvas>();
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        Vector2 tl = RectTransformUtility.WorldToScreenPoint(cam, corners[1]);
        Vector2 tr = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
        float width = Mathf.Max(160f, Mathf.Abs(tr.x - tl.x));
        var box = new Rect(Mathf.Min(tl.x, tr.x), Screen.height - tl.y - 34f, width, 28f);

        Styles();
        Event e = Event.current;
        bool focused = GUI.GetNameOfFocusedControl() == ControlName;
        if (focused && e.type == EventType.KeyDown && (e.keyCode == KeyCode.Escape || e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
        {
            if (e.keyCode == KeyCode.Escape) text = "";
            GUI.FocusControl(null);
            e.Use();
            focused = false;
        }
        if (e.type == EventType.MouseDown && focused && !box.Contains(e.mousePosition)) GUI.FocusControl(null);

        GUI.SetNextControlName(ControlName);
        text = GUI.TextField(box, text ?? "", 60, field);
        if (string.IsNullOrEmpty(text) && GUI.GetNameOfFocusedControl() != ControlName)
            GUI.Label(box, "Search recipes...", placeholder);
        if (!string.IsNullOrEmpty(text) && GUI.Button(new Rect(box.xMax - 28f, box.y, 28f, box.height), "x", clear))
        {
            text = "";
            GUI.FocusControl(null);
        }

        Typing = GUI.GetNameOfFocusedControl() == ControlName;
        string f = (text ?? "").Trim();
        if (f != filter)
        {
            filter = f;
            ApplyTo(list);
        }
    }

    private static void Styles()
    {
        if (field != null) return;
        var fill = Tex(new Color(0.13f, 0.11f, 0.09f, 0.96f), new Color(0.95f, 0.75f, 0.35f));
        field = new GUIStyle(GUI.skin.textField) { fontSize = 15, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 24, 4, 4) };
        field.normal.background = fill;
        field.hover.background = fill;
        field.focused.background = fill;
        field.normal.textColor = field.hover.textColor = field.focused.textColor = new Color(0.98f, 0.93f, 0.8f);
        placeholder = new GUIStyle(field);
        placeholder.normal.background = null;
        placeholder.normal.textColor = new Color(0.62f, 0.57f, 0.48f);
        placeholder.fontStyle = FontStyle.Italic;
        clear = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        clear.normal.textColor = clear.hover.textColor = new Color(0.79f, 0.6f, 0.23f);
    }

    private static Texture2D Tex(Color fill, Color edge)
    {
        var t = new Texture2D(8, 8) { hideFlags = HideFlags.HideAndDontSave };
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                t.SetPixel(x, y, x == 0 || y == 0 || x == 7 || y == 7 ? edge : fill);
        t.Apply();
        return t;
    }
}
