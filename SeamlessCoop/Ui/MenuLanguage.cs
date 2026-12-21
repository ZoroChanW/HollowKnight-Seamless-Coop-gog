using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hkmp.Ui;

// HKMultiplayerMOD UI/Lang.cs, TryPair and Relabel (MIT, Yesid Robayo, af1e0ef0).
// Capture stable keys once, before chat or user content is added. Keep bindings
// on the owning menu so destroying a menu also releases all of its labels.
internal sealed class MenuLanguage : MonoBehaviour {
    private readonly List<Action> _refresh = new();
    private int _language;

    // Native option captions and values share a single line. Teammate
    // actions also need room for the two selection flourishes. Measure at
    // authored sizes to avoid shrinking cumulatively after a language change.
    internal static void FitRow(float width, int minSize, params Text[] labels) {
        var sizes = Array.ConvertAll(labels, label => label.fontSize);
        var fitting = false;
        void Fit() {
            if (fitting) return;
            fitting = true;
            try {
                var wanted = 0f;
                for (var i = 0; i < labels.Length; ++i) {
                    var text = labels[i];
                    if (!text || !text.font) return;
                    var settings = text.GetGenerationSettings(Vector2.zero);
                    settings.fontSize = sizes[i];
                    settings.resizeTextForBestFit = false;
                    wanted += text.cachedTextGeneratorForLayout.GetPreferredWidth(text.text, settings) / text.pixelsPerUnit;
                }
                var scale = wanted <= width ? 1f : width / wanted;
                for (var i = 0; i < labels.Length; ++i)
                    labels[i].fontSize = Mathf.Clamp(Mathf.FloorToInt(sizes[i] * scale), minSize, sizes[i]);
            } finally {
                fitting = false;
            }
        }
        foreach (var text in labels) text.RegisterDirtyLayoutCallback(Fit);
        Fit();
    }

    internal static void Bind(GameObject root, Action refreshValue = null) {
        var owner = root.AddComponent<MenuLanguage>();
        owner._language = UiManager.Locale;
        owner._refreshValue = refreshValue;
        var labels = new Dictionary<string, List<string>>();
        foreach (var pair in UiManager.CampaignText) {
            var value = SystemText.Pick(pair.Value, owner._language);
            if (value.Contains("{")) continue;
            if (!labels.TryGetValue(value, out var keys)) labels.Add(value, keys = new List<string>());
            keys.Add(pair.Key);
        }

        string Resolve(string value) {
            if (value == null || !labels.TryGetValue(value, out var keys)) return null;
            if (keys.Count == 1) return keys[0];
            return keys.Find(key => ReferenceEquals(value, UiManager.CampaignText[key][owner._language]));
        }

        foreach (var text in root.GetComponentsInChildren<Text>(true)) {
            if (string.IsNullOrEmpty(text.text)) continue;
            var input = text.GetComponentInParent<InputField>(true);
            if (input && input.textComponent == text) continue;
            var core = text.text.TrimEnd();
            var key = Resolve(core);
            if (key == null) continue;
            owner._refresh.Add(() => {
                if (!text) return;
                // FixVerticalAlign can append a newline after the menu is built.
                var shown = text.text;
                if (shown.TrimEnd() != core) return;
                var suffix = shown.Substring(core.Length);
                core = UiManager.Label(key);
                text.text = core + suffix;
            });
        }
        foreach (var option in root.GetComponentsInChildren<MenuOptionHorizontal>(true)) {
            if (option.optionList == null) continue;
            // Yes/no lists may be shared with native controls.
            option.optionList = (string[]) option.optionList.Clone();
            for (var i = 0; i < option.optionList.Length; i++) {
                var index = i;
                var current = option.optionList[index];
                var key = Resolve(current);
                if (key == null) continue;
                owner._refresh.Add(() => {
                    if (!option || option.optionList[index] != current) return;
                    option.optionList[index] = current = UiManager.Label(key);
                    if (option.optionText && option.selectedOptionIndex == index) option.optionText.text = current;
                });
            }
        }
    }

    // Dynamic values (e.g. a player-supplied skin name) cannot be
    // relabeled by looking up the original string in the translation table.
    private Action _refreshValue;
    private void OnEnable() => Refresh();

    // TeamCherry.Localization.Language.DoSwitch broadcasts this to active roots.
    private void ChangedLanguage() => Refresh();

    private void Refresh() {
        _refreshValue?.Invoke();
        var language = UiManager.Locale;
        if (language == _language) return;
        _language = language;
        foreach (var refresh in _refresh) refresh();
    }
}
