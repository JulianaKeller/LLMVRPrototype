using System;
using LLMVRPrototype.SceneGeneration.ScenePersistence;
using LLMVRPrototype.SceneGeneration.SceneRepresentation;
using LLMVRPrototype.SceneGeneration.UnityIntegration;
using UnityEngine.SceneManagement;

namespace LLMVRPrototype.SceneGeneration.SceneSynchronization
{
    /// <summary>
    /// This class provides the higher-level interface between the reader, writer, and repository.
    /// </summary>
    public class SceneSynchronizer
    {
        private readonly UnitySceneReader sceneReader;
        private readonly UnitySceneWriter sceneWriter;

        public SceneSynchronizer(UnitySceneReader sceneReader, UnitySceneWriter sceneWriter)
        {
            this.sceneReader = sceneReader ?? throw new ArgumentNullException(nameof(sceneReader));
            this.sceneWriter = sceneWriter ?? throw new ArgumentNullException(nameof(sceneWriter));
        }

        /// <summary>
        /// Reads a Unity scene into a new SceneState.
        /// </summary>
        public SceneState ReadScene(Scene scene, string sceneId)
        {
            return sceneReader.ReadScene(scene, sceneId);
        }

        /// <summary>
        /// Applies a complete SceneState to a Unity scene.
        /// </summary>
        public UnitySceneObjectMap ApplySceneState(SceneState sceneState, Scene scene)
        {
            return sceneWriter.WriteScene(sceneState, scene);
        }
    }
}