using LLMVRPrototype.Assets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype.EditorTools
{
    /// <summary>
    /// Result container for taxonomy resolution. It stores the resolved category and parent category IDs, lists of resolved tag and operation IDs, any warnings encountered, and a success flag indicating the overall resolution status.
    /// </summary>
    public sealed class AssetImportTaxonomyResolution
    {
        public string CategoryId { get; internal set; }
        public string ParentCategoryId { get; internal set; }

        public List<string> TagIds { get; } = new List<string>();
        public List<string> OperationIds { get; } = new List<string>();

        public List<string> Warnings { get; } = new List<string>();

        public bool Success { get; internal set; } = true;
    }

    /// <summary>
    /// Converts LLM-generated category, tag, and operation names into existing or newly staged taxonomy references for an imported asset. It searches the current import session and registered definitions using normalized exact matching and conservative fuzzy matching (including category and tag synonyms), creates missing categories and tags with hierarchical parent relationships, and collects their IDs and any resolution warnings in an AssetImportTaxonomyResolution.
    /// </summary>
    public sealed class AssetImportTaxonomyResolver
    {
        private const float FuzzyMatchThreshold = 0.90f;

        private readonly AssetCategoryRegistry categoryRegistry;
        private readonly AssetTagRegistry tagRegistry;
        private readonly OperationCatalog operationCatalog;

        private readonly AssetImportTaxonomySession session;

        /// <summary>
        /// Initializes a resolver with the registries, operation catalog, and import session used for taxonomy resolution.
        /// </summary>
        public AssetImportTaxonomyResolver(
            AssetCategoryRegistry categoryRegistry,
            AssetTagRegistry tagRegistry,
            OperationCatalog operationCatalog,
            AssetImportTaxonomySession session)
        {
            this.categoryRegistry = categoryRegistry ??
                throw new ArgumentNullException(nameof(categoryRegistry));

            this.tagRegistry = tagRegistry ??
                throw new ArgumentNullException(nameof(tagRegistry));

            this.operationCatalog = operationCatalog ??
                throw new ArgumentNullException(nameof(operationCatalog));

            this.session = session ??
                throw new ArgumentNullException(nameof(session));
        }

        /// <summary>
        /// Resolves the generated category, tags, and operations for an imported asset.
        /// </summary>
        public AssetImportTaxonomyResolution Resolve(
            GeneratedAssetMetadata metadata,
            AssetImportItem item)
        {
            if (metadata == null)
                throw new ArgumentNullException(nameof(metadata));

            if (item == null)
                throw new ArgumentNullException(nameof(item));

            var result = new AssetImportTaxonomyResolution();

            ResolveCategory(metadata.Category, item, result);
            ResolveTags(metadata.Tags, item, result);
            ResolveOperations(metadata.Operations, item, result);

            return result;
        }

        /// <summary>
        /// Resolves a generated category path and stages missing categories for the imported asset.
        /// </summary>
        private void ResolveCategory(
            string categoryName,
            AssetImportItem item,
            AssetImportTaxonomyResolution result)
        {
            if (string.IsNullOrWhiteSpace(categoryName))
            {
                result.Warnings.Add("Generated category name is empty.");
                return;
            }

            // Support optional hierarchical paths, for example:
            // Environment/Interior/Furniture
            string[] categorySegments = ParseCategoryPath(categoryName);

            AssetCategoryDefinition parentCategory = null;
            AssetCategoryDefinition resolvedCategory = null;

            for (int i = 0; i < categorySegments.Length; i++)
            {
                string segment = categorySegments[i];

                resolvedCategory = FindCategory(segment);

                if (resolvedCategory == null)
                {
                    resolvedCategory = CreateCategory(
                        segment,
                        parentCategory,
                        item);
                }

                if (resolvedCategory == null)
                {
                    result.Warnings.Add($"Could not resolve category '{segment}'.");

                    return;
                }

                parentCategory = resolvedCategory;
            }

            result.CategoryId = resolvedCategory.Id;
            result.ParentCategoryId = resolvedCategory.ParentCategory != null
                    ? resolvedCategory.ParentCategory.Id
                    : string.Empty;
        }

        /// <summary>
        /// Resolves generated tags and stages missing tags for the imported asset.
        /// </summary>
        private void ResolveTags(
            IEnumerable<string> generatedTags,
            AssetImportItem item,
            AssetImportTaxonomyResolution result)
        {
            if (generatedTags == null)
                return;

            var processedNames = new HashSet<string>(StringComparer.Ordinal);

            foreach (string tagName in generatedTags)
            {
                if (string.IsNullOrWhiteSpace(tagName))
                    continue;

                string normalized = NamingUtilities.NormalizeName(tagName);

                if (!processedNames.Add(normalized))
                    continue;

                AssetTagDefinition tag = FindTag(tagName);

                if (tag == null)
                    tag = CreateTag(tagName, item);

                if (tag == null)
                {
                    result.Warnings.Add($"Could not resolve tag '{tagName}'.");

                    continue;
                }

                if (!result.TagIds.Contains(tag.Id))
                    result.TagIds.Add(tag.Id);
            }
        }

        /// <summary>
        /// Resolves generated operation names against the available operation catalog.
        /// </summary>
        private void ResolveOperations(IEnumerable<string> generatedOperations, AssetImportItem item, AssetImportTaxonomyResolution result)
        {
            if (generatedOperations == null)
                return;

            var processedNames = new HashSet<string>(StringComparer.Ordinal);

            foreach (string operationName in generatedOperations)
            {
                if (string.IsNullOrWhiteSpace(operationName))
                    continue;

                string normalized = NamingUtilities.NormalizeName(operationName);

                if (!processedNames.Add(normalized))
                    continue;

                OperationDefinition operation = FindOperation(operationName);

                if (operation == null)
                {
                    operation = CreateOperation(operationName, item);
                }

                if (operation == null)
                {
                    result.Warnings.Add($"Could not resolve or create operation '{operationName}'.");
                    continue;
                }

                if (!result.OperationIds.Contains(operation.OperationId))
                    result.OperationIds.Add(operation.OperationId);
            }
        }

        /// <summary>
        /// Finds the best matching category in the current session or category registry.
        /// </summary>
        private AssetCategoryDefinition FindCategory(string name)
        {

            return FindBestMatch(
                name,
                categoryRegistry.Categories,
                GetCategoryNames);
        }

        /// <summary>
        /// Finds the best matching tag in the current session or tag registry.
        /// </summary>
        private AssetTagDefinition FindTag(string name)
        {

            return FindBestMatch(
                name,
                tagRegistry.Tags,
                GetTagNames);
        }

        /// <summary>
        /// Finds the best matching operation in the current session or operation catalog.
        /// </summary>
        private OperationDefinition FindOperation(string name)
        {

            return FindBestMatch(
                name,
                operationCatalog.Operations,
                GetOperationNames);
        }

        /// <summary>
        /// Creates and stages a new category definition.
        /// </summary>
        private AssetCategoryDefinition CreateCategory(
            string displayName,
            AssetCategoryDefinition parent,
            AssetImportItem item)
        {
            var definition = ScriptableObject.CreateInstance<AssetCategoryDefinition>();

            ScriptableObjectUtilities.SetString(definition, "id", NamingUtilities.GenerateId("category"));
            ScriptableObjectUtilities.SetString(definition, "displayName", displayName);
            ScriptableObjectUtilities.SetString(definition, "description", string.Empty);
            ScriptableObjectUtilities.SetStringArray(definition, "synonyms", Array.Empty<string>());

            ScriptableObjectUtilities.SetObjectReference(definition, "parentCategory", parent);

            if (!TaxonomyDefinitionPersistence.PersistAndRegister(definition))
            {
                UnityEngine.Object.DestroyImmediate(definition);
                return null;
            }

            session.RegisterDefinition(definition);

            return definition;
        }

        /// <summary>
        /// Creates and stages a new tag definition.
        /// </summary>
        private AssetTagDefinition CreateTag(
            string displayName,
            AssetImportItem item)
        {
            var definition = ScriptableObject.CreateInstance<AssetTagDefinition>();

            ScriptableObjectUtilities.SetString(definition, "id", NamingUtilities.GenerateId("tag"));
            ScriptableObjectUtilities.SetString(definition, "displayName", displayName);
            ScriptableObjectUtilities.SetString(definition, "description", string.Empty);
            ScriptableObjectUtilities.SetStringArray(definition, "synonyms", Array.Empty<string>());

            if (!TaxonomyDefinitionPersistence.PersistAndRegister(definition))
            {
                UnityEngine.Object.DestroyImmediate(definition);
                return null;
            }

            session.RegisterDefinition(definition);

            return definition;
        }

        private OperationDefinition CreateOperation(string displayName, AssetImportItem item)
        {
            var definition = ScriptableObject.CreateInstance<OperationDefinition>();

            ScriptableObjectUtilities.SetString(definition, "id", NamingUtilities.GenerateId(displayName));
            ScriptableObjectUtilities.SetString(definition, "displayName", displayName);
            ScriptableObjectUtilities.SetString(definition, "description", string.Empty);

            var serializedObject = new SerializedObject(definition);

            serializedObject.FindProperty("targetType").enumValueIndex = (int)OperationDefinition.InferTargetType(item.Candidate.AssetType);

            serializedObject.FindProperty("requiresTarget").boolValue = false;
            serializedObject.FindProperty("parameters").arraySize = 0;
            serializedObject.FindProperty("isEnabled").boolValue = false;
            serializedObject.FindProperty("promptPolicy").enumValueIndex = (int)OperationPromptPolicy.NeverInclude;
            serializedObject.FindProperty("executorId").stringValue = string.Empty;

            serializedObject.ApplyModifiedPropertiesWithoutUndo();

            if (!TaxonomyDefinitionPersistence.PersistAndRegister(definition))
            {
                UnityEngine.Object.DestroyImmediate(definition);
                return null;
            }

            session.RegisterDefinition(definition);

            return definition;
        }

        /// <summary>
        /// Finds a unique exact or sufficiently similar definition from a collection.
        /// </summary>
        private static TDefinition FindBestMatch<TDefinition>(
            string requestedName,
            IEnumerable<TDefinition> definitions,
            Func<TDefinition, IEnumerable<string>> getNames)
            where TDefinition : UnityEngine.Object
        {
            if (definitions == null)
                return null;

            string normalizedRequested = NamingUtilities.NormalizeName(requestedName);

            if (string.IsNullOrEmpty(normalizedRequested))
                return null;

            var candidates = definitions
                .Where(definition => definition != null)
                .SelectMany(definition =>
                    (getNames(definition) ?? Enumerable.Empty<string>())
                    .Where(name => !string.IsNullOrWhiteSpace(name))
                    .Select(name => new
                    {
                        Definition = definition,
                        NormalizedName = NamingUtilities.NormalizeName(name)
                    }))
                .Where(candidate => !string.IsNullOrEmpty(candidate.NormalizedName))
                .ToList();

            // Exact match against display names and synonyms.
            var exactMatches = candidates
                .Where(candidate =>
                    candidate.NormalizedName == normalizedRequested)
                .Select(candidate => candidate.Definition)
                .Distinct()
                .ToList();

            if (exactMatches.Count == 1)
                return exactMatches[0];

            // Ambiguous exact matches should not be resolved arbitrarily.
            if (exactMatches.Count > 1)
                return null;

            // Fuzzy matching is deliberately conservative.
            var rankedMatches = candidates
                .Select(candidate => new
                {
                    candidate.Definition,
                    Score = TaxonomySearchUtility.CalculateSimilarity(
                        normalizedRequested,
                        candidate.NormalizedName)
                })
                .GroupBy(candidate => candidate.Definition)
                .Select(group => new
                {
                    Definition = group.Key,
                    Score = group.Max(candidate => candidate.Score)
                })
                .OrderByDescending(candidate => candidate.Score)
                .ToList();

            if (rankedMatches.Count == 0 ||
                rankedMatches[0].Score < FuzzyMatchThreshold)
            {
                return null;
            }

            // Do not choose between two nearly identical candidates.
            if (rankedMatches.Count > 1 &&
                rankedMatches[0].Score - rankedMatches[1].Score < 0.05f)
            {
                return null;
            }

            return rankedMatches[0].Definition;
        }

        /// <summary>
        /// Returns the display name and synonyms for a category definition.
        /// </summary>
        private static string[] GetCategoryNames(AssetCategoryDefinition definition)
        {
            return definition.GetNames();
        }

        /// <summary>
        /// Returns the display name and synonyms for a tag definition.
        /// </summary>
        private static string[] GetTagNames(AssetTagDefinition definition)
        {
            return definition.GetNames();
        }

        /// <summary>
        /// Returns the display name and synonyms for a operation definition.
        /// </summary>
        private static string[] GetOperationNames(OperationDefinition definition)
        {
            return definition.GetNames();
        }

        /// <summary>
        /// Splits a category name into its non-empty hierarchical path segments.
        /// </summary>
        private static string[] ParseCategoryPath(string categoryName)
        {
            return categoryName
                .Split(new[] { '/', '>', '\\' },
                    StringSplitOptions.RemoveEmptyEntries)
                .Select(segment => segment.Trim())
                .Where(segment => !string.IsNullOrWhiteSpace(segment))
                .ToArray();
        }
    }
}
