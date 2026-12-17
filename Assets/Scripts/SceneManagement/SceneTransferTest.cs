using LLMVRPrototype.SceneGeneration.SceneRepresentation;
using LLMVRPrototype.SceneGeneration.UnityIntegration;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace LLMVRPrototype
{
    public class SceneTransferTest : MonoBehaviour
    {
        public enum Scenario
        {
            NoChange,
            ModifyTransform,
            CreateObject,
            ForceFailure
        }

        [SerializeField] private Scenario scenario = Scenario.NoChange;
        [SerializeField] private float positionOffset = 1f;
        [SerializeField] private float executionDelay = 1f;

        private bool hasExecuted;

        private void Start()
        {
            Invoke(nameof(ExecuteScenario), executionDelay);
        }

        private void ExecuteScenario()
        {
            if (hasExecuted)
                return;

            hasExecuted = true;

            SceneState state = SceneStateSession.CurrentState;

            if (state == null)
            {
                Debug.LogError("[SceneTransferTest] No active SceneState. Check that PlayModeSceneTransfer initialized the runtime session.");
                return;
            }

            switch (scenario)
            {
                case Scenario.NoChange:
                    Debug.Log("[SceneTransferTest] No changes made.");
                    break;

                case Scenario.ModifyTransform:
                    ModifyTransform(state);
                    break;

                case Scenario.CreateObject:
                    CreateObject(state);
                    break;

                case Scenario.ForceFailure:
                    ForceFailure(state);
                    break;
            }
        }

        private void ModifyTransform(SceneState state)
        {
            if (state.Objects == null || state.Objects.Count == 0)
            {
                Debug.LogError("[SceneTransferTest] There are no represented objects to modify.");
                return;
            }

            SceneObject target = state.Objects[0];

            if (target.Transform == null || target.Transform.Position == null)
            {
                Debug.LogError("[SceneTransferTest] The target object has no valid transform.");
                return;
            }

            target.Transform.Position.X += positionOffset;

            Debug.Log($"[SceneTransferTest] Modified position of '{target.Name}'. New X: {target.Transform.Position.X}");
        }

        private void CreateObject(SceneState state)
        {
            if (state.Objects == null || state.Objects.Count == 0)
            {
                Debug.LogError("[SceneTransferTest] There are no represented objects to use as a prefab source.");
                return;
            }

            SceneObject source = state.Objects[0];

            if (source.Transform == null || source.Transform.Position == null || source.Transform.Rotation == null || source.Transform.Scale == null)
            {
                Debug.LogError("[SceneTransferTest] The source object has an invalid transform.");
                return;
            }

            SceneObject created = new SceneObject(source.DefinitionId, source.Name + "_Generated")
            {
                InstanceId = Guid.NewGuid().ToString("N"),
                ParentInstanceId = source.ParentInstanceId,
                Active = true,
                Transform = new SceneTransform
                {
                    Position = new Vector3Data(
                        source.Transform.Position.X + positionOffset,
                        source.Transform.Position.Y,
                        source.Transform.Position.Z),
                    Rotation = new QuaternionData(
                        source.Transform.Rotation.X,
                        source.Transform.Rotation.Y,
                        source.Transform.Rotation.Z,
                        source.Transform.Rotation.W),
                    Scale = new Vector3Data(
                        source.Transform.Scale.X,
                        source.Transform.Scale.Y,
                        source.Transform.Scale.Z)
                },
                Components = source.Components != null
                    ? new List<SceneComponent>(source.Components)
                    : new List<SceneComponent>()
            };

            state.Objects.Add(created);

            Debug.Log($"[SceneTransferTest] Added '{created.Name}' to SceneState. Instance ID: {created.InstanceId}");
        }

        private void ForceFailure(SceneState state)
        {
            if (state.Objects == null || state.Objects.Count == 0)
            {
                Debug.LogError("[SceneTransferTest] There are no represented objects to modify.");
                return;
            }

            state.Objects[0].DefinitionId = "INVALID_DEFINITION_ID";

            Debug.LogWarning("[SceneTransferTest] Assigned an invalid DefinitionId. Edit Mode synchronization should fail and preserve the pending state.");
        }
    }
}
