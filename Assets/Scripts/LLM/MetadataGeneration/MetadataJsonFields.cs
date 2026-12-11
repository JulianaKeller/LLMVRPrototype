using UnityEngine;

namespace LLMVRPrototype
{
    public static class MetadataJsonFields
    {
        public const string Description = "description";
        public const string Synonyms = "synonyms";

        // Assets
        public const string Tags = "tags";
        public const string DisplayName = "displayName";
        public const string Category = "category";
        public const string ParentCategory = "parentCategory";
        public const string ParentTag = "parentTag";
        public const string Parent = "parent";
        public const string Operations = "operations";
        public const string TypeSpecificProperties = "typeSpecificProperties";

        // Operations
        public const string TargetType = "targetType";
        public const string RequiresTarget = "requiresTarget";
    }
}
