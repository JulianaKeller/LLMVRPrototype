using System.Collections.Generic;
using UnityEngine;

namespace LLMVRPrototype.Assets
{
    [CreateAssetMenu(fileName = "AssetTag", menuName = "LLM VR/Database/Tag Definition")]
    public class AssetTagDefinition : RegistryEntryDefinition
    {
        [LLMMetadataField("Parent Tag.")]
        [Header("Hierarchy")]
        [SerializeField] private AssetTagDefinition parentTag;

        public string TagId => id;
        public AssetTagDefinition ParentTag => parentTag;

        public override MetadataGenerationInput CreateMetadataGenerationInput()
        {
            return new TagMetadataGenerationInput(
                DisplayName,
                Description,
                parentTag?.DisplayName,
                parentTag?.Description,
                3,
                8);
        }

        public override string DefinitionType()
        {
            return "AssetTagDefinition";
        }

        public void SetParentTag(AssetTagDefinition parent)
        {
            parentTag = parent;
        }
    }
}
