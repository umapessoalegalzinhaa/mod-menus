using System;
using System.Reflection;
using UnityEngine;

namespace GorillaHandMenu.Core
{
    /// <summary>
    /// Uses reflection for game-owned members so this project does not need to
    /// compile against a particular Assembly-CSharp build. Runtime member names
    /// are based on current public Gorilla Tag modding examples.
    /// </summary>
    internal static class GameBridge
    {
        private const BindingFlags AllInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags AllStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static object _poller;
        private static Type _pollerType;
        private static object _tagger;
        private static Type _taggerType;
        private static Component _player;
        private static Type _vrRigType;

        public static Transform LeftHand
        {
            get { return GetMemberValue(Tagger, "leftHandTransform") as Transform; }
        }

        public static Transform RightHand
        {
            get { return GetMemberValue(Tagger, "rightHandTransform") as Transform; }
        }

        public static Transform Head
        {
            get
            {
                object collider = GetMemberValue(Tagger, "headCollider");
                Component component = collider as Component;
                return component != null ? component.transform : null;
            }
        }

        public static Component LocalRig
        {
            get { return GetMemberValue(Tagger, "offlineVRRig") as Component; }
        }

        public static Component Player
        {
            get
            {
                if (_player != null)
                    return _player;

                string[] candidates =
                {
                    "GorillaLocomotion.GTPlayer",
                    "GorillaLocomotion.Player"
                };

                for (int i = 0; i < candidates.Length; i++)
                {
                    Type type = FindType(candidates[i]);
                    if (type == null)
                        continue;

                    object instance = GetStaticMember(type, "Instance");
                    Component component = instance as Component;
                    if (component != null)
                    {
                        _player = component;
                        return _player;
                    }
                }

                return null;
            }
        }

        public static bool RightA
        {
            get { return ReadBool(Poller, "rightControllerPrimaryButton"); }
        }

        public static bool RightIndexPressed
        {
            get { return ReadFloat(Poller, "rightControllerIndexFloat") > 0.55f; }
        }

        public static bool RightGrip
        {
            get { return ReadBool(Poller, "rightGrab"); }
        }

        public static bool LeftGrip
        {
            get { return ReadBool(Poller, "leftGrab"); }
        }

        public static bool LeftIndexPressed
        {
            get { return ReadFloat(Poller, "leftControllerIndexFloat") > 0.55f; }
        }

        public static Type VRRigType
        {
            get
            {
                if (_vrRigType == null)
                    _vrRigType = FindType("VRRig");
                return _vrRigType;
            }
        }

        public static bool IsPrivateRoom()
        {
            // A missing network/room API is treated as NOT private (fail closed).
            Type photonType = FindType("Photon.Pun.PhotonNetwork");
            if (photonType == null)
                return false;

            object room = GetStaticMember(photonType, "CurrentRoom");
            if (room == null)
                return false;

            object visible = GetMemberValue(room, "IsVisible");
            return visible is bool && !(bool)visible;
        }

        public static Type FindType(string fullName)
        {
            Type type = Type.GetType(fullName + ", Assembly-CSharp", false);
            if (type != null)
                return type;

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                try
                {
                    type = assemblies[i].GetType(fullName, false);
                    if (type != null)
                        return type;
                }
                catch
                {
                    // Ignore assemblies that cannot be inspected.
                }
            }

            return null;
        }

        public static object GetMemberValue(object target, string name)
        {
            if (target == null)
                return null;

            Type type = target as Type ?? target.GetType();
            object instance = target is Type ? null : target;
            BindingFlags flags = target is Type ? AllStatic : AllInstance;

            try
            {
                PropertyInfo property = type.GetProperty(name, flags);
                if (property != null && property.GetIndexParameters().Length == 0)
                    return property.GetValue(instance, null);

                FieldInfo field = type.GetField(name, flags);
                if (field != null)
                    return field.GetValue(instance);
            }
            catch
            {
                // Game members can change between updates; callers handle null.
            }

            return null;
        }

        public static bool TryGetFloat(object target, string name, out float value)
        {
            value = 0f;
            if (target == null)
                return false;

            Type type = target.GetType();
            try
            {
                FieldInfo field = type.GetField(name, AllInstance);
                if (field != null && field.FieldType == typeof(float))
                {
                    value = (float)field.GetValue(target);
                    return true;
                }

                PropertyInfo property = type.GetProperty(name, AllInstance);
                if (property != null && property.PropertyType == typeof(float) && property.CanRead)
                {
                    value = (float)property.GetValue(target, null);
                    return true;
                }
            }
            catch
            {
                // Return false instead of breaking the plugin update loop.
            }

            return false;
        }

        public static bool TrySetFloat(object target, string name, float value, out float oldValue)
        {
            oldValue = 0f;
            if (target == null)
                return false;

            Type type = target.GetType();
            try
            {
                FieldInfo field = type.GetField(name, AllInstance);
                if (field != null && field.FieldType == typeof(float))
                {
                    oldValue = (float)field.GetValue(target);
                    field.SetValue(target, value);
                    return true;
                }

                PropertyInfo property = type.GetProperty(name, AllInstance);
                if (property != null && property.PropertyType == typeof(float) && property.CanRead && property.CanWrite)
                {
                    oldValue = (float)property.GetValue(target, null);
                    property.SetValue(target, value, null);
                    return true;
                }
            }
            catch
            {
                // Return false instead of breaking the plugin update loop.
            }

            return false;
        }

        private static object Tagger
        {
            get
            {
                if (_tagger == null)
                {
                    _taggerType = FindType("GorillaTagger");
                    if (_taggerType != null)
                        _tagger = GetStaticMember(_taggerType, "Instance");
                }
                return _tagger;
            }
        }

        private static object Poller
        {
            get
            {
                if (_poller == null)
                {
                    _pollerType = FindType("ControllerInputPoller");
                    if (_pollerType != null)
                        _poller = GetStaticMember(_pollerType, "instance");
                }
                return _poller;
            }
        }

        private static object GetStaticMember(Type type, string name)
        {
            if (type == null)
                return null;

            try
            {
                PropertyInfo property = type.GetProperty(name, AllStatic);
                if (property != null)
                    return property.GetValue(null, null);

                FieldInfo field = type.GetField(name, AllStatic);
                if (field != null)
                    return field.GetValue(null);
            }
            catch
            {
                // The bridge is deliberately fail-safe.
            }

            return null;
        }

        private static bool ReadBool(object target, string name)
        {
            object value = GetMemberValue(target, name);
            return value is bool && (bool)value;
        }

        private static float ReadFloat(object target, string name)
        {
            object value = GetMemberValue(target, name);
            if (value is float)
                return (float)value;
            if (value is double)
                return (float)(double)value;
            return 0f;
        }
    }
}
