using System;
using System.IO;
using Newtonsoft.Json;
using LLMVRPrototype.SceneGeneration.SceneRepresentation;

namespace LLMVRPrototype.SceneGeneration.ScenePersistence
{
    /// <summary>
    /// Handles serialization and persistence of SceneState objects.
    /// This class handles all JSON persistence.
    /// It manages two kinds of files:
    /// - Regular scene state: sceneId.json
    /// - Pending transfer state: sceneId_pending.json
    /// The pending file is kept until the Edit Mode synchronization succeeds.
    /// </summary>
    public class SceneStateRepository
    {
        private readonly string storageDirectory;
        private readonly JsonSerializerSettings serializerSettings;

        public SceneStateRepository() : this(Path.Combine(UnityEngine.Application.persistentDataPath, "GeneratedScenes"))
        {
        }

        public SceneStateRepository(string storageDirectory)
        {
            if (string.IsNullOrWhiteSpace(storageDirectory))
                throw new ArgumentException("Storage directory cannot be empty.", nameof(storageDirectory));

            this.storageDirectory = storageDirectory;

            serializerSettings = new JsonSerializerSettings
            {
                Formatting = Formatting.Indented,
                TypeNameHandling = TypeNameHandling.None,
                Converters = { new SceneComponentJsonConverter() }
            };

            Directory.CreateDirectory(this.storageDirectory);
        }

        /// <summary>
        /// Saves the current scene state.
        /// </summary>
        public void SaveSceneState(SceneState sceneState)
        {
            ValidateSceneState(sceneState);

            string path = GetSceneStatePath(sceneState.SceneId);
            WriteJsonAtomically(path, sceneState);
        }

        /// <summary>
        /// Loads a previously saved scene state.
        /// </summary>
        public SceneState LoadSceneState(string sceneId)
        {
            string path = GetSceneStatePath(sceneId);

            if (!File.Exists(path))
                throw new FileNotFoundException($"No saved SceneState exists for scene '{sceneId}'.", path);

            return ReadJson(path, sceneId);
        }

        /// <summary>
        /// Saves a pending state intended for transfer from Play Mode to Edit Mode.
        /// </summary>
        public void SavePendingState(SceneState sceneState)
        {
            ValidateSceneState(sceneState);

            string path = GetPendingStatePath(sceneState.SceneId);
            WriteJsonAtomically(path, sceneState);
        }

        /// <summary>
        /// Loads a pending state without deleting it.
        /// </summary>
        public SceneState LoadPendingState(string sceneId)
        {
            string path = GetPendingStatePath(sceneId);

            if (!File.Exists(path))
                throw new FileNotFoundException($"No pending SceneState exists for scene '{sceneId}'.", path);

            return ReadJson(path, sceneId);
        }

        /// <summary>
        /// Checks whether a pending state exists.
        /// </summary>
        public bool HasPendingState(string sceneId)
        {
            return File.Exists(GetPendingStatePath(sceneId));
        }

        /// <summary>
        /// Deletes a pending state after successful synchronization.
        /// </summary>
        public void DeletePendingState(string sceneId)
        {
            // The transfer coordinator must explicitly call this method after a successful transfer to Edit Mode. Only after UnitySceneWriter.WriteScene() completes successfully.

            string path = GetPendingStatePath(sceneId);

            if (File.Exists(path))
                File.Delete(path);
        }

        /// <summary>
        /// Returns the path of the regular scene state file.
        /// </summary>
        public string GetSceneStatePath(string sceneId)
        {
            return Path.Combine(storageDirectory, ValidateSceneId(sceneId) + ".json");
        }

        /// <summary>
        /// Returns the path of the pending scene state file.
        /// </summary>
        public string GetPendingStatePath(string sceneId)
        {
            return Path.Combine(storageDirectory, ValidateSceneId(sceneId) + "_pending.json");
        }

        private SceneState ReadJson(string path, string expectedSceneId)
        {
            string json = File.ReadAllText(path);

            SceneState sceneState = JsonConvert.DeserializeObject<SceneState>(json, serializerSettings);

            ValidateSceneState(sceneState);

            if (!string.Equals(sceneState.SceneId, expectedSceneId, StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    $"The loaded SceneState belongs to '{sceneState.SceneId}', " +
                    $"but '{expectedSceneId}' was expected.");
            }

            return sceneState;
        }

        private void WriteJsonAtomically(string path, SceneState sceneState)
        {
            string temporaryPath = path + ".tmp";
            string json = JsonConvert.SerializeObject(sceneState, serializerSettings);

            File.WriteAllText(temporaryPath, json);

            if (File.Exists(path))
            {
                try
                {
                    File.Replace(temporaryPath, path, null);
                }
                catch (PlatformNotSupportedException)
                {
                    File.Delete(path);
                    File.Move(temporaryPath, path);
                }
            }
            else
            {
                File.Move(temporaryPath, path);
            }
        }

        private void ValidateSceneState(SceneState sceneState)
        {
            if (sceneState == null)
                throw new ArgumentNullException(nameof(sceneState));

            ValidateSceneId(sceneState.SceneId);

            if (sceneState.Objects == null)
                throw new InvalidDataException("SceneState.Objects cannot be null.");
        }

        private string ValidateSceneId(string sceneId)
        {
            if (!Guid.TryParse(sceneId, out Guid parsedId))
                throw new ArgumentException("SceneId must be a valid GUID.", nameof(sceneId));

            return parsedId.ToString("N");
        }
    }
}