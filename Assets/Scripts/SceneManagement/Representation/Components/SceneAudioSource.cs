using System;

namespace LLMVRPrototype.SceneGeneration.SceneRepresentation
{
    [Serializable]
    public class SceneAudioSource : SceneComponent
    {
        public bool Enabled = true;
        public string AudioClipId;
        public bool PlayOnAwake;
        public bool Loop;
        public bool Mute;
        public bool BypassEffects;
        public bool BypassListenerEffects;
        public bool BypassReverbZones;
        public float Volume = 1f;
        public float Pitch = 1f;
        public float StereoPan;
        public float SpatialBlend;
        public float ReverbZoneMix = 1f;
        public string RolloffMode = "Logarithmic";
        public float MinDistance = 1f;
        public float MaxDistance = 500f;
        public int Priority = 128;

        public SceneAudioSource() : base("audio_source") { }
    }
}