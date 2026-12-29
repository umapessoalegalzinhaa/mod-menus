using System;
using System.Collections.Generic;
using BepInEx.Logging;
using GorillaHandMenu.Mods;
using UnityEngine;

namespace GorillaHandMenu.Core
{
    public sealed class HandMenuController : IDisposable
    {
        private readonly ManualLogSource _logger;
        private readonly GameBridge _bridge;
        private readonly ModManager _mods;

        private readonly List<MenuButton> _allModButtons = new List<MenuButton>();
        private readonly List<GameObject> _activePageObjects = new List<GameObject>();
        private readonly List<MenuButton> _visibleButtons = new List<MenuButton>();

        private GameObject _menuRoot;
        private GameObject _pageContainer;
        private GameObject _pointerDot;
        private Material _pointerMaterial;
        private Material _panelMaterial;
        private TextMesh _pageTitleText;

        private bool _lastTriggerPressed;
        private bool _wasInPrivateRoom;
        private bool _disposed;
        private float _nextDebugLogTime;

        private int _currentPage;
        private const int ButtonsPerPage = 6;
        private const float ButtonWidth = 0.24f;
        private const float ButtonHeight = 0.040f;
        private const float ButtonSpacing = 0.046f;
        private const float RaycastMaxDistance = 1.5f;

        public HandMenuController(ManualLogSource logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _bridge = new GameBridge(_logger);
            _mods = new ModManager(_bridge, _logger);

            RegisterButtons();
        }

        private int TotalPages => Mathf.Max(1, Mathf.CeilToInt(_allModButtons.Count / (float)ButtonsPerPage));

        private void RegisterButtons()
        {
            // Page 1: Movement
            _allModButtons.Add(new MenuButton("Fly", v => _mods.FlyEnabled = v));
            _allModButtons.Add(new MenuButton("Fast Fly", v => _mods.FastFlyEnabled = v));
            _allModButtons.Add(new MenuButton("Platforms", v => _mods.PlatformsEnabled = v));
            _allModButtons.Add(new MenuButton("Invis Platforms", v => _mods.InvisiblePlatformsEnabled = v));
            _allModButtons.Add(new MenuButton("Speed Boost", v => _mods.SpeedBoostEnabled = v));
            _allModButtons.Add(new MenuButton("Super Speed", v => _mods.SuperSpeedEnabled = v));

            // Page 2: Physics & Player
            _allModButtons.Add(new MenuButton("Long Arms", v => _mods.LongArmsEnabled = v));
            _allModButtons.Add(new MenuButton("Mega Arms", v => _mods.MegaArmsEnabled = v));
            _allModButtons.Add(new MenuButton("No Clip", v => _mods.NoClipEnabled = v));
            _allModButtons.Add(new MenuButton("Low Gravity", v => _mods.LowGravityEnabled = v));
            _allModButtons.Add(new MenuButton("Zero Gravity", v => _mods.ZeroGravityEnabled = v));
            _allModButtons.Add(new MenuButton("Checkpoint", v => _mods.CheckpointEnabled = v));

            // Page 3: Visual & Fun
            _allModButtons.Add(new MenuButton("Player ESP", v => _mods.PlayerEspEnabled = v));
            _allModButtons.Add(new MenuButton("Ghost Mode", v => _mods.GhostModeEnabled = v));
            _allModButtons.Add(new MenuButton("Spin Bot", v => _mods.SpinBotEnabled = v));
            _allModButtons.Add(new MenuButton("Freeze Player", v => _mods.FreezePlayerEnabled = v));
            _allModButtons.Add(new MenuButton("Full Bright", v => _mods.FullBrightEnabled = v));
            _allModButtons.Add(new MenuButton("Big Head", v => _mods.BigHeadEnabled = v));
        }

        public void Tick()
        {
            if (_disposed)
                return;

            bool inPrivate = _bridge.IsInPrivateRoom();
            bool showMenu = _bridge.IsRightPrimaryButtonPressed();
            Transform leftHand = _bridge.GetLeftHandTransform();
            Transform rightHand = _bridge.GetRightHandTransform();

            LogDebugIfNeeded(inPrivate, showMenu, leftHand, rightHand);

            if (!inPrivate)
            {
                if (_wasInPrivateRoom)
                {
                    ResetRuntimeEffects();
                    _wasInPrivateRoom = false;
                }

                SetMenuVisible(false);
                SetPointerVisible(false);
                _lastTriggerPressed = false;
                _mods.Tick();
                return;
            }

            _wasInPrivateRoom = true;
            EnsureMenuExists();

            bool shouldDisplay = _menuRoot != null && showMenu && leftHand != null;
            SetMenuVisible(shouldDisplay);

            if (shouldDisplay)
            {
                _menuRoot.transform.position = leftHand.position + leftHand.up * 0.12f;
                _menuRoot.transform.rotation = leftHand.rotation * Quaternion.Euler(0f, 180f, 0f);
                UpdatePointerAndClicks(rightHand);
            }
            else
            {
                SetPointerVisible(false);
                _lastTriggerPressed = false;
            }

            _mods.Tick();
        }

