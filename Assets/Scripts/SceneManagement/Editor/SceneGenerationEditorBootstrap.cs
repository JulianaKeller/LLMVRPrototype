using LLMVRPrototype.Assets;
using LLMVRPrototype.SceneGeneration.ScenePersistence;
using LLMVRPrototype.SceneGeneration.SceneSynchronization;
using LLMVRPrototype.SceneGeneration.UnityIntegration;
using LLMVRPrototype.SceneGeneration.UnityIntegration.ComponentHandlers;
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype.SceneGeneration.Editor
{
    /// <summary>
    /// Initializes the scene generation services inside the Unity Editor.
    /// </summary>
    [InitializeOnLoad]
    public static class SceneGenerationEditorBootstrap
    {
        public static SceneStateRepository Repository { get; private set; }
        public static SceneSynchronizer Synchronizer { get; private set; }
        public static IReadOnlyList<ISceneComponentHandler> ComponentHandlers { get; private set; }

        static SceneGenerationEditorBootstrap()
        {
            EditorApplication.delayCall += Initialize;
        }

        private static void Initialize()
        {
            try
            {
                AssetCatalog assetCatalog = AssetDatabaseAccessor.AssetCatalog;

                if (assetCatalog == null)
                    throw new InvalidOperationException("AssetDatabaseAccessor.AssetCatalog is null.");

                // TODO: Add additional component handlers here:
                List<ISceneComponentHandler> handlers = new List<ISceneComponentHandler>
                {
                    new RendererSceneComponentHandler(assetCatalog),
                    new LightSceneComponentHandler(),
                    new AudioSourceSceneComponentHandler(assetCatalog),
                    new ParticleSystemSceneComponentHandler(),
                };

                ComponentHandlers = handlers;

                UnitySceneReader reader = new UnitySceneReader(ComponentHandlers);
                UnitySceneWriter writer = new UnitySceneWriter(assetCatalog, ComponentHandlers);

                Synchronizer = new SceneSynchronizer(reader, writer);
                Repository = new SceneStateRepository();

                PlayModeSceneTransfer.Configure(Repository, Synchronizer);

                Debug.Log("Scene Generation services initialized.");
            }
            catch (Exception exception)
            {
                Debug.LogError("Failed to initialize Scene Generation services.");
                Debug.LogException(exception);
            }
        }

        public static void Reinitialize()
        {
            Initialize();
        }
    }
}