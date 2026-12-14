using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using LLMVRPrototype.SceneGeneration.SceneRepresentation;

namespace LLMVRPrototype.SceneGeneration.UnityIntegration
{
    /// <summary>
    /// Reads participating GameObjects from a Unity scene and converts
    /// them into an independent SceneState representation.
    /// </summary>
    public class UnitySceneReader
    {
        private readonly IReadOnlyList<ISceneComponentHandler> componentHandlers;

        public UnitySceneReader(IReadOnlyList<ISceneComponentHandler> componentHandlers)
        {
            this.componentHandlers = componentHandlers ?? throw new ArgumentNullException(nameof(componentHandlers));
        }

        /// <summary>
        /// Reads participating objects from a Unity scene into a SceneState.
        ///
        /// The SceneId must be supplied by the caller so that the reader remains
        /// independent of UnityEditor and scene identity persistence.
        /// </summary>
        public SceneState ReadScene(Scene scene, string sceneId)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                throw new ArgumentException("The supplied Unity scene is invalid or not loaded.", nameof(scene));

            if (string.IsNullOrWhiteSpace(sceneId))
                throw new ArgumentException("SceneId cannot be null or empty.", nameof(sceneId));

            List<UnitySceneObject> sceneObjects = CollectSceneObjects(scene);

            EnsureInstanceIds(sceneObjects);
            ValidateUniqueInstanceIds(sceneObjects);
            ValidateDefinitionIds(sceneObjects);
            ValidateHierarchy(sceneObjects);

            SceneState sceneState = new SceneState(sceneId);

            foreach (UnitySceneObject unitySceneObject in sceneObjects)
            {
                SceneObject sceneObject = ReadSceneObject(unitySceneObject);
                sceneState.Objects.Add(sceneObject);
            }

            return sceneState;
        }

        /// <summary>
        /// Collects all UnitySceneObject components from the supplied scene.
        /// Traverses the complete hierarchy, including inactive GameObjects.
        /// </summary>
        private List<UnitySceneObject> CollectSceneObjects(Scene scene)
        {
            List<UnitySceneObject> sceneObjects = new List<UnitySceneObject>();

            GameObject[] rootObjects = scene.GetRootGameObjects();

            foreach (GameObject rootObject in rootObjects)
                CollectSceneObjectsRecursive(rootObject.transform, sceneObjects);

            return sceneObjects;
        }

        /// <summary>
        /// Recursively searches a Transform hierarchy for UnitySceneObject components.
        /// </summary>
        private void CollectSceneObjectsRecursive(
            Transform current,
            List<UnitySceneObject> sceneObjects)
        {
            UnitySceneObject sceneObject = current.GetComponent<UnitySceneObject>();

            if (sceneObject != null)
                sceneObjects.Add(sceneObject);

            for (int i = 0; i < current.childCount; i++)
                CollectSceneObjectsRecursive(current.GetChild(i), sceneObjects);
        }

        /// <summary>
        /// Ensures every participating GameObject has an instance ID.
        /// Existing IDs are preserved.
        /// </summary>
        private void EnsureInstanceIds(List<UnitySceneObject> sceneObjects)
        {
            foreach (UnitySceneObject sceneObject in sceneObjects)
                sceneObject.EnsureInstanceId();
        }

        /// <summary>
        /// Detects duplicate instance IDs and prevents ambiguous scene representations.
        /// </summary>
        private void ValidateUniqueInstanceIds(List<UnitySceneObject> sceneObjects)
        {
            Dictionary<string, List<UnitySceneObject>> duplicates =
                UnitySceneObject.FindDuplicateInstanceIds(sceneObjects);

            if (duplicates.Count == 0)
                return;

            List<string> errors = new List<string>();

            foreach (KeyValuePair<string, List<UnitySceneObject>> duplicate in duplicates)
            {
                errors.Add($"Duplicate InstanceId '{duplicate.Key}' found on:");

                foreach (UnitySceneObject sceneObject in duplicate.Value)
                    errors.Add($" - {GetHierarchyPath(sceneObject.transform)}");
            }

            throw new InvalidOperationException("Cannot read Unity scene because duplicate instance IDs were detected:\n" + string.Join("\n", errors));
        }

