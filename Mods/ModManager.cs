using System;
using System.Collections.Generic;
using BepInEx.Logging;
using GorillaHandMenu.Core;
using UnityEngine;
using Object = UnityEngine.Object;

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

        private bool _wasFlying;
        private bool _originalRbUseGravity;
        private bool _rbGravityCaptured;

        private GameObject _leftPlatform;
        private GameObject _rightPlatform;
        private Material _leftPlatformMaterial;
        private Material _rightPlatformMaterial;

        private GameObject _checkpointMarker;
        private Material _checkpointMaterial;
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
        private float _nextStubLogTime;

        public ModManager(GameBridge bridge, ManualLogSource logger)
        {
            _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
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

        private static Material CreateColoredMaterial(Renderer renderer, Color color)
        {
            Shader shader = Shader.Find("Standard");
            Material mat = shader != null ? new Material(shader) : new Material(renderer.sharedMaterial);
            mat.color = color;
            return mat;
        }

        private void HandleFly()
        {
            bool canFly = (FlyEnabled || FastFlyEnabled) && !_bridge.IsRightPrimaryButtonPressed();
            bool flyingNow = canFly && _bridge.IsRightTriggerPressed();

            Transform player = _bridge.GetPlayerRoot();
            Rigidbody rb = _bridge.GetPlayerRigidbody();

            if (flyingNow && player != null)
            {
                if (rb != null && !_rbGravityCaptured)
                {
                    _originalRbUseGravity = rb.useGravity;
                    _rbGravityCaptured = true;
                }

                if (rb != null)
                {
                    rb.useGravity = false;
                    if (!rb.isKinematic)
                        rb.velocity = Vector3.zero;
                }

                float speed = FastFlyEnabled ? 24f : 12f;
                Vector3 direction = _bridge.GetHeadForward();
                if (direction.sqrMagnitude > 0.0001f)
                    player.position += direction.normalized * (speed * Time.deltaTime);

                _wasFlying = true;
            }
            else if (_wasFlying)
            {
                RestoreFlyState(rb);
            }
        }

        private void RestoreFlyState(Rigidbody rb = null)
        {
            if (rb == null)
                rb = _bridge.GetPlayerRigidbody();

            if (rb != null && _rbGravityCaptured)
                rb.useGravity = _originalRbUseGravity;

            _wasFlying = false;
            _rbGravityCaptured = false;
        }

        private void HandlePlatforms()
        {
            bool enabledAny = PlatformsEnabled || InvisiblePlatformsEnabled;
            if (!enabledAny)
            {
                DestroyPlatform(ref _leftPlatform, ref _leftPlatformMaterial);
                DestroyPlatform(ref _rightPlatform, ref _rightPlatformMaterial);
                return;
            }

            UpdateHandPlatform(
                ref _leftPlatform,
                ref _leftPlatformMaterial,
                _bridge.GetLeftHandTransform(),
                _bridge.IsLeftGripPressed(),
                "LeftPlatform",
                InvisiblePlatformsEnabled);

            UpdateHandPlatform(
                ref _rightPlatform,
                ref _rightPlatformMaterial,
                _bridge.GetRightHandTransform(),
                _bridge.IsRightGripPressed(),
                "RightPlatform",
                InvisiblePlatformsEnabled);
        }

        private void UpdateHandPlatform(
            ref GameObject platform,
            ref Material platformMaterial,
            Transform hand,
            bool gripPressed,
            string name,
            bool invisible)
        {
            if (!gripPressed || hand == null)
            {
                DestroyPlatform(ref platform, ref platformMaterial);
                return;
            }

            if (platform == null)
            {
                platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
                platform.name = name;
                platform.transform.localScale = new Vector3(0.28f, 0.03f, 0.28f);

                Renderer r = platform.GetComponent<Renderer>();
                if (r != null)
                {
                    platformMaterial = CreateColoredMaterial(r, new Color(0.18f, 0.72f, 0.36f, 0.85f));
                    r.material = platformMaterial;
                }
            }

            platform.transform.position = hand.position - (Vector3.up * 0.03f);
            platform.transform.rotation = hand.rotation;

            Renderer renderer = platform.GetComponent<Renderer>();
            if (renderer != null && renderer.enabled != !invisible)
                renderer.enabled = !invisible;
        }

        private void DestroyPlatform(ref GameObject platform, ref Material platformMaterial)
        {
            if (platform != null)
            {
                Object.Destroy(platform);
                platform = null;
            }

            if (platformMaterial != null)
            {
                Object.Destroy(platformMaterial);
                platformMaterial = null;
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

            if (shouldNoClip)
            {
                DisableMeshColliders();
                _noClipActive = true;
            }
            else
            {
                RestoreColliders();
            }
        }

        private void DisableMeshColliders()
        {
            _disabledColliders.Clear();
            MeshCollider[] colliders = Object.FindObjectsOfType<MeshCollider>();

            for (int i = 0; i < colliders.Length; i++)
            {
                MeshCollider col = colliders[i];
                if (col != null && col.enabled)
                {
                    col.enabled = false;
                    _disabledColliders.Add(col);
                }
            }
        }

        private void RestoreColliders()
        {
            for (int i = 0; i < _disabledColliders.Count; i++)
            {
                Collider col = _disabledColliders[i];
                if (col != null)
                    col.enabled = true;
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

            Vector3 targetGravity = _originalGravity;
            if (ZeroGravityEnabled)
                targetGravity = Vector3.zero;
            else if (LowGravityEnabled)
                targetGravity = new Vector3(0f, -2.5f, 0f);

            if (Physics.gravity != targetGravity)
                Physics.gravity = targetGravity;
        }

        private void HandleCheckpoint()
        {
            if (!CheckpointEnabled)
            {
                ClearCheckpoint();
                return;
            }

            Transform player = _bridge.GetPlayerRoot();
            if (player == null)
                return;

            if (_bridge.IsLeftPrimaryButtonPressed())
            {
                _checkpointPos = player.position;
                _hasCheckpoint = true;
                EnsureCheckpointMarker();
                _checkpointMarker.transform.position = _checkpointPos;
            }
            else if (_hasCheckpoint && _bridge.IsLeftTriggerPressed())
            {
                player.position = _checkpointPos;
                Rigidbody rb = _bridge.GetPlayerRigidbody();
                if (rb != null && !rb.isKinematic)
                    rb.velocity = Vector3.zero;
            }
        }

        private void EnsureCheckpointMarker()
        {
            if (_checkpointMarker != null)
                return;

            _checkpointMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _checkpointMarker.name = "GorillaCheckpointMarker";
            _checkpointMarker.transform.localScale = Vector3.one * 0.25f;

            Collider col = _checkpointMarker.GetComponent<Collider>();
            if (col != null)
                Object.Destroy(col);

            Renderer r = _checkpointMarker.GetComponent<Renderer>();
            if (r != null)
            {
                _checkpointMaterial = CreateColoredMaterial(r, new Color(0.95f, 0.78f, 0.15f, 0.8f));
                r.material = _checkpointMaterial;
            }
        }

        private void ClearCheckpoint()
        {
            if (_checkpointMarker != null)
            {
                Object.Destroy(_checkpointMarker);
                _checkpointMarker = null;
            }

            if (_checkpointMaterial != null)
            {
                Object.Destroy(_checkpointMaterial);
                _checkpointMaterial = null;
            }

            _hasCheckpoint = false;
        }

        private void HandleSpinBot()
        {
            if (!SpinBotEnabled)
                return;

            Transform player = _bridge.GetPlayerRoot();
            if (player != null)
                player.Rotate(Vector3.up, 360f * Time.deltaTime, Space.World);
        }

        private void HandleFreeze()
        {
            Transform player = _bridge.GetPlayerRoot();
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
                Rigidbody rb = _bridge.GetPlayerRigidbody();
                if (rb != null && !rb.isKinematic)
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

            Color targetColor = FullBrightEnabled ? Color.white : _originalAmbientLight;
            if (RenderSettings.ambientLight != targetColor)
                RenderSettings.ambientLight = targetColor;
        }

        private void HandleDebugStubs()
        {
            if (Time.time < _nextStubLogTime)
                return;

            if (PlayerEspEnabled)
                _logger.LogDebug("Player ESP active (private room).");
            if (GhostModeEnabled)
                _logger.LogDebug("Ghost Mode active (private room).");
            if (BigHeadEnabled)
                _logger.LogDebug("Big Head active (private room).");

            if (PlayerEspEnabled || GhostModeEnabled || BigHeadEnabled)
                _nextStubLogTime = Time.time + 3f;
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

            RestoreFlyState();
            DestroyPlatform(ref _leftPlatform, ref _leftPlatformMaterial);
            DestroyPlatform(ref _rightPlatform, ref _rightPlatformMaterial);
            ClearCheckpoint();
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
