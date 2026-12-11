using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LLMVRPrototype.Assets
{
    public enum OperationTargetType
    {
        None,
        SceneObject,
        Light,
        AudioSource,
        Material,
        Environment,
        Camera,
        ParticleSystem,
        Physics,
        Texture,
        Mesh,
        Animation
    }

    public enum OperationPromptPolicy
    {
        AlwaysInclude,
        ContextDependent,
        TargetDependent,
        NeverInclude
    }

    [CreateAssetMenu(fileName = "Operation", menuName = "LLM VR/Operations/Operation Definition")]
    public class OperationDefinition : RegistryEntryDefinition
    {
        [Header("Target")]
        [SerializeField] private OperationTargetType targetType;
        [SerializeField] private bool requiresTarget;

        [Header("Parameters")]
        [SerializeField]
        private List<OperationParameterDefinition> parameters = new();

        [SerializeField]
        private OperationPromptPolicy promptPolicy = OperationPromptPolicy.ContextDependent;

        [Header("Execution")]
        [Tooltip("Identifier used to find the C# executor. This is not a class name supplied by the LLM.")]
        [SerializeField] private string executorId;

        public string OperationId => id;

        public OperationTargetType TargetType => targetType;
        public bool RequiresTarget => requiresTarget;

        public IReadOnlyList<OperationParameterDefinition> Parameters => parameters;

        public OperationPromptPolicy PromptPolicy => promptPolicy;

        public string ExecutorId => executorId;

        public override string DefinitionType()
        {
            return "OperationDefinition";
        }

        public override MetadataGenerationInput CreateMetadataGenerationInput()
        {
            IEnumerable<string> parameterNames =
                parameters == null
                    ? System.Linq.Enumerable.Empty<string>()
                    : parameters
                        .Where(parameter => parameter != null)
                        .Select(parameter => parameter.DisplayName);
            return new OperationMetadataGenerationInput(
                DisplayName,
                Description,
                targetType.ToString(),
                requiresTarget,
                parameterNames);
        }

        public static OperationTargetType InferTargetType(string assetType)
        {
            if (string.IsNullOrWhiteSpace(assetType))
                return OperationTargetType.None;

            switch (assetType.Trim())
            {
                case "GameObject":
                case "Transform":
                case "Component":
                case "Renderer":
                case "SkinnedMeshRenderer":
                case "MeshRenderer":
                    return OperationTargetType.SceneObject;

                case "Light":
                    return OperationTargetType.Light;

                case "AudioSource":
                    return OperationTargetType.AudioSource;

                case "Material":
                    return OperationTargetType.Material;

                case "Camera":
                    return OperationTargetType.Camera;

                case "Terrain":
                case "ReflectionProbe":
                case "WindZone":
                    return OperationTargetType.Environment;

                case "ParticleSystem":
                case "ParticleSystemRenderer":
                    return OperationTargetType.ParticleSystem;

                case "Collider":
                case "BoxCollider":
                case "SphereCollider":
                case "CapsuleCollider":
                case "MeshCollider":
                case "Rigidbody":
                case "CharacterController":
                    return OperationTargetType.Physics;

                case "Texture":
                case "Texture2D":
                case "RenderTexture":
                case "Cubemap":
                    return OperationTargetType.Texture;

                case "Mesh":
                    return OperationTargetType.Mesh;

                case "AnimationClip":
                case "Animator":
                case "Animation":
                    return OperationTargetType.Animation;

                default:
                    return OperationTargetType.None;
            }
        }
    }
}
