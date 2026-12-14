using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using LLMVRPrototype.Assets;
using LLMVRPrototype.SceneGeneration.SceneRepresentation;

namespace LLMVRPrototype.SceneGeneration.UnityIntegration
{
    /// <summary>
    /// Synchronizes a SceneState into a loaded Unity scene.
    ///
    /// Objects are instantiated from prefabs resolved through AssetCatalog.
    /// Existing participating objects are updated using their stable InstanceIds.
    /// Participating objects absent from SceneState are removed.
    ///
    /// GameObjects without UnitySceneObject are not managed by this writer.
    /// </summary>
    public class UnitySceneWriter
    {
        private readonly AssetCatalog assetCatalog;
        private readonly IReadOnlyList<ISceneComponentHandler> componentHandlers;

        private readonly Dictionary<string, ISceneComponentHandler> handlersByType =
            new Dictionary<string, ISceneComponentHandler>();

        private class PlannedObject
        {
            public SceneObject SceneObject;
            public PrefabAssetDefinition Definition;
        }

        public UnitySceneWriter(
            AssetCatalog assetCatalog,
            IReadOnlyList<ISceneComponentHandler> componentHandlers)
        {
            this.assetCatalog = assetCatalog ?? throw new ArgumentNullException(nameof(assetCatalog));

            this.componentHandlers = componentHandlers ?? throw new ArgumentNullException(nameof(componentHandlers));

            BuildHandlerIndex();
        }

        /// <summary>
        /// Synchronizes the supplied SceneState into the target Unity scene.
        ///
        /// The returned map contains all participating objects represented
        /// by the supplied SceneState.
        /// </summary>
        public UnitySceneObjectMap WriteScene(SceneState sceneState, Scene scene)
        {
            ValidateScene(sceneState, scene);

            Dictionary<string, PlannedObject> plannedObjects = BuildExecutionPlan(sceneState);

            Dictionary<string, UnitySceneObject> existingObjects = CollectExistingObjects(scene);

            ValidateExistingObjects(plannedObjects, existingObjects);

            // Instantiate objects that do not yet exist.
            Dictionary<string, GameObject> gameObjectsById = InstantiateMissingObjects(plannedObjects, existingObjects, scene);

            try
            {
                // Detach all participating objects first. This prevents
                // temporary hierarchy cycles when changing parent relationships.
                DetachAllObjects(gameObjectsById);

                // Reconstruct the desired hierarchy.
                ApplyHierarchy(plannedObjects, gameObjectsById);

                // Apply object state.
                ApplyObjectState(plannedObjects, gameObjectsById);

                // Remove objects no longer present in SceneState.
                RemoveObsoleteObjects(plannedObjects, existingObjects, gameObjectsById);

                return new UnitySceneObjectMap(gameObjectsById);
            }
            catch
            {
                // Newly instantiated objects are cleaned up if synchronization
                // fails. Changes already applied to existing objects are not
                // automatically rolled back.
                DestroyNewObjects(gameObjectsById, existingObjects);
                throw;
            }
        }

        /// <summary>
        /// Validates the target scene and basic SceneState requirements.
        /// </summary>
        private void ValidateScene(SceneState sceneState, Scene scene)
        {
            if (sceneState == null)
                throw new ArgumentNullException(nameof(sceneState));

            if (string.IsNullOrWhiteSpace(sceneState.SceneId))
                throw new InvalidOperationException("SceneState has no SceneId.");

            if (sceneState.Objects == null)
                throw new InvalidOperationException("SceneState.Objects cannot be null.");

            if (!scene.IsValid() || !scene.isLoaded)
                throw new ArgumentException("The target Unity scene is invalid or not loaded.", nameof(scene));
        }

