using System;

namespace LLMVRPrototype.SceneGeneration.SceneRepresentation
{
    /// <summary>
    /// Base class for all component representations.
    /// </summary>
    [Serializable]
    public abstract class SceneComponent
    {
        public string ComponentTypeId; // The type identifier allows the serializer and component handlers to identify the appropriate component type

        protected SceneComponent(string componentTypeId)
        {
            ComponentTypeId = componentTypeId;
        }
    }
}