using System;

namespace LLMVRPrototype.SceneGeneration.SceneRepresentation
{
    [Serializable]
    public class SceneLight : SceneComponent
    {
        public bool Enabled = true;
        public string LightType = "Point";
        public SceneColor Color = new SceneColor();
        public float Intensity = 1f;
        public float Range = 10f;
        public float SpotAngle = 30f;
        public bool UseColorTemperature;
        public float ColorTemperature = 6570f;
        public bool ShadowsEnabled;
        public string ShadowType = "Soft";
        public float ShadowStrength = 1f;
        public float BounceIntensity = 1f;
        public float IndirectMultiplier = 1f;

        public SceneLight() : base("light") { }
    }
}