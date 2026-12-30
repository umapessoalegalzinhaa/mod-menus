using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.XR;

namespace GorillaHandMenu.Core
{
    public sealed class GameBridge
    {
        private readonly ManualLogSource _logger;
        private readonly List<InputDevice> _deviceCache = new List<InputDevice>();

        private bool _reflectionInitialized;
        private PropertyInfo _instanceProperty;
        private FieldInfo _leftHandTransformField;
        private FieldInfo _rightHandTransformField;
        private FieldInfo _headColliderField;
        private FieldInfo _playerRigidBodyField;

        public GameBridge(ManualLogSource logger)
        {
            _logger = logger;
        }

        public bool IsInPrivateRoom()
        {
            // Mantém ativo durante testes locais; quando quiser restringir, retorne IsPrivateOrModdedRoom().
            return true;
        }

        public bool IsPrivateOrModdedRoom()
        {
            try
            {
                Type photonNetworkType = Type.GetType("Photon.Pun.PhotonNetwork, PhotonUnityNetworking");
                PropertyInfo currentRoomProp = photonNetworkType?.GetProperty(
                    "CurrentRoom",
                    BindingFlags.Public | BindingFlags.Static
                );

                object currentRoom = currentRoomProp?.GetValue(null);
                if (currentRoom == null)
                    return false;

                Type roomType = currentRoom.GetType();
                string roomName = roomType.GetProperty("Name")?.GetValue(currentRoom) as string ?? string.Empty;
                object isVisibleObj = roomType.GetProperty("IsVisible")?.GetValue(currentRoom);
                bool isVisible = isVisibleObj is bool visible && visible;

                bool isModded = roomName.IndexOf("MODDED", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isPrivate = !isVisible;

                return isModded || isPrivate;
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"IsPrivateOrModdedRoom fallback: {ex.Message}");
                return false;
            }
        }

        public bool IsRightPrimaryButtonPressed()
        {
            return TryGetHandButton(XRNode.RightHand, CommonUsages.primaryButton)
                || TryGetHandButton(XRNode.RightHand, CommonUsages.secondaryButton)
                || TryGetHandButton(XRNode.LeftHand, CommonUsages.primaryButton);
        }

        public bool IsLeftPrimaryButtonPressed()
        {
            return TryGetHandButton(XRNode.LeftHand, CommonUsages.primaryButton)
                || TryGetHandButton(XRNode.LeftHand, CommonUsages.secondaryButton);
        }

        public bool IsRightTriggerPressed()
        {
            return TryGetHandButton(XRNode.RightHand, CommonUsages.triggerButton);
        }

        public bool IsLeftTriggerPressed()
        {
            return TryGetHandButton(XRNode.LeftHand, CommonUsages.triggerButton);
        }

        public bool IsRightGripPressed()
        {
            return TryGetHandButton(XRNode.RightHand, CommonUsages.gripButton);
        }

        public bool IsLeftGripPressed()
        {
            return TryGetHandButton(XRNode.LeftHand, CommonUsages.gripButton);
        }

        public Transform GetLeftHandTransform()
        {
            object playerInstance = GetGorillaPlayerInstance();
            if (playerInstance != null && _leftHandTransformField?.GetValue(playerInstance) is Transform t && t != null)
                return t;

            return FindFirstTransformByNames("Left Controller", "LeftHand", "LeftHand Controller", "Player VR Controller/LeftHand");
        }

        public Transform GetRightHandTransform()
        {
            object playerInstance = GetGorillaPlayerInstance();
            if (playerInstance != null && _rightHandTransformField?.GetValue(playerInstance) is Transform t && t != null)
                return t;

            return FindFirstTransformByNames("Right Controller", "RightHand", "RightHand Controller", "Player VR Controller/RightHand");
        }

        public Transform GetPlayerRoot()
        {
            object playerInstance = GetGorillaPlayerInstance();
            if (playerInstance is Component comp && comp != null)
                return comp.transform;

            return FindFirstTransformByNames("Gorilla Player", "Player", "GorillaLocomotion.Player", "XR Origin");
        }

        public Rigidbody GetPlayerRigidbody()
        {
            object playerInstance = GetGorillaPlayerInstance();
            if (playerInstance != null && _playerRigidBodyField?.GetValue(playerInstance) is Rigidbody rb && rb != null)
                return rb;

            Transform player = GetPlayerRoot();
            return player != null
                ? (player.GetComponentInParent<Rigidbody>() ?? player.GetComponent<Rigidbody>())
                : null;
        }

        public Vector3 GetHeadForward()
        {
            object playerInstance = GetGorillaPlayerInstance();
            if (playerInstance != null && _headColliderField?.GetValue(playerInstance) is Collider headCol && headCol != null)
                return headCol.transform.forward;

            Camera mainCam = Camera.main;
            if (mainCam != null)
                return mainCam.transform.forward;

            Transform head = FindFirstTransformByNames("Main Camera", "CenterEyeAnchor", "Head");
            return head != null ? head.forward : Vector3.forward;
        }

        private object GetGorillaPlayerInstance()
        {
            EnsureReflectionMembers();
            if (_instanceProperty == null)
                return null;

            try
            {
                return _instanceProperty.GetValue(null);
            }
            catch
            {
                return null;
            }
        }

        private void EnsureReflectionMembers()
        {
            if (_reflectionInitialized)
                return;

            _reflectionInitialized = true;

            try
            {
                Type playerType = FindTypeAcrossAssemblies("GorillaLocomotion.Player");
                if (playerType == null)
                    return;

                _instanceProperty = playerType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                _leftHandTransformField = playerType.GetField("leftHandTransform", BindingFlags.Public | BindingFlags.Instance);
                _rightHandTransformField = playerType.GetField("rightHandTransform", BindingFlags.Public | BindingFlags.Instance);
                _headColliderField = playerType.GetField("headCollider", BindingFlags.Public | BindingFlags.Instance);
                _playerRigidBodyField = playerType.GetField("playerRigidBody", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"GorillaLocomotion.Player reflection fallback: {ex.Message}");
            }
        }

        private static Type FindTypeAcrossAssemblies(string fullName)
        {
            Type direct = Type.GetType(fullName);
            if (direct != null)
                return direct;

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type found = assemblies[i].GetType(fullName, throwOnError: false);
                if (found != null)
                    return found;
            }

            return null;
        }

        private bool TryGetHandButton(XRNode node, InputFeatureUsage<bool> usage)
        {
            _deviceCache.Clear();
            InputDevices.GetDevicesAtXRNode(node, _deviceCache);

            for (int i = 0; i < _deviceCache.Count; i++)
            {
                InputDevice device = _deviceCache[i];
                if (device.isValid && device.TryGetFeatureValue(usage, out bool pressed) && pressed)
                    return true;
            }

            return false;
        }

        private static Transform FindFirstTransformByNames(params string[] candidateNames)
        {
            for (int i = 0; i < candidateNames.Length; i++)
            {
                string candidate = candidateNames[i].Trim();
                if (string.IsNullOrEmpty(candidate))
                    continue;

                GameObject found = GameObject.Find(candidate);
                if (found != null)
                    return found.transform;
            }

            return null;
        }
    }
}
