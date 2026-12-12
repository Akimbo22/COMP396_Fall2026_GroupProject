using UnityEngine;
using ModularSciFiPack;

namespace RobotFPSMinimal
{
    // Scene instances only, never prefab assets. Shared by HUD, enemies and test tools.
    public static class RobotPlayerLocator
    {
        public static bool IsLive(SimpleFirstPersonController p)
        {
            return p != null && p.isActiveAndEnabled && !p.IsDead && p.gameObject.scene.IsValid() && p.gameObject.scene.isLoaded;
        }

        public static SimpleFirstPersonController FindLivePlayer()
        {
            // Prefer the active gameplay camera's owner in single-player projects.
            var camera = Camera.main;
            if (camera != null)
            {
                var owner = camera.GetComponentInParent<SimpleFirstPersonController>();
                if (IsLive(owner)) return owner;
            }
            foreach (var p in Object.FindObjectsByType<SimpleFirstPersonController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (IsLive(p)) return p;
            return null;
        }
    }
}
