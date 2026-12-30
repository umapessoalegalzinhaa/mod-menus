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
        private readonly List<InputDevice> _devices = new List<InputDevice>();

        private object _pollerInstance;
        private FieldInfo _rightPrimary;
        private FieldInfo _rightSecondary;
        private FieldInfo _leftPrimary;
        private FieldInfo _leftSecondary;
        private FieldInfo _rightTrigger;
        private FieldInfo _leftTrigger;
        private bool _pollerChecked;

        private object _playerInstance;
        private FieldInfo _leftHandField;
        private FieldInfo _rightHandField;
        private bool _playerChecked;

        public GameBridge(ManualLogSource logger)
        {
            _logger = logger;
        }

        public bool IsInPrivateRoom() => true;

        public bool IsRightPrimaryButtonPressed()
        {
            BindControllerPoller();
            return ReadPollerBool(_rightPrimary)
                || ReadPollerBool(_rightSecondary)
                || ReadXrButton(XRNode.RightHand, CommonUsages.primaryButton)
                || ReadXrButton(XRNode.RightHand, CommonUsages.secondaryButton);
        }

        public bool IsLeftPrimaryButtonPressed()
        {
            BindControllerPoller();
            return ReadPollerBool(_leftPrimary)
                || ReadPollerBool(_leftSecondary)
                || ReadXrButton(XRNode.LeftHand, CommonUsages.primaryButton);
        }

        public bool IsRightTriggerPressed()
        {
            BindControllerPoller();
            return ReadPollerFloat(_rightTrigger)
                || ReadXrButton(XRNode.RightHand, CommonUsages.triggerButton);
        }

        public bool IsLeftTriggerPressed()
        {
            BindControllerPoller();
            return ReadPollerFloat(_leftTrigger)
                || ReadXrButton(XRNode.LeftHand, CommonUsages.triggerButton);
        }

        public Transform GetLeftHandTransform()
        {
            BindPlayer();
            return _leftHandField?.GetValue(_playerInstance) as Transform
                ?? FindTransform("Left Controller", "LeftHand");
        }

        public Transform GetRightHandTransform()
        {
            BindPlayer();
            return _rightHandField?.GetValue(_playerInstance) as Transform
                ?? FindTransform("Right Controller", "RightHand");
        }

        private void BindControllerPoller()
        {
            if (_pollerChecked)
                return;

            _pollerChecked = true;
            Type pollerType = ResolveType("ControllerInputPoller");
            if (pollerType == null)
                return;

            FieldInfo instanceField = pollerType.GetField("instance", BindingFlags.Public | BindingFlags.Static);
            _pollerInstance = instanceField?.GetValue(null);
            _rightPrimary = pollerType.GetField("rightControllerPrimaryButton", BindingFlags.Public | BindingFlags.Instance);
            _rightSecondary = pollerType.GetField("rightControllerSecondaryButton", BindingFlags.Public | BindingFlags.Instance);
            _leftPrimary = pollerType.GetField("leftControllerPrimaryButton", BindingFlags.Public | BindingFlags.Instance);
            _leftSecondary = pollerType.GetField("leftControllerSecondaryButton", BindingFlags.Public | BindingFlags.Instance);
            _rightTrigger = pollerType.GetField("rightControllerIndexFloat", BindingFlags.Public | BindingFlags.Instance);
            _leftTrigger = pollerType.GetField("leftControllerIndexFloat", BindingFlags.Public | BindingFlags.Instance);

            if (_pollerInstance != null)
                _logger?.LogInfo("[INPUT] ControllerInputPoller conectado.");
        }

        private void BindPlayer()
        {
            if (_playerChecked)
                return;

            _playerChecked = true;
            Type playerType = ResolveType("GorillaLocomotion.Player");
            if (playerType == null)
                return;

            PropertyInfo instanceProp = playerType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            _playerInstance = instanceProp?.GetValue(null);
            _leftHandField = playerType.GetField("leftHandTransform", BindingFlags.Public | BindingFlags.Instance);
            _rightHandField = playerType.GetField("rightHandTransform", BindingFlags.Public | BindingFlags.Instance);
        }

        private bool ReadPollerBool(FieldInfo field)
        {
            return _pollerInstance != null && field != null && field.GetValue(_pollerInstance) is bool v && v;
        }

        private bool ReadPollerFloat(FieldInfo field, float threshold = 0.5f)
        {
            return _pollerInstance != null && field != null && field.GetValue(_pollerInstance) is float v && v >= threshold;
        }

        private bool ReadXrButton(XRNode node, InputFeatureUsage<bool> usage)
        {
            _devices.Clear();
            InputDevices.GetDevicesAtXRNode(node, _devices);

            for (int i = 0; i < _devices.Count; i++)
            {
                if (_devices[i].isValid && _devices[i].TryGetFeatureValue(usage, out bool pressed) && pressed)
                    return true;
            }

            return false;
        }

        private static Transform FindTransform(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                GameObject obj = GameObject.Find(names[i]);
                if (obj != null)
                    return obj.transform;
            }

            return null;
        }

        private static Type ResolveType(string fullName)
        {
            Type type = Type.GetType(fullName);
            if (type != null)
                return type;

            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                type = asm.GetType(fullName, false);
                if (type != null)
                    return type;
            }

            return null;
        }
    }
}