        /// <summary>
        /// Builds and validates all prefab and component references before
        /// modifying the Unity scene.
        /// </summary>
        private Dictionary<string, PlannedObject> BuildExecutionPlan(SceneState sceneState)
        {
            Dictionary<string, PlannedObject> plannedObjects = new Dictionary<string, PlannedObject>();

            foreach (SceneObject sceneObject in sceneState.Objects)
            {
                if (sceneObject == null)
                    throw new InvalidOperationException("SceneState contains a null SceneObject.");

                if (string.IsNullOrWhiteSpace(sceneObject.InstanceId))
                    throw new InvalidOperationException("SceneState contains an object without an InstanceId.");

                if (!Guid.TryParse(sceneObject.InstanceId, out _))
                    throw new InvalidOperationException($"InstanceId '{sceneObject.InstanceId}' is not a valid GUID.");

                if (string.IsNullOrWhiteSpace(sceneObject.DefinitionId))
                    throw new InvalidOperationException($"SceneObject '{sceneObject.InstanceId}' has no DefinitionId.");

                if (plannedObjects.ContainsKey(sceneObject.InstanceId))
                    throw new InvalidOperationException($"Duplicate InstanceId '{sceneObject.InstanceId}' exists in SceneState.");

                if (!assetCatalog.TryGetById(sceneObject.DefinitionId, out AssetDefinition assetDefinition))
                {
                    throw new InvalidOperationException(
                        $"Asset definition '{sceneObject.DefinitionId}' " +
                        $"could not be found in AssetCatalog.");
                }

                if (!(assetDefinition is PrefabAssetDefinition prefabDefinition))
                {
                    throw new InvalidOperationException($"Asset definition '{sceneObject.DefinitionId}' cannot be instantiated as a prefab.");
                }

                if (prefabDefinition.Prefab == null)
                {
                    throw new InvalidOperationException($"PrefabAssetDefinition '{sceneObject.DefinitionId}' has no prefab assigned.");
                }

                ValidatePrefab(prefabDefinition, sceneObject.DefinitionId);
                ValidateComponents(sceneObject);

                plannedObjects.Add(
                    sceneObject.InstanceId,
                    new PlannedObject
                    {
                        SceneObject = sceneObject,
                        Definition = prefabDefinition
                    });
            }

            ValidateHierarchy(plannedObjects);

            return plannedObjects;
        }

        /// <summary>
        /// Ensures a prefab has exactly one UnitySceneObject marker on its root.
        /// </summary>
        private void ValidatePrefab(PrefabAssetDefinition definition, string definitionId)
        {
            GameObject prefab = definition.Prefab;

            UnitySceneObject rootMarker = prefab.GetComponent<UnitySceneObject>();

            UnitySceneObject[] markers = prefab.GetComponentsInChildren<UnitySceneObject>(true);

            if (rootMarker == null || markers.Length != 1)
            {
                throw new InvalidOperationException(
                    $"Prefab for definition '{definitionId}' must contain exactly " +
                    "one UnitySceneObject component, located on its root GameObject.");
            }
        }

        /// <summary>
        /// Validates component data and verifies that a handler exists
        /// for every component type in the SceneObject.
        ///
        /// The current component model supports one component per type per
        /// SceneObject. Multiple components of the same type require an
        /// extended component identity model.
        /// </summary>
        private void ValidateComponents(SceneObject sceneObject)
        {
            if (sceneObject.Components == null)
                throw new InvalidOperationException($"Components list is null for '{sceneObject.InstanceId}'.");

            HashSet<string> componentTypes = new HashSet<string>();

            foreach (SceneComponent component in sceneObject.Components)
            {
                if (component == null)
                    throw new InvalidOperationException($"SceneObject '{sceneObject.InstanceId}' contains a null component.");

                if (string.IsNullOrWhiteSpace(component.ComponentTypeId))
                    throw new InvalidOperationException($"SceneObject '{sceneObject.InstanceId}' contains a component without a ComponentTypeId.");

                if (!componentTypes.Add(component.ComponentTypeId))
                    throw new InvalidOperationException(
                        $"SceneObject '{sceneObject.InstanceId}' contains multiple " +
                        $"components with type ID '{component.ComponentTypeId}'. " +
                        "The current component model supports only one component per type.");

                if (!handlersByType.ContainsKey(component.ComponentTypeId))
                {
                    throw new InvalidOperationException(
                        $"No component handler is registered for component type " +
                        $"'{component.ComponentTypeId}'.");
                }
            }
        }

