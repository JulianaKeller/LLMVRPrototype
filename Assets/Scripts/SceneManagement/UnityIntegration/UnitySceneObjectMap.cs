using System;
using System.Collections.Generic;
using UnityEngine;

namespace LLMVRPrototype.SceneGeneration.UnityIntegration
{
    /// <summary>
    /// Provides a mapping between stable scene instance IDs and Unity GameObjects.
    ///
    /// This mapping is rebuilt during synchronization and should not be treated
    /// as persistent data. InstanceId is the persistent identity.
    /// </summary>
    public sealed class UnitySceneObjectMap
    {
        private readonly Dictionary<string, GameObject> objectsById;

        public IReadOnlyDictionary<string, GameObject> Objects => objectsById;

        internal UnitySceneObjectMap(Dictionary<string, GameObject> objectsById)
        {
            this.objectsById = objectsById ?? throw new ArgumentNullException(nameof(objectsById));
        }

        /// <summary>
        /// Attempts to resolve an InstanceId to a GameObject.
        /// </summary>
        public bool TryGetGameObject(string instanceId, out GameObject gameObject)
        {
            gameObject = null;

            if (string.IsNullOrWhiteSpace(instanceId))
                return false;

            return objectsById.TryGetValue(instanceId, out gameObject) && gameObject != null;
        }

        /// <summary>
        /// Resolves an InstanceId or throws if it cannot be found.
        /// </summary>
        public GameObject GetRequiredGameObject(string instanceId)
        {
            if (!TryGetGameObject(instanceId, out GameObject gameObject))
            {
                throw new KeyNotFoundException($"No GameObject exists for InstanceId '{instanceId}'.");
            }

            return gameObject;
        }

        /// <summary>
        /// Checks whether an InstanceId exists in this mapping.
        /// </summary>
        public bool Contains(string instanceId)
        {
            return !string.IsNullOrWhiteSpace(instanceId) && objectsById.ContainsKey(instanceId);
        }
    }
}