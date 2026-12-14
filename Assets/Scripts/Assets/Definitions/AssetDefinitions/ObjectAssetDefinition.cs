using Newtonsoft.Json.Linq;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LLMVRPrototype.Assets
{
    [CreateAssetMenu(fileName = "ObjectAsset", menuName = "LLM VR/Assets/Object Definition")]
    public class ObjectAssetDefinition : PrefabAssetDefinition
    {
        [Header("Physical Properties")]
        [LLMMetadataField("Approximate physical dimensions of the object in meters.")]
        [SerializeField] private Vector3 physicalSize = Vector3.one;

        [Header("Import Transform")]
        [SerializeField] private Vector3 importRotation;

        public Vector3 ImportRotation => importRotation;

        public Vector3 PhysicalSize => physicalSize;

        public override string DefinitionType()
        {
            return "ObjectAssetDefinition";
        }
    }
}
