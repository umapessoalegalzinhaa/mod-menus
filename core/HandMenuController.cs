using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using UnityEngine;

namespace GorillaHandMenu.Core
{
    internal sealed class HandMenuController
    {
        private readonly ManualLogSource _log;
        private readonly Dictionary<int, MenuButton> _buttonByCollider = new Dictionary<int, MenuButton>();
        private readonly Dictionary<int, GameObject> _espMarkers = new Dictionary<int, GameObject>();
        private readonly List<GameObject> _platforms = new List<GameObject>();

        private GameObject _menuRoot;
        private GameObject _panel;
        private LineRenderer _pointerLine;
        private Material _uiMaterial;
        private Material _espMaterial;
        private bool _menuVisible;
        private bool _wasIndexPressed;
        private float _nextPlatformTime;
        private float _nextEspRefresh;
        private bool _flyEnabled;
        private bool _platformsEnabled;
        private bool _speedEnabled;
        private bool _longArmsEnabled;
        private bool _noClipArmed;
        private bool _espEnabled;
        private bool _speedCaptured;
        private float _originalMaxJumpSpeed;
        private float _originalJumpMultiplier;
        private bool _armsCaptured;
        private float _originalMaxArmLength;
        private Rigidbody _playerBody;
        private bool _originalGravity;
        private bool _gravityCaptured;
        private Collider[] _noClipColliders;
        private bool[] _noClipOriginalEnabled;
        private bool _noClipActive;
        private bool _warnedMissingPlayerApi;
        private bool _warnedNoPrivateRoom;

        public HandMenuController(ManualLogSource log)
        {
            _log = log;
            _log.LogInfo("Hand menu controller initialized. Gameplay mods are private-room-only.");
        }

        public void Tick()
        {
            bool aHeld = GameBridge.RightA;
            bool privateRoom = GameBridge.IsPrivateRoom();

            if (_menuRoot == null && GameBridge.LeftHand != null)
                CreateMenu();

            SetMenuVisible(aHeld);
            if (_menuVisible)
            {
                FollowLeftHand();
                HandleMenuPointer();
            }

            if (!privateRoom)
            {
                if (!_warnedNoPrivateRoom)
                {
                    _log.LogWarning("Gameplay mods are disabled: join a private Gorilla Tag room first.");
                    _warnedNoPrivateRoom = true;
                }
                ResetGameplayEffects();
                UpdateButtonVisuals("PRIVATE ROOM ONLY");
                return;
            }

            _warnedNoPrivateRoom = false;
            UpdateMovementMods(aHeld);
            UpdatePlatforms();
            UpdateEsp();
            UpdateButtonVisuals("PRIVATE ROOM  •  HOLD A");
        }

        public void ResetRuntimeEffects()
        {
            ResetGameplayEffects();
        }

        public void Dispose()
        {
            ResetGameplayEffects();
            DestroyEspMarkers();

            for (int i = 0; i < _platforms.Count; i++)
            {
                if (_platforms[i] != null)
                    UnityEngine.Object.Destroy(_platforms[i]);
            }
            _platforms.Clear();

            if (_menuRoot != null)
                UnityEngine.Object.Destroy(_menuRoot);
            if (_pointerLine != null)
                UnityEngine.Object.Destroy(_pointerLine.gameObject);
            if (_uiMaterial != null)
                UnityEngine.Object.Destroy(_uiMaterial);
            if (_espMaterial != null)
                UnityEngine.Object.Destroy(_espMaterial);
        }

