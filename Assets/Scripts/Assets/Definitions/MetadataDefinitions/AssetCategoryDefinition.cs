using System.Collections.Generic;
using UnityEngine;

namespace LLMVRPrototype.Assets
{
    [CreateAssetMenu(fileName = "AssetCategory", menuName = "LLM VR/Database/Category Definition")]
    public class AssetCategoryDefinition : RegistryEntryDefinition
    {
        [LLMMetadataField("Parent Category.")]
        [SerializeField] private AssetCategoryDefinition parentCategory;

        public string CategoryId => id;

        public AssetCategoryDefinition ParentCategory => parentCategory;

        public override MetadataGenerationInput CreateMetadataGenerationInput()
        {
            return new CategoryMetadataGenerationInput(
                DisplayName,
                Description,
                parentCategory?.DisplayName,
                parentCategory?.Description,
                3,
                8);
        }

        public override string DefinitionType()
        {
            return "AssetCategoryDefinition";
        }

        public void SetParentCategory(AssetCategoryDefinition parent)
        {
            parentCategory = parent;
        }
    }
}
