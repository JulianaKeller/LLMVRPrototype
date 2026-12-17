using System;
using LLMVRPrototype.SceneGeneration.SceneRepresentation;
using UnityEngine;

namespace LLMVRPrototype.SceneGeneration.UnityIntegration.ComponentHandlers
{
    public class ParticleSystemSceneComponentHandler : ISceneComponentHandler
    {
        public string ComponentTypeId => "particle_system";

        public bool CanRead(GameObject gameObject)
        {
            return gameObject.GetComponent<ParticleSystem>() != null;
        }

        public void Read(GameObject gameObject, SceneObject sceneObject)
        {
            ParticleSystem particleSystem = GetSingleParticleSystem(gameObject);
            ParticleSystem.MainModule main = particleSystem.main;
            ParticleSystem.EmissionModule emission = particleSystem.emission;

            bool isEnabled = particleSystem.emission.enabled;

            sceneObject.Components.Add(new SceneParticleSystem
            {
                Enabled = isEnabled,
                PlayOnAwake = main.playOnAwake,
                Loop = main.loop,
                Duration = main.duration,
                SimulationSpeed = main.simulationSpeed,
                StartLifetime = main.startLifetime.constant,
                StartSpeed = main.startSpeed.constant,
                StartSize = main.startSize.constant,
                StartColor = new SceneColor(
                    main.startColor.color.r,
                    main.startColor.color.g,
                    main.startColor.color.b,
                    main.startColor.color.a),
                MaxParticles = main.maxParticles,
                EmissionEnabled = emission.enabled,
                EmissionRate = emission.rateOverTime.constant
            });
        }

        public void Write(SceneObject sceneObject, GameObject gameObject)
        {
            SceneParticleSystem data = GetSceneParticleSystem(sceneObject);
            ParticleSystem particleSystem = GetSingleParticleSystem(gameObject);

            ParticleSystem.MainModule main = particleSystem.main;
            ParticleSystem.EmissionModule emission = particleSystem.emission;
            emission.enabled = data.EmissionEnabled;

            if (data.StartColor == null)
                throw new InvalidOperationException("SceneParticleSystem.StartColor cannot be null.");

            main.playOnAwake = data.PlayOnAwake;
            main.loop = data.Loop;
            main.duration = data.Duration;
            main.simulationSpeed = data.SimulationSpeed;
            main.startLifetime = data.StartLifetime;
            main.startSpeed = data.StartSpeed;
            main.startSize = data.StartSize;
            main.startColor = new Color(
                data.StartColor.R,
                data.StartColor.G,
                data.StartColor.B,
                data.StartColor.A);
            main.maxParticles = data.MaxParticles;

            emission.enabled = data.EmissionEnabled;
            emission.rateOverTime = data.EmissionRate;
        }

        private static ParticleSystem GetSingleParticleSystem(GameObject gameObject)
        {
            ParticleSystem[] systems = gameObject.GetComponents<ParticleSystem>();

            if (systems.Length != 1)
                throw new InvalidOperationException($"GameObject '{gameObject.name}' must contain exactly one ParticleSystem component. Found {systems.Length}.");

            return systems[0];
        }

        private static SceneParticleSystem GetSceneParticleSystem(SceneObject sceneObject)
        {
            if (sceneObject.Components == null)
                throw new InvalidOperationException("SceneObject.Components cannot be null.");

            SceneParticleSystem data = null;

            foreach (SceneComponent component in sceneObject.Components)
            {
                if (component is SceneParticleSystem particleSystem)
                {
                    if (data != null)
                        throw new InvalidOperationException("SceneObject contains multiple SceneParticleSystem components.");

                    data = particleSystem;
                }
            }

            return data ?? throw new InvalidOperationException("SceneObject does not contain a SceneParticleSystem component.");
        }
    }
}