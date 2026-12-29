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
                    return true; // Permite testar se o Photon não for encontrado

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