        private void LogDebugIfNeeded(bool inPrivate, bool showMenu, Transform leftHand, Transform rightHand)
        {
            if (Time.time < _nextDebugLogTime)
                return;

            _nextDebugLogTime = Time.time + 2f;
            _logger.LogInfo(
                $"[DEBUG] inPrivate={inPrivate}, buttonA={showMenu}, " +
                $"leftHand={(leftHand != null ? leftHand.name : "NULL")}, " +
                $"rightHand={(rightHand != null ? rightHand.name : "NULL")}");
        }

        private void SetMenuVisible(bool visible)
        {
            if (_menuRoot != null && _menuRoot.activeSelf != visible)
                _menuRoot.SetActive(visible);
        }

        private void SetPointerVisible(bool visible)
        {
            if (_pointerDot != null && _pointerDot.activeSelf != visible)
                _pointerDot.SetActive(visible);
        }

        private void UpdatePointerAndClicks(Transform rightHand)
        {
            if (rightHand == null)
            {
                SetPointerVisible(false);
                _lastTriggerPressed = false;
                return;
            }

            EnsurePointerExists();
            SetPointerVisible(true);
            _pointerDot.transform.position = rightHand.position + rightHand.forward * 0.06f;

            bool triggerPressed = _bridge.IsRightTriggerPressed();
            bool justPressed = triggerPressed && !_lastTriggerPressed;
            _lastTriggerPressed = triggerPressed;

            if (!justPressed)
                return;

            Ray ray = new Ray(rightHand.position, rightHand.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, RaycastMaxDistance))
                return;

            for (int i = 0; i < _visibleButtons.Count; i++)
            {
                MenuButton button = _visibleButtons[i];
                if (button.ButtonObject == hit.collider.gameObject)
                {
                    button.Press();
                    _logger.LogInfo(
                        "Menu pressed: " + button.Label +
                        (button.IsToggle ? " = " + button.Enabled : string.Empty));
                    break;
                }
            }
        }

        private static Material CreateColoredMaterial(Renderer renderer, Color color)
        {
            Shader shader = Shader.Find("Standard");
            Material mat = shader != null ? new Material(shader) : new Material(renderer.sharedMaterial);
            mat.color = color;
            return mat;
        }

        private void EnsurePointerExists()
        {
            if (_pointerDot != null)
                return;

            _pointerDot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _pointerDot.name = "GorillaHandMenuPointer";
            _pointerDot.transform.localScale = Vector3.one * 0.015f;

            Collider col = _pointerDot.GetComponent<Collider>();
            if (col != null)
                UnityEngine.Object.Destroy(col);

            Renderer renderer = _pointerDot.GetComponent<Renderer>();
            if (renderer != null)
            {
                _pointerMaterial = CreateColoredMaterial(renderer, new Color(0.2f, 0.85f, 1f, 1f));
                renderer.material = _pointerMaterial;
            }

            UnityEngine.Object.DontDestroyOnLoad(_pointerDot);
        }

        private void EnsureMenuExists()
        {
            if (_menuRoot != null)
                return;

            _menuRoot = new GameObject("GorillaHandMenuRoot");
            UnityEngine.Object.DontDestroyOnLoad(_menuRoot);

            float totalHeight = (ButtonsPerPage * ButtonSpacing) + 0.14f;

            GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = "MenuPanel";
            panel.transform.SetParent(_menuRoot.transform, false);
            panel.transform.localScale = new Vector3(ButtonWidth + 0.05f, totalHeight, 0.018f);
            panel.transform.localPosition = Vector3.zero;

            Collider panelCol = panel.GetComponent<Collider>();
            if (panelCol != null)
                UnityEngine.Object.Destroy(panelCol);

            Renderer panelRenderer = panel.GetComponent<Renderer>();
            if (panelRenderer != null)
            {
                _panelMaterial = CreateColoredMaterial(panelRenderer, new Color(0.08f, 0.08f, 0.11f, 0.96f));
                panelRenderer.material = _panelMaterial;
            }

            GameObject titleObj = new GameObject("MenuTitle");
            titleObj.transform.SetParent(_menuRoot.transform, false);
            titleObj.transform.localPosition = new Vector3(0f, (totalHeight * 0.5f) - 0.032f, -0.012f);

            _pageTitleText = titleObj.AddComponent<TextMesh>();
            _pageTitleText.fontSize = 34;
            _pageTitleText.characterSize = 0.0050f;
            _pageTitleText.anchor = TextAnchor.MiddleCenter;
            _pageTitleText.alignment = TextAlignment.Center;
            _pageTitleText.color = Color.white;

            _pageContainer = new GameObject("PageContainer");
            _pageContainer.transform.SetParent(_menuRoot.transform, false);

            RebuildPage();
            _menuRoot.SetActive(false);
        }

