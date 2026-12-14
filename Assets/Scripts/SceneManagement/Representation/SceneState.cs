using System;
using System.Collections.Generic;

namespace LLMVRPrototype.SceneGeneration.SceneRepresentation
{
    /// <summary>
    /// Represents the complete state of a generated scene.
    /// </summary>
    [Serializable]
    public class SceneState
    {
        public string SceneId;
        public int SchemaVersion = 1; // identifies the structure of the serialized data. No migration system is planned
        public int Revision; // can later be used to detect outdated LLM requests
        public List<SceneObject> Objects = new List<SceneObject>();

        public SceneState()
        {
            SceneId = Guid.NewGuid().ToString();
        }

        public SceneState(string sceneId)
        {
            SceneId = sceneId;
        }
    }
}