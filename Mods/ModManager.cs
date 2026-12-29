using System.Collections.Generic;
using BepInEx.Logging;
using GorillaHandMenu.Core;
using UnityEngine;

namespace GorillaHandMenu.Mods
{
    public sealed class ModManager
    {
        private readonly GameBridge _bridge;
        private readonly ManualLogSource _logger;

        public bool FlyEnabled { get; set; }
        public bool FastFlyEnabled { get; set; }
        public bool PlatformsEnabled { get; set; }
        public bool InvisiblePlatformsEnabled { get; set; }
        public bool SpeedBoostEnabled { get; set; }
        public bool SuperSpeedEnabled { get; set; }
        public bool LongArmsEnabled { get; set; }
        public bool MegaArmsEnabled { get; set; }
        public bool NoClipEnabled { get; set; }
        public bool LowGravityEnabled { get; set; }
        public bool ZeroGravityEnabled { get; set; }
        public bool CheckpointEnabled { get; set; }
        public bool PlayerEspEnabled { get; set; }
        public bool GhostModeEnabled { get; set; }
        public bool SpinBotEnabled { get; set; }
        public bool FreezePlayerEnabled { get; set; }
        public bool FullBrightEnabled { get; set; }
        public bool BigHeadEnabled { get; set; }

        private GameObject _leftPlatform;
        private GameObject _rightPlatform;
        private GameObject _checkpointMarker;
        private Vector3 _checkpointPos;
        private bool _hasCheckpoint;

        private Vector3 _originalScale = Vector3.one;
        private bool _scaleCaptured;
        private Vector3 _originalGravity;
        private bool _gravityCaptured;
        private Color _originalAmbientLight;
        private bool _ambientCaptured;

        private readonly List<Collider> _disabledColliders = new List<Collider>();
        private bool _noClipActive;
        private Vector3 _frozenPosition;
        private bool _isFrozen;

        public ModManager(GameBridge bridge, ManualLogSource logger)
        {
            _bridge = bridge;
            _logger = logger;
        }

        public void Tick()
        {
            HandleFly();
            HandlePlatforms();
            HandleSpeedBoost();
            HandleArmsScale();
            HandleNoClip();
            HandleGravity();
            HandleCheckpoint();
            HandleSpinBot();
            HandleFreeze();
            HandleFullBright();
            HandleDebugStubs();
        }

        private void HandleFly()
        {
            if (!FlyEnabled && !FastFlyEnabled)
                return;

            if (_bridge.IsRightPrimaryButtonPressed())
                return;

            Transform player = _bridge.GetPlayerRoot();
            Rigidbody rb = _bridge.GetPlayerRigidbody();
            if (player != null && _bridge.IsRightTriggerPressed())
            {
                float speed = FastFlyEnabled ? 24f : 12f;
                Vector3 forward = _bridge.GetHeadForward();
                player.position += forward * (speed * Time.deltaTime);
                if (rb != null)
                    rb.velocity = Vector3.zero;
            }
        }

        private void HandlePlatforms()
        {
            if (!PlatformsEnabled && !InvisiblePlatformsEnabled)
            {
                DestroyPlatform(ref _leftPlatform);
                DestroyPlatform(ref _rightPlatform);
                return;
            }

            UpdateHandPlatform(ref _leftPlatform, _bridge.GetLeftHandTransform(), _bridge.IsLeftGripPressed(), "LeftPlatform", InvisiblePlatformsEnabled);
            UpdateHandPlatform(ref _rightPlatform, _bridge.GetRightHandTransform(), _bridge.IsRightGripPressed(), "RightPlatform", InvisiblePlatformsEnabled);
        }

        private void UpdateHandPlatform(ref GameObject platform, Transform hand, bool gripPressed, string name, bool invisible)
        {
            if (gripPressed && hand != null)
            {
                if (platform == null)
                {
                    platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    platform.name = name;
                    platform.transform.localScale = new Vector3(0.28f, 0.03f, 0.28f);
                    platform.transform.position = hand.position - Vector3.up * 0.03f;
                    platform.transform.rotation = hand.rotation;
                    Renderer r = platform.GetComponent<Renderer>();
                    if (r != null)
                    {
                        r.enabled = !invisible;
                        if (!invisible && r.material != null)
                            r.material.color = new Color(0.18f, 0.72f, 0.36f, 0.85f);
                    }
                }
            }
            else
            {
                DestroyPlatform(ref platform);
            }
        }

        private void DestroyPlatform(ref GameObject platform)
        {
            if (platform != null)
            {
                Object.Destroy(platform);
                platform = null;
            }
        }

        private void HandleSpeedBoost()
        {
            if (!SpeedBoostEnabled && !SuperSpeedEnabled)
                return;

            Transform player = _bridge.GetPlayerRoot();
            if (player != null && (_bridge.IsLeftGripPressed() || _bridge.IsRightGripPressed()))
            {
                float speed = SuperSpeedEnabled ? 14f : 6f;
                Vector3 flatForward = _bridge.GetHeadForward();
                flatForward.y = 0f;
                if (flatForward.sqrMagnitude > 0.001f)
                    player.position += flatForward.normalized * (speed * Time.deltaTime);
            }
        }

        private void HandleArmsScale()
        {
            Transform player = _bridge.GetPlayerRoot();
            if (player == null)
                return;

            if (!_scaleCaptured)
            {
                _originalScale = player.localScale;
                _scaleCaptured = true;
            }

            float multiplier = 1f;
            if (MegaArmsEnabled)
                multiplier = 1.8f;
            else if (LongArmsEnabled)
                multiplier = 1.35f;

            Vector3 targetScale = _originalScale * multiplier;
            if ((player.localScale - targetScale).sqrMagnitude > 0.0001f)
                player.localScale = targetScale;
        }

