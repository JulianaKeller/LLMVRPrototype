using LLMVRPrototype.Assets;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace LLMVRPrototype
{
    [CreateAssetMenu(fileName = "OperationCatalog", menuName = "LLM VR/Operations/Operation Catalog")]
    public class OperationCatalog : Registry<OperationDefinition>
    {
        public IReadOnlyList<OperationDefinition> Operations => (IReadOnlyList<OperationDefinition>)entries;

        public List<OperationDefinition> GetEnabledOperations()
        {
            return (List<OperationDefinition>)base.GetEnabledEntries();
        }

        public void AddOperation(OperationDefinition operation)
        {
            base.RegisterEntry(operation);
        }

        public bool RegisterOperation(OperationDefinition operation)
        {
            return base.RegisterEntry(operation);
        }

        public bool UnregisterOperation(OperationDefinition operation)
        {
            return base.UnregisterEntry(operation);
        }

        public bool TryGetById(
            string operationId,
            out OperationDefinition definition)
        {
            definition = null;

            if (base.TryGetById(operationId, out RegistryEntryDefinition baseDefinition) && baseDefinition is OperationDefinition opDef)
            {
                definition = opDef;
                return true;
            }
            return false;
        }
    }
}
