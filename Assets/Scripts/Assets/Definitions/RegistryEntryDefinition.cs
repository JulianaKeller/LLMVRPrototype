using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace LLMVRPrototype.Assets
{
    public abstract class RegistryEntryDefinition : ScriptableObject
    {
        [SerializeField] protected string id; // e.g. environment.skyboxes
        [LLMMetadataField("User-friendly name for the asset.")]
        [SerializeField] protected string displayName;
        [LLMMetadataField("Detailed description of the asset.")]
        [SerializeField] protected string description;

        [LLMMetadataField("List of synonyms for the display name.")]
        [SerializeField]
        protected string[] synonyms = System.Array.Empty<string>();

        [Header("Status")]
        [SerializeField] private bool isEnabled = true;

        public string Id => id;
        public string DisplayName => displayName;
        public string Description => description;

        public IReadOnlyList<string> Synonyms => synonyms;
        public bool IsEnabled => isEnabled;

        public abstract string DefinitionType();

        /// <summary>
        /// Returns the display name and synonyms for a definition.
        /// </summary>
        public string[] GetNames()
        {
            if (Synonyms == null)
                return new[] { DisplayName };

            return new[] { DisplayName }.Concat(Synonyms).ToArray();
        }

        public abstract MetadataGenerationInput CreateMetadataGenerationInput();

    }
}
