using System;
using UnityEngine;

namespace GorillaHandMenu.Core
{
    internal sealed class MenuButton
    {
        public readonly string Key;
        public readonly string Label;
        public readonly GameObject Root;
        public readonly Renderer Renderer;
        public readonly TextMesh Text;
        public readonly Action OnPressed;

        public MenuButton(string key, string label, GameObject root, Renderer renderer, TextMesh text, Action onPressed)
        {
            Key = key;
            Label = label;
            Root = root;
            Renderer = renderer;
            Text = text;
            OnPressed = onPressed;
        }

        public void SetVisual(bool enabled, bool armed)
        {
            if (Renderer != null)
                Renderer.material.color = enabled ? new Color(0.12f, 0.72f, 0.58f, 1f) : new Color(0.12f, 0.16f, 0.23f, 1f);

            if (Text != null)
            {
                string state = armed ? "ARMED" : (enabled ? "ON" : "OFF");
                Text.text = Label + "   [" + state + "]";
                Text.color = Color.white;
            }
        }
    }
}
