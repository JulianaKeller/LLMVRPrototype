using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype.SceneGeneration.Editor
{
    /// <summary>
    /// Manages persistent identities for Unity scene assets.
    ///
    /// The identity is stored in the scene asset's importer userData,
    /// which is persisted in the associated .meta file.
    ///
    /// The Unity asset GUID is stored alongside the SceneId. This allows
    /// duplicated scene assets to be detected because Unity assigns a
    /// different asset GUID to the duplicate while copying its userData.
    /// </summary>
    public static class SceneIdentityService
    {
        private const string MetadataPrefix = "LLMVR.SceneIdentity.v1:";
        private const string MetadataFormatVersion = "1";

        [Serializable]
        private class SceneIdentityMetadata
        {
            public string Version;
            public string AssetGuid;
            public string SceneId;
        }

        /// <summary>
        /// Gets the persistent identity of a scene asset.
        ///
        /// Creates and persists a new identity if the scene has no identity,
        /// contains invalid metadata, or was duplicated from another scene.
        /// </summary>
        public static string GetOrCreateSceneId(string sceneAssetPath)
        {
            ValidateSceneAssetPath(sceneAssetPath);

            string assetGuid = AssetDatabase.AssetPathToGUID(sceneAssetPath);

            if (string.IsNullOrWhiteSpace(assetGuid))
                throw new InvalidOperationException($"Could not resolve an asset GUID for scene '{sceneAssetPath}'.");

            AssetImporter importer = AssetImporter.GetAtPath(sceneAssetPath);

            if (importer == null)
                throw new InvalidOperationException($"Could not obtain an AssetImporter for scene '{sceneAssetPath}'.");

            SceneIdentityMetadata metadata = ReadMetadata(importer.userData);

            if (IsMetadataValid(metadata, assetGuid))
                return metadata.SceneId;

            string newSceneId = Guid.NewGuid().ToString("N");

            SceneIdentityMetadata newMetadata = new SceneIdentityMetadata
            {
                Version = MetadataFormatVersion,
                AssetGuid = assetGuid,
                SceneId = newSceneId
            };

            WriteMetadata(importer, newMetadata);

            return newSceneId;
        }

        /// <summary>
        /// Gets the persistent identity for a loaded Unity scene.
        ///
        /// The scene must correspond to a saved scene asset. Unsaved scenes
        /// do not have an asset GUID and therefore cannot receive a persistent
        /// asset-associated identity through this service.
        /// </summary>
        public static string GetOrCreateSceneId(UnityEngine.SceneManagement.Scene scene)
        {
            if (!scene.IsValid())
                throw new ArgumentException("The supplied scene is invalid.", nameof(scene));

            if (string.IsNullOrWhiteSpace(scene.path))
                throw new InvalidOperationException("Cannot obtain a persistent SceneId for an unsaved scene.");

            return GetOrCreateSceneId(scene.path);
        }

        /// <summary>
        /// Validates that the supplied path refers to a Unity scene asset.
        /// </summary>
        private static void ValidateSceneAssetPath(string sceneAssetPath)
        {
            if (string.IsNullOrWhiteSpace(sceneAssetPath))
                throw new ArgumentException("Scene asset path cannot be null or empty.", nameof(sceneAssetPath));

            if (!sceneAssetPath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"'{sceneAssetPath}' is not a Unity scene asset path.", nameof(sceneAssetPath));

            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(sceneAssetPath))
                throw new ArgumentException($"No scene asset exists at '{sceneAssetPath}'.", nameof(sceneAssetPath));
        }

        /// <summary>
        /// Checks whether stored metadata belongs to the current scene asset.
        /// </summary>
        private static bool IsMetadataValid(
            SceneIdentityMetadata metadata,
            string currentAssetGuid)
        {
            if (metadata == null)
                return false;

            if (metadata.Version != MetadataFormatVersion)
                return false;

            if (!string.Equals(
                    metadata.AssetGuid,
                    currentAssetGuid,
                    StringComparison.OrdinalIgnoreCase))
                return false;

            return Guid.TryParse(metadata.SceneId, out _);
        }

        /// <summary>
        /// Reads this service's metadata from importer userData.
        /// Other userData entries are left untouched.
        /// </summary>
        private static SceneIdentityMetadata ReadMetadata(string userData)
        {
            if (string.IsNullOrEmpty(userData))
                return null;

            string[] lines = userData.Split('\n');

            foreach (string line in lines)
            {
                string trimmedLine = line.TrimEnd('\r');

                if (!trimmedLine.StartsWith(
                        MetadataPrefix,
                        StringComparison.Ordinal))
                    continue;

                string encodedMetadata = trimmedLine.Substring(MetadataPrefix.Length);

                try
                {
                    byte[] bytes = Convert.FromBase64String(encodedMetadata);
                    string json = Encoding.UTF8.GetString(bytes);

                    return JsonUtility.FromJson<SceneIdentityMetadata>(json);
                }
                catch (Exception)
                {
                    // Invalid metadata is treated as missing metadata.
                    return null;
                }
            }

            return null;
        }

        /// <summary>
        /// Writes this service's metadata while preserving unrelated
        /// importer userData entries.
        /// </summary>
        private static void WriteMetadata(
            AssetImporter importer,
            SceneIdentityMetadata metadata)
        {
            string json = JsonUtility.ToJson(metadata);
            string encodedMetadata = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));

            string metadataLine = MetadataPrefix + encodedMetadata;

            List<string> retainedLines = new List<string>();

            if (!string.IsNullOrEmpty(importer.userData))
            {
                string[] existingLines = importer.userData.Split('\n');

                foreach (string line in existingLines)
                {
                    string trimmedLine = line.TrimEnd('\r');

                    if (trimmedLine.StartsWith(
                            MetadataPrefix,
                            StringComparison.Ordinal))
                        continue;

                    if (!string.IsNullOrEmpty(trimmedLine))
                        retainedLines.Add(trimmedLine);
                }
            }

            retainedLines.Add(metadataLine);

            importer.userData = string.Join("\n", retainedLines);
            importer.SaveAndReimport();
        }
    }
}