        private void CreateMenu()
        {
            Transform leftHand = GameBridge.LeftHand;
            if (leftHand == null)
                return;

            _menuRoot = new GameObject("GorillaHandMenu_Root");
            _menuRoot.transform.SetParent(leftHand, false);
            _menuRoot.transform.localPosition = new Vector3(0.045f, 0.085f, 0.005f);
            _menuRoot.transform.localRotation = Quaternion.Euler(0f, -90f, 90f);
            _menuRoot.transform.localScale = Vector3.one;

            _uiMaterial = CreateMaterial(new Color(0.08f, 0.10f, 0.15f, 1f), false);
            _espMaterial = CreateMaterial(new Color(0.05f, 0.95f, 0.8f, 1f), true);

            _panel = CreateCube("MenuPanel", _menuRoot.transform, Vector3.zero,
                new Vector3(0.205f, 0.315f, 0.008f), new Color(0.035f, 0.045f, 0.075f, 1f), false);

            CreateText("Title", _menuRoot.transform, "GORILLA HAND MENU", new Vector3(0f, 0.128f, 0.008f), 0.0041f, 33, new Color(0.30f, 0.95f, 0.82f, 1f));
            CreateText("Subtitle", _menuRoot.transform, "HOLD A  •  INDEX TRIGGER", new Vector3(0f, 0.105f, 0.008f), 0.0025f, 22, new Color(0.72f, 0.79f, 0.88f, 1f));

            AddButton("fly", "FLY", 0.066f, delegate { _flyEnabled = !_flyEnabled; });
            AddButton("platforms", "PLATFORMS", 0.026f, delegate { _platformsEnabled = !_platformsEnabled; });
            AddButton("speed", "SPEED BOOST", -0.014f, delegate { _speedEnabled = !_speedEnabled; });
            AddButton("arms", "LONG ARMS", -0.054f, delegate { _longArmsEnabled = !_longArmsEnabled; });
            AddButton("noclip", "NO CLIP  (HOLD A)", -0.094f, delegate { _noClipArmed = !_noClipArmed; });
            AddButton("esp", "PLAYER ESP", -0.134f, delegate { _espEnabled = !_espEnabled; });

            GameObject lineObject = new GameObject("GorillaHandMenu_PointerLine");
            _pointerLine = lineObject.AddComponent<LineRenderer>();
            _pointerLine.positionCount = 2;
            _pointerLine.startWidth = 0.0025f;
            _pointerLine.endWidth = 0.001f;
            _pointerLine.useWorldSpace = true;
            _pointerLine.material = CreateMaterial(Color.white, false);
            _pointerLine.enabled = false;

            _menuRoot.SetActive(false);
            UpdateButtonVisuals("HOLD A TO OPEN");
            _log.LogInfo("3D hand menu created.");
        }

        private void AddButton(string key, string label, float y, Action callback)
        {
            GameObject button = CreateCube("Button_" + key, _menuRoot.transform,
                new Vector3(0f, y, 0.009f), new Vector3(0.177f, 0.031f, 0.009f),
                new Color(0.12f, 0.16f, 0.23f, 1f), true);

            Renderer renderer = button.GetComponent<Renderer>();
            TextMesh text = CreateText("Label_" + key, button.transform, label,
                new Vector3(0f, 0f, 0.006f), 0.003f, 27, Color.white);

            MenuButton info = new MenuButton(key, label, button, renderer, text, callback);
            Collider collider = button.GetComponent<Collider>();
            if (collider != null)
                _buttonByCollider[collider.GetInstanceID()] = info;
        }

        private GameObject CreateCube(string name, Transform parent, Vector3 localPosition, Vector3 localScale, Color color, bool withCollider)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = localPosition;
            cube.transform.localRotation = Quaternion.identity;
            cube.transform.localScale = localScale;

            Renderer renderer = cube.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.material = new Material(_uiMaterial);
                renderer.material.color = color;
            }

            Collider collider = cube.GetComponent<Collider>();
            if (collider != null)
                collider.enabled = withCollider;

