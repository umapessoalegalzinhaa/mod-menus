using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.XR;

namespace GorillaMod.Bridge
{
    public class GameBridge
    {
        // Para testes locais, pode retornar true.
        // Quando quiseres restringir a salas privadas ou modos MODDED_, usa IsPrivateOrModdedRoom().
        public bool IsRoomAllowed()
        {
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
                {
                    return false;
                }

                Type roomType = currentRoom.GetType();
                string roomName = roomType.GetProperty("Name")?.GetValue(currentRoom) as string ?? string.Empty;
                object isVisibleObj = roomType.GetProperty("IsVisible")?.GetValue(currentRoom);
                bool isVisible = isVisibleObj is bool visible && visible;

                bool isModded = roomName.IndexOf("MODDED", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isPrivate = !isVisible;

                return isModded || isPrivate;
            }
            catch
            {
                return false;
            }
        }

        public bool IsMenuTogglePressed()
        {
            if (TryGetRightHandButton(CommonUsages.primaryButton, out bool primaryPressed) && primaryPressed)
            {
                return true;
            }

            if (TryGetRightHandButton(CommonUsages.secondaryButton, out bool secondaryPressed) && secondaryPressed)
            {
                return true;
            }

            if (Input.GetKeyDown(KeyCode.F2) || Input.GetKeyDown(KeyCode.M))
            {
                return true;
            }

            return false;
        }

        private bool TryGetRightHandButton(InputFeatureUsage<bool> usage, out bool pressed)
        {
            pressed = false;

            var devices = new List<InputDevice>();
            InputDevices.GetDevicesAtXRNode(XRNode.RightHand, devices);

            foreach (InputDevice device in devices)
            {
                if (device.isValid && device.TryGetFeatureValue(usage, out bool value) && value)
                {
                    pressed = true;
                    return true;
                }
            }

            return false;
        }
    }
}
