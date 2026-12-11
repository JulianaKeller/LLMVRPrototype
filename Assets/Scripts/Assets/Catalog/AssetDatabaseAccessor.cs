using UnityEngine;

namespace LLMVRPrototype.Assets
{
    public static class AssetDatabaseAccessor
    {
        private const string ConfigResourcePath = "Database/MainAssetDatabaseConfig";

        private static AssetDatabaseConfig config;

        public static AssetDatabaseConfig Config
        {
            get
            {
                if (config == null)
                    config = Resources.Load<AssetDatabaseConfig>(ConfigResourcePath);

                if (config == null)
                    throw new System.InvalidOperationException($"Could not load AssetDatabaseConfig from Resources/{ConfigResourcePath}.");

                return config;
            }
        }

        public static AssetCatalog AssetCatalog => Config.AssetCatalog;
        public static AssetCategoryRegistry CategoryRegistry => Config.CategoryRegistry;
        public static AssetTagRegistry TagRegistry => Config.TagRegistry;
        public static OperationCatalog OperationCatalog => Config.OperationCatalog;

        public static bool RegisterDefinition(RegistryEntryDefinition definition)
        {
            if (definition is AssetCategoryDefinition categoryDefinition)
            {
                return CategoryRegistry.RegisterCategory(categoryDefinition);
            }
            else if (definition is AssetTagDefinition tagDefinition)
            {
                return TagRegistry.RegisterTag(tagDefinition);
            }
            else if (definition is OperationDefinition operationDefinition)
            {
                return OperationCatalog.RegisterOperation(operationDefinition);
            }
            Debug.LogWarning($"Attempted to register an unsupported definition type: {definition.GetType().Name}");
            return false;
        }

        public static bool RegisterDefinition(ScriptableObject definition)
        {
            if (definition is RegistryEntryDefinition registryEntryDefinition)
            {
                return RegisterDefinition(registryEntryDefinition);
            }
            Debug.LogWarning($"Attempted to register an unsupported definition type: {definition.GetType().Name}");
            return false;
        }
    }
}