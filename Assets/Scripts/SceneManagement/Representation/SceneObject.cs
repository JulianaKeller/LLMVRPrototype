using System;
using System.Collections.Generic;

namespace LLMVRPrototype.SceneGeneration.SceneRepresentation
{
    /// <summary>
    /// Represents an individual object in the scene state.
    /// </summary>
    [Serializable]
    public class SceneObject
    {
        public string InstanceId; // is generated automatically when creating a new object
        public string DefinitionId;
        public string Name;
        public string ParentInstanceId;
        public SceneTransform Transform = new SceneTransform();
        public List<SceneComponent> Components = new List<SceneComponent>();
        public bool Active = true;

        public SceneObject()
        {
            InstanceId = Guid.NewGuid().ToString();
        }

        public SceneObject(string definitionId, string name)
        {
            // When reconstructing an existing object, its serialized InstanceId must be restored rather than generating a new one.
            InstanceId = Guid.NewGuid().ToString();
            DefinitionId = definitionId;
            Name = name;
        }
    }
}