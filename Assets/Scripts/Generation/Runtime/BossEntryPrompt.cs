using TMPro;
using UnityEngine;

namespace Generation.Runtime
{
    /// <summary>The "Next is the boss room. Enter?" confirmation shown before using the boss door.</summary>
    public sealed class BossEntryPrompt : MonoBehaviour
    {
        public GameObject panel;

        void Awake()
        {
            foreach (var text in GetComponentsInChildren<TMP_Text>(true))
            {
                if (Fx.Font != null) text.font = Fx.Font;
                text.fontSize *= Fx.UiFontScale;
            }
            if (panel != null) panel.SetActive(false);
        }

        public void Show(string confirmKey, string cancelKeys)
        {
            if (panel == null) return;
            var text = panel.GetComponentInChildren<TMP_Text>(true);
            if (text != null)
                text.text = $"Boss room ahead. Enter?\n{confirmKey} - yes, {cancelKeys} - no";
            panel.SetActive(true);
        }
        public void Hide()
        {
            if (panel != null) panel.SetActive(false);
        }
    }
}
