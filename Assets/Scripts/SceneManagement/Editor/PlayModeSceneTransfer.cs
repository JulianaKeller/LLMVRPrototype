using LLMVRPrototype.SceneGeneration.ScenePersistence;
using LLMVRPrototype.SceneGeneration.SceneRepresentation;
using LLMVRPrototype.SceneGeneration.SceneSynchronization;
using LLMVRPrototype.SceneGeneration.UnityIntegration;
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LLMVRPrototype.SceneGeneration.Editor
{
    /// <summary>
    /// Coordinates SceneState transfer between Edit Mode and Play Mode.
    /// Editor-only class.
    /// It handles:
    /// ExitingEditMode Read the Edit Mode scene and save its initial state
    /// EnteredPlayMode Load the initial state into the runtime session
    /// ExitingPlayMode Save the final state as pending JSON
    /// EnteredEditMode Apply pending state to the restored Edit Mode scene
    /// </summary>
    [InitializeOnLoad]
    public static class PlayModeSceneTransfer
    {
        private static SceneStateRepository repository;
        private static SceneSynchronizer synchronizer;

        private static string activeSceneId;

        static PlayModeSceneTransfer()
        {
            // Prevent duplicate subscriptions when domain reload is disabled.
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        /// <summary>
        /// Configures the services required by the transfer coordinator.
        /// Must be called before entering Play Mode.
        /// </summary>
        public static void Configure(SceneStateRepository sceneStateRepository, SceneSynchronizer sceneSynchronizer)
        {
            repository = sceneStateRepository ?? throw new ArgumentNullException(nameof(sceneStateRepository));

            synchronizer = sceneSynchronizer ?? throw new ArgumentNullException(nameof(sceneSynchronizer));
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            try
            {
                switch (state)
                {
                    case PlayModeStateChange.ExitingEditMode:
                        CaptureEditModeState();
                        break;

                    case PlayModeStateChange.EnteredPlayMode:
                        InitializeRuntimeSession();
                        break;

                    case PlayModeStateChange.ExitingPlayMode:
                        SaveFinalPlayModeState();
                        break;

                    case PlayModeStateChange.EnteredEditMode:
                        RestoreEditModeState();
                        break;
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);

                // Do not delete pending data on failure.
                // The user can retry synchronization manually.
            }
        }

        /// <summary>
        /// Reads the current Edit Mode scene and saves its initial state.
        /// </summary>
        private static void CaptureEditModeState()
        {
            EnsureConfigured();

            Scene scene = SceneManager.GetActiveScene();

            if (!scene.IsValid() || !scene.isLoaded)
                throw new InvalidOperationException("There is no valid active scene.");

            activeSceneId = SceneIdentityService.GetOrCreateSceneId(scene);

            RecordMissingInstanceIds(scene);

            SceneState sceneState = synchronizer.ReadScene(scene, activeSceneId);

            repository.SaveSceneState(sceneState);
        }

        /// <summary>
        /// Loads the initial state into the runtime session after entering Play Mode.
        /// </summary>
        private static void InitializeRuntimeSession()
        {
            EnsureConfigured();

            if (string.IsNullOrWhiteSpace(activeSceneId))
            {
                Scene scene = SceneManager.GetActiveScene();
                activeSceneId = SceneIdentityService.GetOrCreateSceneId(scene);
            }

            SceneState sceneState = repository.LoadSceneState(activeSceneId);

            SceneStateSession.Initialize(sceneState);
        }

        /// <summary>
        /// Saves the final runtime state as pending JSON before exiting Play Mode.
        /// </summary>
        private static void SaveFinalPlayModeState()
        {
            EnsureConfigured();

            if (!SceneStateSession.HasActiveState)
            {
                throw new InvalidOperationException(
                    "Cannot transfer the scene because no active SceneState exists.");
            }

            SceneState finalState = SceneStateSession.CurrentState;

            if (!string.Equals(finalState.SceneId, activeSceneId, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "The active SceneState does not belong to the scene being transferred.");
            }

            repository.SavePendingState(finalState);
        }

        /// <summary>
        /// Loads and applies the pending state after returning to Edit Mode.
        /// Deletes the pending file only after successful synchronization.
        /// </summary>
        private static void RestoreEditModeState()
        {
            EnsureConfigured();

            Scene scene = SceneManager.GetActiveScene();

            if (!scene.IsValid() || !scene.isLoaded)
                throw new InvalidOperationException("There is no valid active scene to restore.");

            string sceneId = SceneIdentityService.GetOrCreateSceneId(scene);

            if (string.IsNullOrWhiteSpace(activeSceneId))
                activeSceneId = sceneId;

            if (!string.Equals(sceneId, activeSceneId, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"The active scene has ID '{sceneId}', but the pending transfer " +
                    $"belongs to '{activeSceneId}'.");
            }

            if (!repository.HasPendingState(sceneId))
            {
                SceneStateSession.Clear();
                activeSceneId = null;
                return;
            }

            SceneState pendingState = repository.LoadPendingState(sceneId);

            synchronizer.ApplySceneState(pendingState, scene);

            // The pending state is deleted only after successful application.
            repository.DeletePendingState(sceneId);

            SceneStateSession.Clear();
            activeSceneId = null;

            Debug.Log($"Successfully transferred SceneState '{sceneId}' into Edit Mode.");
        }

        /// <summary>
        /// Records marker components before the reader generates missing IDs.
        /// This allows newly assigned IDs to be saved with the Edit Mode scene.
        /// </summary>
        private static void RecordMissingInstanceIds(Scene scene)
        {
            List<UnitySceneObject> markers = CollectSceneMarkers(scene);

            bool changed = false;

            foreach (UnitySceneObject marker in markers)
            {
                if (marker.HasInstanceId)
                    continue;

                Undo.RecordObject(marker, "Assign Scene Object Instance ID");
                marker.EnsureInstanceId();
                EditorUtility.SetDirty(marker);
                changed = true;
            }

            if (changed)
                EditorSceneManager.MarkSceneDirty(scene);
        }

        private static List<UnitySceneObject> CollectSceneMarkers(Scene scene)
        {
            List<UnitySceneObject> markers = new List<UnitySceneObject>();

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                markers.AddRange(root.GetComponentsInChildren<UnitySceneObject>(true));
            }

            return markers;
        }

        private static void EnsureConfigured()
        {
            if (repository == null || synchronizer == null)
            {
                throw new InvalidOperationException(
                    "PlayModeSceneTransfer has not been configured. " +
                    "Call PlayModeSceneTransfer.Configure before entering Play Mode.");
            }
        }
    }
}