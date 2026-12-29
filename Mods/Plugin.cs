using BepInEx;
using GorillaHandMenu.Core;
using UnityEngine;

namespace GorillaHandMenu
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.openai.gorillahandmenu";
        public const string PluginName = "Gorilla Hand Menu";
        public const string PluginVersion = "1.0.0";

        private HandMenuController _controller;

        private void Awake()
        {
            Logger.LogInfo(PluginName + " " + PluginVersion + " loading.");
            _controller = new HandMenuController(Logger);
        }

        private void Update()
        {
            if (_controller == null)
                return;

            try
            {
                _controller.Tick();
            }
            catch (System.Exception ex)
            {
                Logger.LogError("Hand menu update failed safely: " + ex);
                _controller.ResetRuntimeEffects();
            }
        }

        private void OnDestroy()
        {
            if (_controller != null)
            {
                _controller.Dispose();
                _controller = null;
            }
        }
    }
}
