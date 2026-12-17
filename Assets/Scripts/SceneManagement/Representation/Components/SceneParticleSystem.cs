using System;

namespace LLMVRPrototype.SceneGeneration.SceneRepresentation
{
    [Serializable]
    public class SceneParticleSystem : SceneComponent
    {
        public bool Enabled = true;
        public bool PlayOnAwake = true;
        public bool Loop = true;
        public float Duration = 5f;
        public float SimulationSpeed = 1f;
        public float StartLifetime = 5f;
        public float StartSpeed = 5f;
        public float StartSize = 1f;
        public SceneColor StartColor = new SceneColor();
        public int MaxParticles = 1000;
        public bool EmissionEnabled = true;
        public float EmissionRate = 10f;

        public SceneParticleSystem() : base("particle_system") { }
    }
}