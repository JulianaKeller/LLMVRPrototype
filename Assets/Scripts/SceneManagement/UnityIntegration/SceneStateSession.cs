using System;
using LLMVRPrototype.SceneGeneration.SceneRepresentation;

namespace LLMVRPrototype.SceneGeneration.UnityIntegration
{
    /// <summary>
    /// Holds the currently active SceneState during Play Mode.
    /// Runtime systems can access and modify the current representation.
    /// The operation execution system can access it.
    /// </summary>
    public static class SceneStateSession
    {
        public static SceneState CurrentState { get; private set; }

        public static bool HasActiveState => CurrentState != null;

        public static void Initialize(SceneState sceneState)
        {
            if (sceneState == null)
                throw new ArgumentNullException(nameof(sceneState));

            CurrentState = sceneState;
        }

        public static void Clear()
        {
            CurrentState = null;
        }
    }
}