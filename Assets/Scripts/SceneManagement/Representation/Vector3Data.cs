using System;

namespace LLMVRPrototype.SceneGeneration.SceneRepresentation
{
    /// <summary>
    /// A Unity-independent representation of a three-dimensional vector.
    /// </summary>
    [Serializable]
    public class Vector3Data
    {
        public float X;
        public float Y;
        public float Z;

        // Conversion to and from Unity's Vector3 should happen in the synchronization layer, not in this class.

        public Vector3Data()
        {
        }

        public Vector3Data(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }
}