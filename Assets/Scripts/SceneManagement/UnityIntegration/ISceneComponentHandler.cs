using UnityEngine;
using LLMVRPrototype.SceneGeneration.SceneRepresentation;

namespace LLMVRPrototype.SceneGeneration.UnityIntegration
{
    /// <summary>
    /// Defines how a specific Unity component is translated into
    /// its corresponding scene representation component.
    /// Each handler should be responsible for its own component type. 
    /// For example, RendererHandler reads renderer properties and adds 
    /// a SceneRenderer to the SceneObject.
    /// </summary>
    public interface ISceneComponentHandler
    {
        /// <summary>
        /// identifier of the component representation this handler produces.
        /// </summary>
        string ComponentTypeId { get; }

        /// <summary>
        /// Determines whether the handler can read the supplied GameObject.
        /// </summary>
        bool CanRead(GameObject gameObject);

        /// <summary>
        /// Reads the relevant Unity component data and adds its representation
        /// to the supplied SceneObject.
        /// </summary>
        void Read(GameObject gameObject, SceneObject sceneObject);

        /// <summary>
        /// Applies representation data to the corresponding Unity component.
        /// </summary>
        void Write(SceneObject sceneObject, GameObject gameObject);
    }
}