        /// <summary>
        /// Validates parent references and detects hierarchy cycles.
        /// </summary>
        private void ValidateHierarchy(Dictionary<string, PlannedObject> plannedObjects)
        {
            foreach (KeyValuePair<string, PlannedObject> entry in plannedObjects)
            {
                string instanceId = entry.Key;
                string parentId = entry.Value.SceneObject.ParentInstanceId;

                if (string.IsNullOrWhiteSpace(parentId))
                    continue;

                if (instanceId == parentId)
                    throw new InvalidOperationException($"SceneObject '{instanceId}' cannot be its own parent.");

                if (!plannedObjects.ContainsKey(parentId))
                {
                    throw new InvalidOperationException(
                        $"Parent InstanceId '{parentId}' referenced by '{instanceId}' " +
                        "does not exist in SceneState.");
                }
            }

            HashSet<string> visited = new HashSet<string>();
            HashSet<string> visiting = new HashSet<string>();

            foreach (string instanceId in plannedObjects.Keys)
                VisitHierarchy(instanceId, plannedObjects, visited, visiting);
        }

        private void VisitHierarchy(
            string instanceId,
            Dictionary<string, PlannedObject> plannedObjects,
            HashSet<string> visited,
            HashSet<string> visiting)
        {
            if (visited.Contains(instanceId))
                return;

            if (!visiting.Add(instanceId))
                throw new InvalidOperationException($"Hierarchy cycle detected involving InstanceId '{instanceId}'.");

            string parentId = plannedObjects[instanceId].SceneObject.ParentInstanceId;

            if (!string.IsNullOrWhiteSpace(parentId))
                VisitHierarchy(parentId, plannedObjects, visited, visiting);

            visiting.Remove(instanceId);
            visited.Add(instanceId);
        }

        /// <summary>
        /// Collects all participating objects from the target Unity scene.
        /// </summary>
        private Dictionary<string, UnitySceneObject> CollectExistingObjects(Scene scene)
        {
            Dictionary<string, UnitySceneObject> objectsById = new Dictionary<string, UnitySceneObject>();

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                UnitySceneObject[] markers = root.GetComponentsInChildren<UnitySceneObject>(true);

                foreach (UnitySceneObject marker in markers)
                {
                    if (marker == null)
                        continue;

                    if (!marker.HasInstanceId)
                    {
                        throw new InvalidOperationException($"Existing UnitySceneObject on '{marker.name}' has no InstanceId.");
                    }

                    if (!Guid.TryParse(marker.InstanceId, out _))
                    {
                        throw new InvalidOperationException($"Existing UnitySceneObject on '{marker.name}' has an invalid InstanceId.");
                    }

                    if (objectsById.ContainsKey(marker.InstanceId))
                    {
                        throw new InvalidOperationException($"Duplicate InstanceId '{marker.InstanceId}' exists in the Unity scene.");
                    }

                    objectsById.Add(marker.InstanceId, marker);
                }
            }

            return objectsById;
        }

        /// <summary>
        /// Verifies that existing objects have not changed their prefab identity.
        ///
        /// Replacing an object's prefab while retaining its InstanceId is
        /// deliberately not supported by this writer.
        /// </summary>
        private void ValidateExistingObjects(
            Dictionary<string, PlannedObject> plannedObjects,
            Dictionary<string, UnitySceneObject> existingObjects)
        {
            foreach (KeyValuePair<string, PlannedObject> entry in plannedObjects)
            {
                if (!existingObjects.TryGetValue(entry.Key, out UnitySceneObject existing))
                    continue;

                if (!existing.HasDefinitionId)
                {
                    throw new InvalidOperationException($"Existing object '{entry.Key}' has no DefinitionId.");
                }

                if (!string.Equals(
                        existing.DefinitionId,
                        entry.Value.SceneObject.DefinitionId,
                        StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"Existing object '{entry.Key}' has DefinitionId " +
                        $"'{existing.DefinitionId}', but SceneState specifies " +
                        $"'{entry.Value.SceneObject.DefinitionId}'. " +
                        "Changing an object's prefab identity is not supported.");
                }
            }
        }

