using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Generation.Runtime
{
    public static class DungeonLighting
    {
        private const string TorchName = "Torch";

        public static void Setup(
            GenerationConfig config,
            Transform player,
            bool shadows)
        {
            float radius = Mathf.Max(0.01f, config.torchRadius);
            Color tint = config.torchColor;

            Shader.SetGlobalFloat("_ActorAmbient", config.ambientLight);
            Shader.SetGlobalFloat(
                "_LightPixelsPerUnit", config.lightPixelsPerUnit);
            Shader.SetGlobalFloat("_LightSteps", config.lightSteps);

            Shader.SetGlobalFloat("_TorchRadius", radius);
            Shader.SetGlobalFloat(
                "_TorchIntensity", Mathf.Max(0f, config.torchIntensity));
            Shader.SetGlobalVector(
                "_TorchColor",
                new Vector4(tint.r, tint.g, tint.b, tint.a));

            foreach (var light in Object.FindObjectsByType<Light2D>())
            {
                if (light.lightType == Light2D.LightType.Global
                    && light.blendStyleIndex == 0)
                {
                    light.color = Color.white;
                    light.intensity = config.ambientLight;
                }
            }

            if (player == null)
                return;

            PixelLit.World(player.gameObject);

            Transform existing = player.Find(TorchName);
            GameObject go;

            if (existing == null)
            {
                go = new GameObject(TorchName);
                go.transform.SetParent(player, false);
            }
            else
            {
                go = existing.gameObject;
            }

            var torch = go.GetComponent<Light2D>();
            if (torch == null)
                torch = go.AddComponent<Light2D>();

            // This light supplies wall visibility, not the visible rings.
            torch.lightType = Light2D.LightType.Point;
            torch.blendStyleIndex = 1;
            torch.color = Color.white;
            torch.intensity = 1f;
            torch.overlapOperation = Light2D.OverlapOperation.Additive;

            // Keep the entire visible circle inside the flat-lit area.
            torch.pointLightInnerRadius = radius + 1f;
            torch.pointLightOuterRadius = radius + 2f;

            torch.shadowsEnabled = shadows;
            torch.shadowIntensity = 1f;

            if (go.GetComponent<LightPixelGrid>() == null)
                go.AddComponent<LightPixelGrid>();
        }
    }
}