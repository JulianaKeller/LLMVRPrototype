using System;
using LLMVRPrototype.SceneGeneration.SceneRepresentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace LLMVRPrototype.SceneGeneration.UnityIntegration.ComponentHandlers
{
    public class LightSceneComponentHandler : ISceneComponentHandler
    {
        public string ComponentTypeId => "light";

        public bool CanRead(GameObject gameObject)
        {
            return gameObject.GetComponent<Light>() != null;
        }

        public void Read(GameObject gameObject, SceneObject sceneObject)
        {
            Light light = GetSingleLight(gameObject);

            sceneObject.Components.Add(new SceneLight
            {
                Enabled = light.enabled,
                LightType = light.type.ToString(),
                Color = new SceneColor(light.color.r, light.color.g, light.color.b, light.color.a),
                Intensity = light.intensity,
                Range = light.range,
                SpotAngle = light.spotAngle,
                UseColorTemperature = light.useColorTemperature,
                ColorTemperature = light.colorTemperature,
                ShadowsEnabled = light.shadows != LightShadows.None,
                ShadowType = light.shadows.ToString(),
                ShadowStrength = light.shadowStrength,
                BounceIntensity = light.bounceIntensity,
                IndirectMultiplier = light.bounceIntensity
            });
        }

        public void Write(SceneObject sceneObject, GameObject gameObject)
        {
            SceneLight data = GetSceneLight(sceneObject);
            Light light = GetSingleLight(gameObject);

            if (!Enum.TryParse(data.LightType, out LightType lightType))
                throw new InvalidOperationException($"Invalid light type '{data.LightType}'.");

            if (!Enum.TryParse(data.ShadowType, out LightShadows shadowType))
                throw new InvalidOperationException($"Invalid shadow type '{data.ShadowType}'.");

            if (data.Color == null)
                throw new InvalidOperationException("SceneLight.Color cannot be null.");

            light.type = lightType;
            light.color = new Color(data.Color.R, data.Color.G, data.Color.B, data.Color.A);
            light.intensity = data.Intensity;
            light.range = data.Range;
            light.spotAngle = data.SpotAngle;
            light.useColorTemperature = data.UseColorTemperature;
            light.colorTemperature = data.ColorTemperature;
            light.shadows = data.ShadowsEnabled ? shadowType : LightShadows.None;
            light.shadowStrength = data.ShadowStrength;
            light.bounceIntensity = data.BounceIntensity;
            light.enabled = data.Enabled;
        }

        private static Light GetSingleLight(GameObject gameObject)
        {
            Light[] lights = gameObject.GetComponents<Light>();

            if (lights.Length != 1)
                throw new InvalidOperationException($"GameObject '{gameObject.name}' must contain exactly one Light component. Found {lights.Length}.");

            return lights[0];
        }

        private static SceneLight GetSceneLight(SceneObject sceneObject)
        {
            if (sceneObject.Components == null)
                throw new InvalidOperationException("SceneObject.Components cannot be null.");

            SceneLight data = null;

            foreach (SceneComponent component in sceneObject.Components)
            {
                if (component is SceneLight light)
                {
                    if (data != null)
                        throw new InvalidOperationException("SceneObject contains multiple SceneLight components.");

                    data = light;
                }
            }

            return data ?? throw new InvalidOperationException("SceneObject does not contain a SceneLight component.");
        }
    }
}