        /// <summary>
        /// Instantiates prefabs for SceneObjects that do not already exist.
        /// </summary>
        private Dictionary<string, GameObject> InstantiateMissingObjects(
            Dictionary<string, PlannedObject> plannedObjects,
            Dictionary<string, UnitySceneObject> existingObjects,
            Scene scene)
        {
            Dictionary<string, GameObject> gameObjectsById = new Dictionary<string, GameObject>();

            try
            {
                foreach (KeyValuePair<string, PlannedObject> entry in plannedObjects)
                {
                    string instanceId = entry.Key;
                    GameObject gameObject;

                    if (existingObjects.TryGetValue(instanceId,´out UnitySceneObject existing))
                    {
                        gameObject = existing.gameObject;
                    }
                    else
                    {
                        GameObject prefab = entry.Value.Definition.Prefab;

                        gameObject = UnityEngine.Object.Instantiate(prefab);
                        gameObject.name = entry.Value.SceneObject.Name;

                        SceneManager.MoveGameObjectToScene(gameObject, scene);

                        UnitySceneObject marker = gameObject.GetComponent<UnitySceneObject>();

                        marker.RestoreIdentity(entry.Value.SceneObject.InstanceId, entry.Value.SceneObject.DefinitionId);
                    }

                    gameObjectsById.Add(instanceId, gameObject);
                }
            }
            catch
            {
                foreach (KeyValuePair<string, GameObject> entry in gameObjectsById)
                {
                    if (!existingObjects.ContainsKey(entry.Key))
                        DestroyGameObject(entry.Value);
                }

                throw;
            }

            return gameObjectsById;
        }

        /// <summary>
        /// Detaches all participating objects before rebuilding their hierarchy.
        /// </summary>
        private void DetachAllObjects(Dictionary<string, GameObject> gameObjectsById)
        {
            foreach (GameObject gameObject in gameObjectsById.Values)
                gameObject.transform.SetParent(null, false);
        }

        /// <summary>
        /// Reconstructs parent-child relationships from ParentInstanceId.
        /// </summary>
        private void ApplyHierarchy(
            Dictionary<string, PlannedObject> plannedObjects,
            Dictionary<string, GameObject> gameObjectsById)
        {
            foreach (KeyValuePair<string, PlannedObject> entry in plannedObjects)
            {
                string parentId = entry.Value.SceneObject.ParentInstanceId;

                if (string.IsNullOrWhiteSpace(parentId))
                    continue;

                Transform child = gameObjectsById[entry.Key].transform;
                Transform parent = gameObjectsById[parentId].transform;

                child.SetParent(parent, false);
            }
        }

        /// <summary>
        /// Applies names, local transforms, components, and active states.
        /// Active state is applied last so inactive objects can still be updated.
        /// </summary>
        private void ApplyObjectState(
            Dictionary<string, PlannedObject> plannedObjects,
            Dictionary<string, GameObject> gameObjectsById)
        {
            foreach (KeyValuePair<string, PlannedObject> entry in plannedObjects)
            {
                SceneObject sceneObject = entry.Value.SceneObject;
                GameObject gameObject = gameObjectsById[entry.Key];

                ApplyName(sceneObject, gameObject);
                ApplyTransform(sceneObject, gameObject.transform);
                ApplyComponents(sceneObject, gameObject);
            }

            foreach (KeyValuePair<string, PlannedObject> entry in plannedObjects)
            {
                gameObjectsById[entry.Key].SetActive(entry.Value.SceneObject.Active);
            }
        }

        private void ApplyName(SceneObject sceneObject, GameObject gameObject)
        {
            gameObject.name = sceneObject.Name;
        }

