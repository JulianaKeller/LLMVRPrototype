using LLMVRPrototype.Assets;
using LLMVRPrototype.SceneGeneration.SceneRepresentation;
using System;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace LLMVRPrototype.SceneGeneration.UnityIntegration.ComponentHandlers
{
    /// <summary>
    /// This handler translates between Unity's Renderer component and your SceneRenderer representation.
    /// supports:
    /// - Renderer enabled state.
    /// - Shadow receiving.
    /// - Shadow casting.
    /// - Material references through MaterialAssetDefinition IDs.
    /// - Preservation of material slot order.
    /// - Empty material slots.
    /// </summary>
    public class RendererSceneComponentHandler : ISceneComponentHandler
    {
        private readonly AssetCatalog assetCatalog;
        private readonly Dictionary<Material, string> materialIdsByReference = new Dictionary<Material, string>();

        private readonly Dictionary<string, Material> materialsById = new Dictionary<string, Material>();

        public string ComponentTypeId => "renderer";

        // TODO do not go through material asset definition, do not require existing material asset def

        public RendererSceneComponentHandler(AssetCatalog assetCatalog)
        {
            this.assetCatalog = assetCatalog ??
                throw new ArgumentNullException(nameof(assetCatalog));

            BuildMaterialIndex();
        }

        public bool CanRead(GameObject gameObject)
        {
            return gameObject != null && gameObject.GetComponent<Renderer>() != null;
        }

        public void Read(GameObject gameObject, SceneObject sceneObject)
        {
            if (gameObject == null)
                throw new ArgumentNullException(nameof(gameObject));

            if (sceneObject == null)
                throw new ArgumentNullException(nameof(sceneObject));

            Renderer renderer = GetSingleRenderer(gameObject);

            SceneRenderer sceneRenderer = new SceneRenderer
            {
                Enabled = renderer.enabled,
                ReceiveShadows = renderer.receiveShadows,
                ShadowCastingMode = renderer.shadowCastingMode.ToString()
            };

            foreach (Material material in renderer.sharedMaterials)
            {
                if (material == null)
                {
                    sceneRenderer.MaterialIds.Add(null);
                    continue;
                }

                if (!materialIdsByReference.TryGetValue(material, out string materialId))
                {
                    throw new InvalidOperationException(
                        $"Material '{material.name}' on '{gameObject.name}' " +
                        "does not have a corresponding MaterialAssetDefinition in AssetCatalog.");
                }

                sceneRenderer.MaterialIds.Add(materialId);
            }

            sceneObject.Components.Add(sceneRenderer);
        }

        public void Write(SceneObject sceneObject, GameObject gameObject)
        {
            if (sceneObject == null)
                throw new ArgumentNullException(nameof(sceneObject));

            if (gameObject == null)
                throw new ArgumentNullException(nameof(gameObject));

            SceneRenderer sceneRenderer = null;

            foreach (SceneComponent component in sceneObject.Components)
            {
                if (component is SceneRenderer rendererComponent)
                {
                    sceneRenderer = rendererComponent;
                    break;
                }
            }

            if (sceneRenderer == null)
                throw new InvalidOperationException("SceneObject does not contain a SceneRenderer component.");

            Renderer renderer = GetSingleRenderer(gameObject);

            if (!Enum.TryParse(
                    sceneRenderer.ShadowCastingMode,
                    true,
                    out ShadowCastingMode shadowCastingMode))
            {
                throw new InvalidOperationException(
                    $"Invalid ShadowCastingMode '{sceneRenderer.ShadowCastingMode}'.");
            }

            Material[] materials = new Material[sceneRenderer.MaterialIds.Count];

            for (int i = 0; i < sceneRenderer.MaterialIds.Count; i++)
            {
                string materialId = sceneRenderer.MaterialIds[i];

                if (string.IsNullOrWhiteSpace(materialId))
                {
                    materials[i] = null;
                    continue;
                }

                if (!materialsById.TryGetValue(materialId, out Material material))
                {
                    throw new InvalidOperationException(
                        $"Material definition '{materialId}' could not be resolved.");
                }

                materials[i] = material;
            }

            renderer.enabled = sceneRenderer.Enabled;
            renderer.receiveShadows = sceneRenderer.ReceiveShadows;
            renderer.shadowCastingMode = shadowCastingMode;
            renderer.sharedMaterials = materials;
        }

        private Renderer GetSingleRenderer(GameObject gameObject)
        {
            Renderer[] renderers = gameObject.GetComponents<Renderer>();

            if (renderers.Length == 0)
                throw new InvalidOperationException($"GameObject '{gameObject.name}' has no Renderer.");

            if (renderers.Length > 1)
            {
                throw new InvalidOperationException(
                    $"GameObject '{gameObject.name}' has multiple Renderer components. " +
                    "The current SceneRenderer representation supports only one Renderer per GameObject.");
            }

            return renderers[0];
        }

        private void BuildMaterialIndex()
        {
            foreach (AssetDefinition definition in assetCatalog.Assets)
            {
                if (!(definition is MaterialAssetDefinition materialDefinition))
                    continue;

                if (materialDefinition.Material == null)
                    continue;

                string materialId = materialDefinition.AssetId;

                if (string.IsNullOrWhiteSpace(materialId))
                    continue;

                if (materialsById.ContainsKey(materialId))
                {
                    throw new InvalidOperationException(
                        $"Duplicate material asset ID '{materialId}' found in AssetCatalog.");
                }

                if (materialIdsByReference.ContainsKey(materialDefinition.Material))
                {
                    throw new InvalidOperationException(
                        $"Material '{materialDefinition.Material.name}' is referenced by multiple MaterialAssetDefinitions.");
                }

                materialsById.Add(materialId, materialDefinition.Material);
                materialIdsByReference.Add(materialDefinition.Material, materialId);
            }
        }
    }
}