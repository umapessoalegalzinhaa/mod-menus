using System;
using UnityEngine;

namespace GorillaHandMenu.Core
{
    public sealed class MenuButton
    {
        public string Label { get; }
        public bool Enabled { get; private set; }
        public bool IsToggle { get; }
        public Action<bool> OnToggle { get; }
        public Action OnClick { get; }
        public GameObject ButtonObject { get; set; }
        public Renderer ButtonRenderer { get; set; }
        public TextMesh TextMesh { get; set; }

        public MenuButton(string label, Action<bool> onToggle)
        {
            Label = label ?? string.Empty;
            OnToggle = onToggle;
            IsToggle = true;
            Enabled = false;
        }

        public MenuButton(string label, Action onClick)
        {
            Label = label ?? string.Empty;
            OnClick = onClick;
            IsToggle = false;
            Enabled = false;
        }

        public void Press()
        {
            if (IsToggle)
            {
                Enabled = !Enabled;
                UpdateVisual();
                OnToggle?.Invoke(Enabled);
            }
            else
            {
                OnClick?.Invoke();
            }
        }

        public void Reset()
        {
            if (!IsToggle || !Enabled)
                return;

            Enabled = false;
            UpdateVisual();
            OnToggle?.Invoke(false);
        }

        public void UpdateVisual()
        {
            if (ButtonRenderer == null || ButtonRenderer.material == null)
                return;

            if (!IsToggle)
            {
                ButtonRenderer.material.color = new Color(0.22f, 0.36f, 0.62f, 1f);
                return;
            }

            ButtonRenderer.material.color = Enabled
                ? new Color(0.18f, 0.72f, 0.36f, 1f)
                : new Color(0.16f, 0.16f, 0.20f, 1f);
        }
    }
}