        private void ApplyTransform(SceneObject sceneObject, Transform transform)
        {
            if (sceneObject.Transform == null ||
                sceneObject.Transform.Position == null ||
                sceneObject.Transform.Rotation == null ||
                sceneObject.Transform.Scale == null)
            {
                throw new InvalidOperationException($"SceneObject '{sceneObject.InstanceId}' has incomplete transform data.");
            }

            transform.localPosition = new Vector3(
                sceneObject.Transform.Position.X,
                sceneObject.Transform.Position.Y,
                sceneObject.Transform.Position.Z);

            transform.localRotation = new Quaternion(
                sceneObject.Transform.Rotation.X,
                sceneObject.Transform.Rotation.Y,
                sceneObject.Transform.Rotation.Z,
                sceneObject.Transform.Rotation.W);

            transform.localScale = new Vector3(
                sceneObject.Transform.Scale.X,
                sceneObject.Transform.Scale.Y,
                sceneObject.Transform.Scale.Z);
        }

        private void ApplyComponents(SceneObject sceneObject, GameObject gameObject)
        {
            foreach (SceneComponent component in sceneObject.Components)
            {
                ISceneComponentHandler handler = handlersByType[component.ComponentTypeId];

                try
                {
                    handler.Write(sceneObject, gameObject);
                }
                catch (Exception exception)
                {
                    throw new InvalidOperationException(
                        $"Failed to write component '{component.ComponentTypeId}' " +
                        $"to GameObject '{gameObject.name}' " +
                        $"(InstanceId: {sceneObject.InstanceId}).",
                        exception);
                }
            }
        }

        /// <summary>
        /// Removes participating Unity objects that are absent from SceneState.
        ///
        /// Unmarked direct children of obsolete objects are detached to the
        /// scene root first, preserving their world transforms.
        /// </summary>
        private void RemoveObsoleteObjects(
            Dictionary<string, PlannedObject> plannedObjects,
            Dictionary<string, UnitySceneObject> existingObjects,
            Dictionary<string, GameObject> gameObjectsById)
        {
            foreach (KeyValuePair<string, UnitySceneObject> entry in existingObjects)
            {
                if (plannedObjects.ContainsKey(entry.Key))
                    continue;

                UnitySceneObject obsoleteMarker = entry.Value;

                if (obsoleteMarker == null)
                    continue;

                Transform obsoleteTransform = obsoleteMarker.transform;

                List<Transform> childrenToPreserve = new List<Transform>();

                for (int i = 0; i < obsoleteTransform.childCount; i++)
                {
                    Transform child = obsoleteTransform.GetChild(i);

                    if (child.GetComponent<UnitySceneObject>() == null)
                        childrenToPreserve.Add(child);
                }

                foreach (Transform child in childrenToPreserve)
                    child.SetParent(null, true);

                DestroyGameObject(obsoleteMarker.gameObject);
            }
        }

        /// <summary>
        /// Builds an index of registered component handlers.
        /// </summary>
        private void BuildHandlerIndex()
        {
            // TODO make it possible to register multiple handlers for the same component type, and have them run in order.
            foreach (ISceneComponentHandler handler in componentHandlers)
            {
                if (handler == null)
                    continue;

                if (string.IsNullOrWhiteSpace(handler.ComponentTypeId))
                {
                    throw new ArgumentException("A component handler has an empty ComponentTypeId.");
                }

                if (handlersByType.ContainsKey(handler.ComponentTypeId))
                {
                    throw new ArgumentException(
                        $"Multiple handlers are registered for component type " +
                        $"'{handler.ComponentTypeId}'.");
                }

                handlersByType.Add(handler.ComponentTypeId, handler);
            }
        }

        /// <summary>
        /// Destroys newly instantiated objects if synchronization fails.
        /// Existing objects are deliberately not destroyed here.
        /// </summary>
        private void DestroyNewObjects(
            Dictionary<string, GameObject> gameObjectsById,
            Dictionary<string, UnitySceneObject> existingObjects)
        {
            foreach (KeyValuePair<string, GameObject> entry in gameObjectsById)
            {
                if (!existingObjects.ContainsKey(entry.Key))
                    DestroyGameObject(entry.Value);
            }
        }

        /// <summary>
        /// Uses the appropriate destruction method for the current Unity mode.
        /// </summary>
        private void DestroyGameObject(GameObject gameObject)
        {
            if (gameObject == null)
                return;

            if (Application.isPlaying)
                UnityEngine.Object.Destroy(gameObject);
            else
                UnityEngine.Object.DestroyImmediate(gameObject);
        }
    }
}