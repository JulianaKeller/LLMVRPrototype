using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using LLMVRPrototype.EditorTools;

namespace LLMVRPrototype
{
    public abstract class AssetDefinition : RegistryEntryDefinition
    {
        [Header("Classification")]
        [SerializeField] private string categoryId;
        [SerializeField] private string parentCategoryId; // TODO delete
        [SerializeField] private List<string> tagIds = new();

        [Header("Appearance")]
        [SerializeField] private Sprite thumbnail;

        [Header("Operations")]
        [SerializeField] private List<string> supportedOperationIds = new();

        public string AssetId => id;
        public string CategoryId => categoryId;
        public string ParentCategoryId => parentCategoryId;
        public IReadOnlyList<string> TagIds => tagIds;
        public Sprite Thumbnail => thumbnail;
        public IReadOnlyList<string> SupportedOperationIds => supportedOperationIds;

        protected abstract string GetAssetPath();

        public override MetadataGenerationInput CreateMetadataGenerationInput()
        {
            string assetPath = GetAssetPath();
            string fileName = string.IsNullOrEmpty(assetPath) ? string.Empty : Path.GetFileNameWithoutExtension(assetPath);
            string fileType = string.IsNullOrEmpty(assetPath) ? string.Empty : Path.GetExtension(assetPath);

            JObject schema = AssetMetadataSchemaBuilder.Build(this);

            return new AssetMetadataGenerationInput(
                DisplayName,
                Description,
                fileName,
                fileType,
                GetType().Name,
                schema);
        }
    }
}