            return cube;
        }

        private TextMesh CreateText(string name, Transform parent, string text, Vector3 localPosition, float characterSize, int fontSize, Color color)
        {
            GameObject textObject = new GameObject(name);
            textObject.transform.SetParent(parent, false);
            textObject.transform.localPosition = localPosition;
            textObject.transform.localRotation = Quaternion.identity;
            textObject.transform.localScale = Vector3.one;

            TextMesh mesh = textObject.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.characterSize = characterSize;
            mesh.fontSize = fontSize;
            mesh.color = color;
            mesh.richText = false;
            return mesh;
        }

        private Material CreateMaterial(Color color, bool overlay)
        {
            Shader shader = Shader.Find(overlay ? "GUI/Text Shader" : "Unlit/Color");
            if (shader == null)
                shader = Shader.Find("Standard");

            Material material = new Material(shader);
            material.color = color;
            if (overlay)
            {
                material.renderQueue = 4000;
                if (material.HasProperty("_ZTest"))
                    material.SetInt("_ZTest", 8);
                if (material.HasProperty("_ZWrite"))
                    material.SetInt("_ZWrite", 0);
            }
            return material;
        }

        private void SetMenuVisible(bool visible)
        {
            _menuVisible = visible;
            if (_menuRoot != null && _menuRoot.activeSelf != visible)
                _menuRoot.SetActive(visible);
            if (_pointerLine != null)
                _pointerLine.enabled = visible;
        }

        private void FollowLeftHand()
        {
            Transform leftHand = GameBridge.LeftHand;
            if (_menuRoot == null || leftHand == null)
                return;

            if (_menuRoot.transform.parent != leftHand)
                _menuRoot.transform.SetParent(leftHand, false);

            _menuRoot.transform.localPosition = new Vector3(0.045f, 0.085f, 0.005f);
            _menuRoot.transform.localRotation = Quaternion.Euler(0f, -90f, 90f);
        }

        private void HandleMenuPointer()
        {
            Transform rightHand = GameBridge.RightHand;
            if (rightHand == null || _pointerLine == null)
                return;

            Ray ray = new Ray(rightHand.position, rightHand.forward);
            RaycastHit[] hits = Physics.RaycastAll(ray, 3.5f);
            MenuButton selected = null;
            float nearest = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider collider = hits[i].collider;
                if (collider == null)
                    continue;

                MenuButton button;
                if (_buttonByCollider.TryGetValue(collider.GetInstanceID(), out button) && hits[i].distance < nearest)
                {
                    selected = button;
                    nearest = hits[i].distance;
                }
            }

            Vector3 end = selected != null ? hits[FindHitIndex(hits, selected)].point : rightHand.position + rightHand.forward * 1.5f;
            _pointerLine.SetPosition(0, rightHand.position);
            _pointerLine.SetPosition(1, end);

            bool indexPressed = GameBridge.RightIndexPressed;
            if (indexPressed && !_wasIndexPressed && selected != null)
            {
                selected.OnPressed();
                UpdateButtonVisuals("SETTING UPDATED");
            }
            _wasIndexPressed = indexPressed;
        }

        private int FindHitIndex(RaycastHit[] hits, MenuButton target)
        {
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider != null && target.Root != null && hits[i].collider.gameObject == target.Root)
                    return i;
            }
            return 0;
        }

        private void UpdateMovementMods(bool aHeld)
        {
            Component player = GameBridge.Player;
            if (player == null)
            {
                if (!_warnedMissingPlayerApi)
                {
                    _log.LogWarning("Could not resolve GorillaLocomotion.GTPlayer/Player. Movement features will stay inactive until the game API is available.");
                    _warnedMissingPlayerApi = true;
                }
                RestoreSpeedAndArms();
                RestoreFly();
                RestoreNoClip();
                return;
            }
            _warnedMissingPlayerApi = false;

            UpdateSpeedBoost(player);
            UpdateLongArms(player);
            UpdateFly(player);
            UpdateNoClip(player, aHeld);
        }

        private void UpdateSpeedBoost(Component player)
        {
            if (!_speedEnabled)
            {
                RestoreSpeedAndArmsOnlySpeed();
                return;
            }

            if (!_speedCaptured)
            {
                float oldSpeed;
                float oldMultiplier;
                bool speedOk = GameBridge.TryGetFloat(player, "maxJumpSpeed", out oldSpeed);
                bool multiplierOk = GameBridge.TryGetFloat(player, "jumpMultiplier", out oldMultiplier);
                if (speedOk && multiplierOk)
                {
                    _originalMaxJumpSpeed = oldSpeed;
                    _originalJumpMultiplier = oldMultiplier;
                    _speedCaptured = true;
                }
                else
                {
                    _log.LogWarning("Speed Boost API fields were not found; this toggle is inactive on this game build.");
                    _speedEnabled = false;
                    return;
                }
            }

            SetFloatMember(player, "maxJumpSpeed", _originalMaxJumpSpeed * 1.65f);
            SetFloatMember(player, "jumpMultiplier", _originalJumpMultiplier * 1.35f);
        }

        private void UpdateLongArms(Component player)
        {
            if (!_longArmsEnabled)
            {
                RestoreLongArms(player);
                return;
            }

            if (!_armsCaptured)
            {
                float original;
                if (!GameBridge.TryGetFloat(player, "maxArmLength", out original))
                {
                    _log.LogWarning("Long Arms API field maxArmLength was not found; this toggle is inactive on this game build.");
                    _longArmsEnabled = false;
                    return;
                }
                _originalMaxArmLength = original;
                _armsCaptured = true;
            }

            SetFloatMember(player, "maxArmLength", Mathf.Clamp(_originalMaxArmLength * 1.55f, _originalMaxArmLength, 2.5f));
        }

        private void UpdateFly(Component player)
        {
            if (!_flyEnabled || !GameBridge.RightGrip)
            {
                RestoreFly();
                return;
            }

            if (_playerBody == null || _playerBody.gameObject != player.gameObject)
            {
                _playerBody = player.GetComponent<Rigidbody>();
                if (_playerBody == null)
                    _playerBody = player.GetComponentInChildren<Rigidbody>(true);
                if (_playerBody == null)
                    _playerBody = player.GetComponentInParent<Rigidbody>();
            }

            if (_playerBody == null)
                return;

            if (!_gravityCaptured)
            {
                _originalGravity = _playerBody.useGravity;
                _gravityCaptured = true;
            }

            _playerBody.useGravity = false;
            Transform head = GameBridge.Head;
            Vector3 direction = head != null ? head.forward : (GameBridge.RightHand != null ? GameBridge.RightHand.forward : Vector3.forward);
            direction.y = Mathf.Clamp(direction.y, -0.45f, 0.65f);
            direction.Normalize();

            float vertical = (GameBridge.LeftGrip ? 1f : 0f) - (GameBridge.LeftIndexPressed ? 1f : 0f);
            _playerBody.velocity = direction * 5.5f + Vector3.up * (vertical * 3.0f);
        }

        private void UpdateNoClip(Component player, bool aHeld)
        {
            if (_noClipArmed && aHeld)
            {
                if (!_noClipActive)
                {
                    _noClipColliders = player.GetComponentsInChildren<Collider>(true);
                    _noClipOriginalEnabled = new bool[_noClipColliders.Length];
                    for (int i = 0; i < _noClipColliders.Length; i++)
                    {
                        Collider collider = _noClipColliders[i];
                        _noClipOriginalEnabled[i] = collider != null && collider.enabled;
                        if (collider != null)
                            collider.enabled = false;
                    }
                    _noClipActive = true;
                }
            }
            else
            {
                RestoreNoClip();
            }
        }

        private void UpdatePlatforms()
        {
            if (!_platformsEnabled || _menuVisible || !GameBridge.RightIndexPressed || Time.time < _nextPlatformTime)
                return;

            Transform hand = GameBridge.RightHand;
            if (hand == null)
                return;

            GameObject platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
            platform.name = "GorillaHandMenu_Platform";
            platform.transform.position = hand.position - Vector3.up * 0.12f + hand.forward * 0.12f;
            platform.transform.rotation = Quaternion.identity;
            platform.transform.localScale = new Vector3(0.42f, 0.055f, 0.42f);

            Renderer renderer = platform.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.material = new Material(_uiMaterial);
                renderer.material.color = new Color(0.12f, 0.78f, 0.68f, 1f);
            }

            _platforms.Add(platform);
            UnityEngine.Object.Destroy(platform, 8f);
            _nextPlatformTime = Time.time + 0.28f;
            RemoveDestroyedPlatforms();
        }

        private void UpdateEsp()
        {
            if (!_espEnabled)
            {
                DestroyEspMarkers();
                return;
            }

            if (Time.time < _nextEspRefresh)
            {
                UpdateEspMarkerPositions();
                return;
            }
            _nextEspRefresh = Time.time + 0.35f;

            Type rigType = GameBridge.VRRigType;
            if (rigType == null)
                return;

            UnityEngine.Object[] objects = UnityEngine.Object.FindObjectsOfType(rigType);
            Component localRig = GameBridge.LocalRig;
            HashSet<int> activeIds = new HashSet<int>();

            for (int i = 0; i < objects.Length; i++)
            {
                Component rig = objects[i] as Component;
                if (rig == null || rig == localRig || !rig.gameObject.activeInHierarchy)
                    continue;

                int id = rig.GetInstanceID();
                activeIds.Add(id);
                GameObject marker;
                if (!_espMarkers.TryGetValue(id, out marker) || marker == null)
                {
                    marker = CreateEspMarker(rig.transform);
                    _espMarkers[id] = marker;
                }

                marker.transform.position = rig.transform.position + Vector3.up * 0.88f;
            }

            List<int> stale = new List<int>();
            foreach (KeyValuePair<int, GameObject> pair in _espMarkers)
            {
                if (!activeIds.Contains(pair.Key))
                    stale.Add(pair.Key);
            }

            for (int i = 0; i < stale.Count; i++)
                RemoveEspMarker(stale[i]);
        }

        private GameObject CreateEspMarker(Transform rigTransform)
        {
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            marker.name = "GorillaHandMenu_ESP";
            marker.transform.SetParent(rigTransform, true);
            marker.transform.localScale = new Vector3(0.48f, 0.78f, 0.42f);
            Collider collider = marker.GetComponent<Collider>();
            if (collider != null)
                UnityEngine.Object.Destroy(collider);

            Renderer renderer = marker.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.material = new Material(_espMaterial);
                renderer.material.color = new Color(0.05f, 0.95f, 0.8f, 1f);
            }
            return marker;
        }

        private void UpdateEspMarkerPositions()
        {
            foreach (KeyValuePair<int, GameObject> pair in _espMarkers)
            {
                if (pair.Value != null && pair.Value.transform.parent != null)
                    pair.Value.transform.position = pair.Value.transform.parent.position + Vector3.up * 0.88f;
            }
        }

        private void DestroyEspMarkers()
        {
            List<int> ids = new List<int>(_espMarkers.Keys);
            for (int i = 0; i < ids.Count; i++)
                RemoveEspMarker(ids[i]);
        }

        private void RemoveEspMarker(int id)
        {
            GameObject marker;
            if (_espMarkers.TryGetValue(id, out marker))
            {
                if (marker != null)
                    UnityEngine.Object.Destroy(marker);
                _espMarkers.Remove(id);
            }
        }

        private void UpdateButtonVisuals(string status)
        {
            foreach (KeyValuePair<int, MenuButton> pair in _buttonByCollider)
            {
                MenuButton button = pair.Value;
                bool on = false;
                bool armed = false;
                switch (button.Key)
                {
                    case "fly": on = _flyEnabled; break;
                    case "platforms": on = _platformsEnabled; break;
                    case "speed": on = _speedEnabled; break;
                    case "arms": on = _longArmsEnabled; break;
                    case "noclip": on = _noClipArmed; armed = _noClipArmed; break;
                    case "esp": on = _espEnabled; break;
                }
                button.SetVisual(on, armed);
            }

            // The subtitle is recreated only once and updated here.
            if (_menuRoot != null)
            {
                Transform subtitle = _menuRoot.transform.Find("Subtitle");
                TextMesh text = subtitle != null ? subtitle.GetComponent<TextMesh>() : null;
                if (text != null)
                    text.text = status;
            }
        }

        private void SetFloatMember(object target, string name, float value)
        {
            if (target == null)
                return;

            try
            {
                Type type = target.GetType();
                FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null && field.FieldType == typeof(float))
                {
                    field.SetValue(target, value);
                    return;
                }

                PropertyInfo property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (property != null && property.PropertyType == typeof(float) && property.CanWrite)
                    property.SetValue(target, value, null);
            }
            catch (Exception ex)
            {
                _log.LogWarning("Could not update " + name + ": " + ex.Message);
            }
        }

        private void RestoreSpeedAndArms()
        {
            Component player = GameBridge.Player;
            RestoreSpeedAndArmsOnlySpeed();
            if (player != null)
                RestoreLongArms(player);
        }

        private void RestoreSpeedAndArmsOnlySpeed()
        {
            if (!_speedCaptured)
                return;

            Component player = GameBridge.Player;
            if (player != null)
            {
                SetFloatMember(player, "maxJumpSpeed", _originalMaxJumpSpeed);
                SetFloatMember(player, "jumpMultiplier", _originalJumpMultiplier);
            }
            _speedCaptured = false;
        }

        private void RestoreLongArms(Component player)
        {
            if (!_armsCaptured)
                return;

            if (player != null)
                SetFloatMember(player, "maxArmLength", _originalMaxArmLength);
            _armsCaptured = false;
        }

        private void RestoreFly()
        {
            if (_playerBody != null && _gravityCaptured)
            {
                _playerBody.useGravity = _originalGravity;
                _playerBody.velocity = Vector3.zero;
            }
            _gravityCaptured = false;
            _playerBody = null;
        }

        private void RestoreNoClip()
        {
            if (!_noClipActive)
                return;

            if (_noClipColliders != null && _noClipOriginalEnabled != null)
            {
                int count = Math.Min(_noClipColliders.Length, _noClipOriginalEnabled.Length);
                for (int i = 0; i < count; i++)
                {
                    if (_noClipColliders[i] != null)
                        _noClipColliders[i].enabled = _noClipOriginalEnabled[i];
                }
            }

            _noClipColliders = null;
            _noClipOriginalEnabled = null;
            _noClipActive = false;
        }

        private void ResetGameplayEffects()
        {
            RestoreSpeedAndArms();
            RestoreFly();
            RestoreNoClip();
            DestroyEspMarkers();
            _speedEnabled = false;
            _longArmsEnabled = false;
            _flyEnabled = false;
            _noClipArmed = false;
            _espEnabled = false;
        }

        private void RemoveDestroyedPlatforms()
        {
            for (int i = _platforms.Count - 1; i >= 0; i--)
            {
                if (_platforms[i] == null)
                    _platforms.RemoveAt(i);
            }
        }
    }
}