        private void ChangePage(int delta)
        {
            _currentPage = (_currentPage + delta + TotalPages) % TotalPages;
            RebuildPage();
        }

        private void RebuildPage()
        {
            for (int i = 0; i < _activePageObjects.Count; i++)
            {
                if (_activePageObjects[i] != null)
                    UnityEngine.Object.Destroy(_activePageObjects[i]);
            }
            _activePageObjects.Clear();
            _visibleButtons.Clear();

            string pageName = _currentPage == 0
                ? "Movement"
                : (_currentPage == 1 ? "Physics" : "Visual / Fun");

            if (_pageTitleText != null)
                _pageTitleText.text = $"Menu ({_currentPage + 1}/{TotalPages}) - {pageName}";

            float totalHeight = (ButtonsPerPage * ButtonSpacing) + 0.14f;
            float startY = (totalHeight * 0.5f) - 0.075f;

            int startIndex = _currentPage * ButtonsPerPage;
            int endIndex = Mathf.Min(startIndex + ButtonsPerPage, _allModButtons.Count);

            for (int i = startIndex; i < endIndex; i++)
            {
                int slot = i - startIndex;
                float yPos = startY - (slot * ButtonSpacing);
                CreateButtonObject(_allModButtons[i], new Vector3(0f, yPos, -0.012f), ButtonWidth, ButtonHeight);
            }

            float navY = -(totalHeight * 0.5f) + 0.036f;
            float navWidth = (ButtonWidth - 0.012f) * 0.5f;
            MenuButton prevBtn = new MenuButton("< Prev", () => ChangePage(-1));
            MenuButton nextBtn = new MenuButton("Next >", () => ChangePage(1));
            CreateButtonObject(prevBtn, new Vector3(-(navWidth * 0.5f + 0.006f), navY, -0.012f), navWidth, 0.036f);
            CreateButtonObject(nextBtn, new Vector3(navWidth * 0.5f + 0.006f, navY, -0.012f), navWidth, 0.036f);
        }

        private void CreateButtonObject(MenuButton btn, Vector3 localPos, float width, float height)
        {
            string cleanLabel = btn.Label.Replace(" ", string.Empty);

            GameObject btnObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            btnObj.name = "Btn_" + cleanLabel;
            btnObj.transform.SetParent(_pageContainer.transform, false);
            btnObj.transform.localPosition = localPos;
            btnObj.transform.localScale = new Vector3(width, height, 0.015f);

            btn.ButtonObject = btnObj;
            btn.ButtonRenderer = btnObj.GetComponent<Renderer>();
            btn.UpdateVisual();

            GameObject textObj = new GameObject("Label_" + cleanLabel);
            textObj.transform.SetParent(btnObj.transform, false);
            textObj.transform.localPosition = new Vector3(0f, 0f, -0.6f);
            textObj.transform.localScale = new Vector3(1f / width, 1f / height, 1f);

            TextMesh textMesh = textObj.AddComponent<TextMesh>();
            textMesh.text = btn.Label;
            textMesh.fontSize = 28;
            textMesh.characterSize = 0.0046f;
            textMesh.anchor = TextAnchor.MiddleCenter;
            textMesh.alignment = TextAlignment.Center;
            textMesh.color = Color.white;
            btn.TextMesh = textMesh;

            _activePageObjects.Add(btnObj);
            _visibleButtons.Add(btn);
        }

        public void ResetRuntimeEffects()
        {
            for (int i = 0; i < _allModButtons.Count; i++)
            {
                _allModButtons[i].Reset();
            }
            _mods.ResetAll();
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            ResetRuntimeEffects();

            if (_pointerDot != null)
            {
                UnityEngine.Object.Destroy(_pointerDot);
                _pointerDot = null;
            }

            if (_menuRoot != null)
            {
                UnityEngine.Object.Destroy(_menuRoot);
                _menuRoot = null;
            }

            if (_pointerMaterial != null)
            {
                UnityEngine.Object.Destroy(_pointerMaterial);
                _pointerMaterial = null;
            }

            if (_panelMaterial != null)
            {
                UnityEngine.Object.Destroy(_panelMaterial);
                _panelMaterial = null;
            }
        }
    }
}
