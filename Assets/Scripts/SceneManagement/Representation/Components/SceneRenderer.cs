using System;
using System.Collections.Generic;

namespace LLMVRPrototype.SceneGeneration.SceneRepresentation
{
    /// <summary>
    /// Represents the relevant data of a Unity Renderer.
    /// </summary>
    [Serializable]
    public class SceneRenderer : SceneComponent
    {
        public bool Enabled = true;
        public bool ReceiveShadows = true;
        public string ShadowCastingMode = "On";
        public List<string> MaterialIds = new List<string>(); // stores references to materials through the asset database rather than Unity material references

        public SceneRenderer() : base("renderer")
        {
        }
    }
}