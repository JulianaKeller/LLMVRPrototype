using System;

namespace LLMVRPrototype
{
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = true)]
    public sealed class LLMMetadataFieldAttribute : Attribute
    {
        public string Description { get; }

        public LLMMetadataFieldAttribute(string description = null)
        {
            Description = description;
        }
    }
}
