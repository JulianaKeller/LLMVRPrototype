using System;
using System.Collections.Generic;
using LLMVRPrototype.Assets;
using LLMVRPrototype.SceneGeneration.SceneRepresentation;
using UnityEngine;

namespace LLMVRPrototype.SceneGeneration.UnityIntegration.ComponentHandlers
{
    public class AudioSourceSceneComponentHandler : ISceneComponentHandler
    {
        private readonly Dictionary<AudioClip, string> clipIdsByReference = new Dictionary<AudioClip, string>();
        private readonly Dictionary<string, AudioClip> clipsById = new Dictionary<string, AudioClip>();

        public string ComponentTypeId => "audio_source";

        // TODO do not go through audio clip asset definition, do not require existing audio clip asset def

        public AudioSourceSceneComponentHandler(AssetCatalog assetCatalog)
        {
            if (assetCatalog == null)
                throw new ArgumentNullException(nameof(assetCatalog));

            foreach (AssetDefinition definition in assetCatalog.Assets)
            {
                if (!(definition is AudioAssetDefinition audioDefinition) || audioDefinition.AudioClip == null)
                    continue;

                if (clipsById.ContainsKey(audioDefinition.AssetId))
                    throw new InvalidOperationException($"Duplicate audio asset ID '{audioDefinition.AssetId}'.");

                if (clipIdsByReference.ContainsKey(audioDefinition.AudioClip))
                    throw new InvalidOperationException($"Audio clip '{audioDefinition.AudioClip.name}' is referenced by multiple asset definitions.");

                clipsById.Add(audioDefinition.AssetId, audioDefinition.AudioClip);
                clipIdsByReference.Add(audioDefinition.AudioClip, audioDefinition.AssetId);
            }
        }

        public bool CanRead(GameObject gameObject)
        {
            return gameObject.GetComponent<AudioSource>() != null;
        }

        public void Read(GameObject gameObject, SceneObject sceneObject)
        {
            AudioSource source = GetSingleAudioSource(gameObject);
            string clipId = null;

            if (source.clip != null && !clipIdsByReference.TryGetValue(source.clip, out clipId))
                throw new InvalidOperationException($"Audio clip '{source.clip.name}' is not registered in the asset catalog.");

            sceneObject.Components.Add(new SceneAudioSource
            {
                Enabled = source.enabled,
                AudioClipId = clipId,
                PlayOnAwake = source.playOnAwake,
                Loop = source.loop,
                Mute = source.mute,
                BypassEffects = source.bypassEffects,
                BypassListenerEffects = source.bypassListenerEffects,
                BypassReverbZones = source.bypassReverbZones,
                Volume = source.volume,
                Pitch = source.pitch,
                StereoPan = source.panStereo,
                SpatialBlend = source.spatialBlend,
                ReverbZoneMix = source.reverbZoneMix,
                RolloffMode = source.rolloffMode.ToString(),
                MinDistance = source.minDistance,
                MaxDistance = source.maxDistance,
                Priority = source.priority
            });
        }

        public void Write(SceneObject sceneObject, GameObject gameObject)
        {
            SceneAudioSource data = GetSceneAudioSource(sceneObject);
            AudioSource source = GetSingleAudioSource(gameObject);

            AudioClip clip = null;

            if (!string.IsNullOrWhiteSpace(data.AudioClipId))
            {
                if (!clipsById.TryGetValue(data.AudioClipId, out clip))
                    throw new InvalidOperationException($"Audio asset '{data.AudioClipId}' could not be resolved.");
            }

            if (!Enum.TryParse(data.RolloffMode, out AudioRolloffMode rolloffMode))
                throw new InvalidOperationException($"Invalid audio rolloff mode '{data.RolloffMode}'.");

            source.clip = clip;
            source.playOnAwake = data.PlayOnAwake;
            source.loop = data.Loop;
            source.mute = data.Mute;
            source.bypassEffects = data.BypassEffects;
            source.bypassListenerEffects = data.BypassListenerEffects;
            source.bypassReverbZones = data.BypassReverbZones;
            source.volume = data.Volume;
            source.pitch = data.Pitch;
            source.panStereo = data.StereoPan;
            source.spatialBlend = data.SpatialBlend;
            source.reverbZoneMix = data.ReverbZoneMix;
            source.rolloffMode = rolloffMode;
            source.minDistance = data.MinDistance;
            source.maxDistance = data.MaxDistance;
            source.priority = data.Priority;
            source.enabled = data.Enabled;
        }

        private static AudioSource GetSingleAudioSource(GameObject gameObject)
        {
            AudioSource[] sources = gameObject.GetComponents<AudioSource>();

            if (sources.Length != 1)
                throw new InvalidOperationException($"GameObject '{gameObject.name}' must contain exactly one AudioSource component. Found {sources.Length}.");

            return sources[0];
        }

        private static SceneAudioSource GetSceneAudioSource(SceneObject sceneObject)
        {
            if (sceneObject.Components == null)
                throw new InvalidOperationException("SceneObject.Components cannot be null.");

            SceneAudioSource data = null;

            foreach (SceneComponent component in sceneObject.Components)
            {
                if (component is SceneAudioSource audioSource)
                {
                    if (data != null)
                        throw new InvalidOperationException("SceneObject contains multiple SceneAudioSource components.");

                    data = audioSource;
                }
            }

            return data ?? throw new InvalidOperationException("SceneObject does not contain a SceneAudioSource component.");
        }
    }
}