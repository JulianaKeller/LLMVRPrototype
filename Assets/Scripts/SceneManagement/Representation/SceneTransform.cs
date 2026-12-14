using System;

namespace LLMVRPrototype.SceneGeneration.SceneRepresentation
{
    /// <summary>
    /// Stores a SceneObject's local transform.
    /// </summary>
    [Serializable]
    public class SceneTransform
    {
        public Vector3Data Position = new Vector3Data();
        public QuaternionData Rotation = new QuaternionData();
        public Vector3Data Scale = new Vector3Data(1f, 1f, 1f);
        // World-space values should be calculated from the hierarchy when needed

        public SceneTransform()
        {
        }

        public SceneTransform(Vector3Data position, QuaternionData rotation, Vector3Data scale)
        {
            Position = position;
            Rotation = rotation;
            Scale = scale;
        }
    }
}