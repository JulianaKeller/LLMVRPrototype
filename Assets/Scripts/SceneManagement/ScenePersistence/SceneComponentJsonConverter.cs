using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using LLMVRPrototype.SceneGeneration.SceneRepresentation;

namespace LLMVRPrototype.SceneGeneration.ScenePersistence
{
    /// <summary>
    /// Handles polymorphic serialization and deserialization of SceneComponent objects.
    /// Only explicitly registered component types can be deserialized.
    /// </summary>
    public class SceneComponentJsonConverter : JsonConverter
    {
        private readonly Dictionary<string, Type> typesById = new Dictionary<string, Type>();

        public SceneComponentJsonConverter()
        {
            Register<SceneRenderer>("renderer");

            // TODO register additional component types here:

            Register<SceneLight>("light");
            Register<SceneAudioSource>("audio_source");
            Register<SceneParticleSystem>("particle_system");
        }

        public override bool CanConvert(Type objectType)
        {
            return objectType == typeof(SceneComponent);
        }

        public override object ReadJson(
            JsonReader reader,
            Type objectType,
            object existingValue,
            JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null)
                return null;

            JObject jsonObject = JObject.Load(reader);

            string componentTypeId = jsonObject["ComponentTypeId"]?.Value<string>();

            if (string.IsNullOrWhiteSpace(componentTypeId))
                throw new JsonSerializationException("SceneComponent has no ComponentTypeId.");

            if (!typesById.TryGetValue(componentTypeId, out Type componentType))
            {
                throw new JsonSerializationException($"Unknown SceneComponent type '{componentTypeId}'.");
            }

            if (objectType != typeof(SceneComponent) && !objectType.IsAssignableFrom(componentType))
            {
                throw new JsonSerializationException($"Component type '{componentTypeId}' is not assignable to '{objectType.Name}'.");
            }

            return jsonObject.ToObject(componentType, serializer);
        }

        public override void WriteJson(
            JsonWriter writer,
            object value,
            JsonSerializer serializer)
        {
            if (value == null)
            {
                writer.WriteNull();
                return;
            }

            SceneComponent component = (SceneComponent)value;

            if (!typesById.TryGetValue(component.ComponentTypeId, out Type registeredType))
            {
                throw new JsonSerializationException($"Cannot serialize unregistered component type '{component.ComponentTypeId}'.");
            }

            if (value.GetType() != registeredType)
            {
                throw new JsonSerializationException($"Component type '{component.ComponentTypeId}' does not match its registered CLR type.");
            }

            JObject jsonObject = JObject.FromObject(value, serializer);
            jsonObject.WriteTo(writer);
        }

        private void Register<T>(string componentTypeId) where T : SceneComponent
        {
            if (string.IsNullOrWhiteSpace(componentTypeId))
                throw new ArgumentException("ComponentTypeId cannot be empty.", nameof(componentTypeId));

            if (typesById.ContainsKey(componentTypeId))
                throw new ArgumentException($"Component type '{componentTypeId}' is already registered.");

            typesById.Add(componentTypeId, typeof(T));
        }
    }
}