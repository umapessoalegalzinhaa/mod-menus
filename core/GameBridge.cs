using System;
using System.Reflection;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.XR;

namespace GorillaHandMenu.Core
{
    public sealed class GameBridge
    {
        private readonly ManualLogSource _logger;
        private Transform _cachedPlayerRoot;
        private Rigidbody _cachedPlayerRigidbody;
        private float _nextPlayerLookupTime;

        public GameBridge(ManualLogSource logger)
        {
            _logger = logger;
        }

        public bool IsInPrivateRoom()
        {
            try
            {
                Type photonNetwork = null;
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    photonNetwork = asm.GetType("Photon.Pun.PhotonNetwork");
                    if (photonNetwork != null)
                        break;
                }

                if (photonNetwork == null)
                    return true;

                PropertyInfo inRoomProp = photonNetwork.GetProperty("InRoom", BindingFlags.Public | BindingFlags.Static);
                if (inRoomProp == null || !(bool)inRoomProp.GetValue(null))
                    return false;

                PropertyInfo currentRoomProp = photonNetwork.GetProperty("CurrentRoom", BindingFlags.Public | BindingFlags.Static);
                object currentRoom = currentRoomProp?.GetValue(null);
                if (currentRoom == null)
                    return false;

                PropertyInfo isVisibleProp = currentRoom.GetType().GetProperty("IsVisible", BindingFlags.Public | BindingFlags.Instance);
                if (isVisibleProp != null)
                {
                    bool isVisible = (bool)isVisibleProp.GetValue(currentRoom);
                    return !isVisible;
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug("IsInPrivateRoom reflection check failed: " + ex.Message);
            }

            return true;
        }

        public Transform GetLeftHandTransform()
        {
            return FindTransformByNames(
                "LeftHand Controller",
                "LeftHandTriggerCollider",
                "leftHandTransform",
                "LeftHand",
                "Left Hand",
                "Left Controller");
        }

        public Transform GetRightHandTransform()
        {
            return FindTransformByNames(
                "RightHand Controller",
                "RightHandTriggerCollider",
                "rightHandTransform",
                "RightHand",
                "Right Hand",
                "Right Controller");
        }

        public Transform GetPlayerRoot()
        {
            if (_cachedPlayerRoot != null)
                return _cachedPlayerRoot;

            if (Time.time < _nextPlayerLookupTime)
                return null;

            _nextPlayerLookupTime = Time.time + 1.0f;

            string[] playerNames = { "GorillaPlayer", "Player Objects", "Local Gorilla Player" };
            for (int i = 0; i < playerNames.Length; i++)
            {
                GameObject go = GameObject.Find(playerNames[i]);
                if (go != null)
                {
                    _cachedPlayerRoot = go.transform;
                    _cachedPlayerRigidbody = go.GetComponent<Rigidbody>();
                    return _cachedPlayerRoot;
                }
            }

            if (Camera.main != null)
            {
                _cachedPlayerRoot = Camera.main.transform.root;
                _cachedPlayerRigidbody = _cachedPlayerRoot.GetComponent<Rigidbody>();
                return _cachedPlayerRoot;
            }

            return null;
        }

        public Rigidbody GetPlayerRigidbody()
        {
            if (_cachedPlayerRigidbody != null)
                return _cachedPlayerRigidbody;

            Transform root = GetPlayerRoot();
            if (root != null)
            {
                _cachedPlayerRigidbody = root.GetComponent<Rigidbody>();
            }
            return _cachedPlayerRigidbody;
        }

        public bool IsRightPrimaryButtonPressed()
        {
            InputDevice rightHand = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            return rightHand.isValid && rightHand.TryGetFeatureValue(CommonUsages.primaryButton, out bool pressed) && pressed;
        }

        public bool IsLeftPrimaryButtonPressed()
        {
            InputDevice leftHand = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            return leftHand.isValid && leftHand.TryGetFeatureValue(CommonUsages.primaryButton, out bool pressed) && pressed;
        }

        public bool IsRightTriggerPressed()
        {
            InputDevice rightHand = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            return rightHand.isValid && rightHand.TryGetFeatureValue(CommonUsages.trigger, out float value) && value > 0.6f;
        }

        public bool IsLeftTriggerPressed()
        {
            InputDevice leftHand = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            return leftHand.isValid && leftHand.TryGetFeatureValue(CommonUsages.trigger, out float value) && value > 0.6f;
        }

        public bool IsLeftGripPressed()
        {
            InputDevice leftHand = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            return leftHand.isValid && leftHand.TryGetFeatureValue(CommonUsages.grip, out float value) && value > 0.6f;
        }

        public bool IsRightGripPressed()
        {
            InputDevice rightHand = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            return rightHand.isValid && rightHand.TryGetFeatureValue(CommonUsages.grip, out float value) && value > 0.6f;
        }

        public Vector3 GetHeadForward()
        {
            return Camera.main != null ? Camera.main.transform.forward : Vector3.forward;
        }

        private Transform FindTransformByNames(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                GameObject go = GameObject.Find(names[i]);
                if (go != null)
                    return go.transform;
            }
            return null;
        }
    }
}
