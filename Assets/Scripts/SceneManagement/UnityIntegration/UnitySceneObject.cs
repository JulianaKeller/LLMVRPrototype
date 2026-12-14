using System;
using System.Collections.Generic;
using UnityEngine;

namespace LLMVRPrototype.SceneGeneration.UnityIntegration
{
    /// <summary>
    /// Stores the information required to identify a GameObject and associate it with an asset definition, but it does not read or write transforms or other component data.
    /// Every prefab intended for scene generation must contain exactly one UnitySceneObject component.
    /// </summary>
    [DisallowMultipleComponent]
    public class UnitySceneObject : MonoBehaviour
    {
        [SerializeField] private string instanceId;
        [SerializeField] private string definitionId;

        public string InstanceId => instanceId;
        public string DefinitionId => definitionId;

        public bool HasInstanceId => !string.IsNullOrWhiteSpace(instanceId);
        public bool HasDefinitionId => !string.IsNullOrWhiteSpace(definitionId);

        /// <summary>
        /// Generates a new GUID if this object does not already have an instance ID.
        /// Returns the existing or newly generated ID.
        /// </summary>
        public string EnsureInstanceId()
        {
            // ID generation should be explicitly triggered by the reader or object creation system

            if (!HasInstanceId)
                instanceId = Guid.NewGuid().ToString("N");

            return instanceId;
        }

        /// <summary>
        /// Assigns the asset definition ID associated with this object.
        /// </summary>
        public void AssignDefinitionId(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("Definition ID cannot be null or empty.", nameof(id));

            definitionId = id;
        }

        /// <summary>
        /// Restores an existing identity during scene reconstruction.
        /// Does not generate a new ID.
        /// </summary>
        public void RestoreIdentity(string restoredInstanceId, string restoredDefinitionId)
        {
            if (string.IsNullOrWhiteSpace(restoredInstanceId))
                throw new ArgumentException("Instance ID cannot be null or empty.", nameof(restoredInstanceId));

            if (!Guid.TryParse(restoredInstanceId, out Guid parsedId))
                throw new ArgumentException("Instance ID must be a valid GUID.", nameof(restoredInstanceId));

            instanceId = parsedId.ToString("N");
            definitionId = restoredDefinitionId;
        }

        /// <summary>
        /// Clears the current identity.
        /// </summary>
        public void ClearIdentity()
        {
            instanceId = null;
            definitionId = null;
        }

        /// <summary>
        /// Finds duplicate instance IDs among the supplied scene objects.
        /// Returns a dictionary where each key is a duplicated ID and its value
        /// contains all objects sharing that ID.
        /// </summary>
        public static Dictionary<string, List<UnitySceneObject>> FindDuplicateInstanceIds(
            IEnumerable<UnitySceneObject> sceneObjects)
        {
            Dictionary<string, List<UnitySceneObject>> objectsById = new Dictionary<string, List<UnitySceneObject>>();

            Dictionary<string, List<UnitySceneObject>> duplicates = new Dictionary<string, List<UnitySceneObject>>();

            if (sceneObjects == null)
                return duplicates;

            foreach (UnitySceneObject sceneObject in sceneObjects)
            {
                if (sceneObject == null || !sceneObject.HasInstanceId)
                    continue;

                string id = sceneObject.InstanceId;

                if (!objectsById.TryGetValue(id, out List<UnitySceneObject> objects))
                {
                    objects = new List<UnitySceneObject>();
                    objectsById.Add(id, objects);
                }

                objects.Add(sceneObject);
            }

            foreach (KeyValuePair<string, List<UnitySceneObject>> entry in objectsById)
            {
                if (entry.Value.Count > 1)
                    duplicates.Add(entry.Key, entry.Value);
            }

            return duplicates;
        }
    }
}