        /// <summary>
        /// Ensures every participating object has a DefinitionId.
        /// A DefinitionId is required to reconstruct the object from its prefab.
        /// </summary>
        private void ValidateDefinitionIds(List<UnitySceneObject> sceneObjects)
        {
            List<string> errors = new List<string>();

            foreach (UnitySceneObject sceneObject in sceneObjects)
            {
                if (!sceneObject.HasDefinitionId)
                    errors.Add(GetHierarchyPath(sceneObject.transform));
            }

            if (errors.Count > 0)
            {
                throw new InvalidOperationException(
                    "Cannot read Unity scene because the following objects have no DefinitionId:\n" +
                    string.Join("\n", errors));
            }
        }

        /// <summary>
        /// Ensures represented objects have a valid hierarchy.
        /// A represented object must either be a root or have another
        /// represented object as its direct parent.
        /// </summary>
        private void ValidateHierarchy(List<UnitySceneObject> sceneObjects)
        {
            HashSet<Transform> representedTransforms = new HashSet<Transform>();

            foreach (UnitySceneObject sceneObject in sceneObjects)
                representedTransforms.Add(sceneObject.transform);

            foreach (UnitySceneObject sceneObject in sceneObjects)
            {
                Transform parent = sceneObject.transform.parent;

                if (parent == null)
                    continue;

                if (!representedTransforms.Contains(parent))
                {
                    throw new InvalidOperationException(
                        $"Cannot read '{GetHierarchyPath(sceneObject.transform)}'. " +
                        "Its direct parent does not contain UnitySceneObject. " +
                        "Represented objects must have either a represented direct parent or be root objects.");
                }
            }
        }

        /// <summary>
        /// Converts one UnitySceneObject into its independent SceneObject representation.
        /// </summary>
        private SceneObject ReadSceneObject(UnitySceneObject unitySceneObject)
        {
            GameObject gameObject = unitySceneObject.gameObject;

            SceneObject sceneObject = new SceneObject
            {
                InstanceId = unitySceneObject.InstanceId,
                DefinitionId = unitySceneObject.DefinitionId,
                Name = gameObject.name,
                ParentInstanceId = GetParentInstanceId(unitySceneObject),
                Active = gameObject.activeSelf,
                Transform = ReadTransform(gameObject.transform)
            };

            ReadComponents(gameObject, sceneObject);

            return sceneObject;
        }

        /// <summary>
        /// Reads the local transform of a Unity Transform.
        /// </summary>
        private SceneTransform ReadTransform(Transform transform)
        {
            return new SceneTransform
            {
                Position = new Vector3Data(
                    transform.localPosition.x,
                    transform.localPosition.y,
                    transform.localPosition.z),

                Rotation = new QuaternionData(
                    transform.localRotation.x,
                    transform.localRotation.y,
                    transform.localRotation.z,
                    transform.localRotation.w),

                Scale = new Vector3Data(
                    transform.localScale.x,
                    transform.localScale.y,
                    transform.localScale.z)
            };
        }

        /// <summary>
        /// Returns the instance ID of the represented direct parent.
        /// Returns null if the object has no parent.
        /// </summary>
        private string GetParentInstanceId(UnitySceneObject unitySceneObject)
        {
            Transform parent = unitySceneObject.transform.parent;

            if (parent == null)
                return null;

            UnitySceneObject parentSceneObject = parent.GetComponent<UnitySceneObject>();

            return parentSceneObject.InstanceId;
        }

        /// <summary>
        /// Invokes all applicable component handlers.
        /// Multiple handlers can contribute component data to one SceneObject.
        /// </summary>
        private void ReadComponents(GameObject gameObject, SceneObject sceneObject)
        {
            foreach (ISceneComponentHandler handler in componentHandlers)
            {
                if (handler == null)
                    continue;

                if (handler.CanRead(gameObject))
                    handler.Read(gameObject, sceneObject);
            }
        }

        /// <summary>
        /// Creates a readable hierarchy path for diagnostic messages.
        /// </summary>
        private string GetHierarchyPath(Transform transform)
        {
            List<string> names = new List<string>();

            while (transform != null)
            {
                names.Insert(0, transform.name);
                transform = transform.parent;
            }

            return string.Join("/", names);
        }
    }
}