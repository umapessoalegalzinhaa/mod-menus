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
                || Input.GetKey(KeyCode.F2)
                || Input.GetKey(KeyCode.M);
        }

        public bool IsLeftPrimaryButtonPressed()
        {
            return TryGetHandButton(XRNode.LeftHand, CommonUsages.primaryButton)
                || Input.GetKey(KeyCode.F3);
        }

        public bool IsRightTriggerPressed()
        {
            return TryGetHandButton(XRNode.RightHand, CommonUsages.triggerButton)
                || Input.GetMouseButton(0);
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
            return FindFirstTransformByNames("Left Controller", "LeftHand", "LeftHand Controller", "Player VR Controller/LeftHand");
        }

        public Transform GetRightHandTransform()
        {
            return FindFirstTransformByNames("Right Controller", "RightHand", "RightHand Controller", "Player VR Controller/RightHand");
        }

        public Transform GetPlayerRoot()
        {
            return FindFirstTransformByNames("Gorilla Player", "Player", "GorillaLocomotion.Player", "XR Origin");
        }

        public Rigidbody GetPlayerRigidbody()
        {
            Transform player = GetPlayerRoot();
            return player != null
                ? (player.GetComponentInParent<Rigidbody>() ?? player.GetComponent<Rigidbody>())
                : null;
        }

        public Vector3 GetHeadForward()
        {
            Camera mainCam = Camera.main;
            if (mainCam != null)
                return mainCam.transform.forward;

            Transform head = FindFirstTransformByNames("Main Camera", "CenterEyeAnchor", "Head");
            return head != null ? head.forward : Vector3.forward;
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