        private void HandleNoClip()
        {
            bool shouldNoClip = NoClipEnabled && _bridge.IsRightTriggerPressed();
            if (shouldNoClip == _noClipActive)
                return;

            _noClipActive = shouldNoClip;
            if (_noClipActive)
            {
                _disabledColliders.Clear();
                MeshCollider[] colliders = Object.FindObjectsOfType<MeshCollider>();
                for (int i = 0; i < colliders.Length; i++)
                {
                    if (colliders[i] != null && colliders[i].enabled)
                    {
                        colliders[i].enabled = false;
                        _disabledColliders.Add(colliders[i]);
                    }
                }
            }
            else
            {
                RestoreColliders();
            }
        }

        private void RestoreColliders()
        {
            for (int i = 0; i < _disabledColliders.Count; i++)
            {
                if (_disabledColliders[i] != null)
                    _disabledColliders[i].enabled = true;
            }
            _disabledColliders.Clear();
            _noClipActive = false;
        }

        private void HandleGravity()
        {
            if (!_gravityCaptured)
            {
                _originalGravity = Physics.gravity;
                _gravityCaptured = true;
            }

            if (ZeroGravityEnabled)
                Physics.gravity = Vector3.zero;
            else if (LowGravityEnabled)
                Physics.gravity = new Vector3(0f, -2.5f, 0f);
            else if (Physics.gravity != _originalGravity)
                Physics.gravity = _originalGravity;
        }

        private void HandleCheckpoint()
        {
            if (!CheckpointEnabled)
            {
                if (_checkpointMarker != null)
                {
                    Object.Destroy(_checkpointMarker);
                    _checkpointMarker = null;
                }
                _hasCheckpoint = false;
                return;
            }

            Transform player = _bridge.GetPlayerRoot();
            if (player == null)
                return;

            if (_bridge.IsLeftPrimaryButtonPressed())
            {
                _checkpointPos = player.position;
                _hasCheckpoint = true;
                if (_checkpointMarker == null)
                {
                    _checkpointMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    _checkpointMarker.name = "GorillaCheckpointMarker";
                    _checkpointMarker.transform.localScale = Vector3.one * 0.25f;
                    Collider col = _checkpointMarker.GetComponent<Collider>();
                    if (col != null)
                        Object.Destroy(col);
                    Renderer r = _checkpointMarker.GetComponent<Renderer>();
                    if (r != null && r.material != null)
                        r.material.color = new Color(0.95f, 0.78f, 0.15f, 0.8f);
                }
                _checkpointMarker.transform.position = _checkpointPos;
            }
            else if (_hasCheckpoint && _bridge.IsLeftTriggerPressed())
            {
                player.position = _checkpointPos;
                Rigidbody rb = _bridge.GetPlayerRigidbody();
                if (rb != null)
                    rb.velocity = Vector3.zero;
            }
        }

        private void HandleSpinBot()
        {
            if (!SpinBotEnabled)
                return;

            Transform player = _bridge.GetPlayerRoot();
            if (player != null)
            {
                player.Rotate(Vector3.up, 360f * Time.deltaTime, Space.World);
            }
        }

        private void HandleFreeze()
        {
            Transform player = _bridge.GetPlayerRoot();
            Rigidbody rb = _bridge.GetPlayerRigidbody();
            if (player == null)
                return;

            if (FreezePlayerEnabled)
            {
                if (!_isFrozen)
                {
                    _frozenPosition = player.position;
                    _isFrozen = true;
                }
                player.position = _frozenPosition;
                if (rb != null)
                    rb.velocity = Vector3.zero;
            }
            else
            {
                _isFrozen = false;
            }
        }

        private void HandleFullBright()
        {
            if (!_ambientCaptured)
            {
                _originalAmbientLight = RenderSettings.ambientLight;
                _ambientCaptured = true;
            }

            if (FullBrightEnabled)
                RenderSettings.ambientLight = Color.white;
            else if (RenderSettings.ambientLight != _originalAmbientLight)
                RenderSettings.ambientLight = _originalAmbientLight;
        }

        private void HandleDebugStubs()
        {
            if (PlayerEspEnabled)
                _logger.LogDebug("Player ESP active (private room).");
            if (GhostModeEnabled)
                _logger.LogDebug("Ghost Mode active (private room).");
            if (BigHeadEnabled)
                _logger.LogDebug("Big Head active (private room).");
        }

        public void ResetAll()
        {
            FlyEnabled = false;
            FastFlyEnabled = false;
            PlatformsEnabled = false;
            InvisiblePlatformsEnabled = false;
            SpeedBoostEnabled = false;
            SuperSpeedEnabled = false;
            LongArmsEnabled = false;
            MegaArmsEnabled = false;
            NoClipEnabled = false;
            LowGravityEnabled = false;
            ZeroGravityEnabled = false;
            CheckpointEnabled = false;
            PlayerEspEnabled = false;
            GhostModeEnabled = false;
            SpinBotEnabled = false;
            FreezePlayerEnabled = false;
            FullBrightEnabled = false;
            BigHeadEnabled = false;

            DestroyPlatform(ref _leftPlatform);
            DestroyPlatform(ref _rightPlatform);
            if (_checkpointMarker != null)
            {
                Object.Destroy(_checkpointMarker);
                _checkpointMarker = null;
            }
            _hasCheckpoint = false;

            RestoreColliders();

            if (_gravityCaptured)
                Physics.gravity = _originalGravity;
            if (_ambientCaptured)
                RenderSettings.ambientLight = _originalAmbientLight;

            Transform player = _bridge.GetPlayerRoot();
            if (player != null && _scaleCaptured)
                player.localScale = _originalScale;

            _isFrozen = false;
        }
    }
}
