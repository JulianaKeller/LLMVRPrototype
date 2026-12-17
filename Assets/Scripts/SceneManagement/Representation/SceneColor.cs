using System;

namespace LLMVRPrototype.SceneGeneration.SceneRepresentation
{
    [Serializable]
    public class SceneColor
    {
        public float R = 1f;
        public float G = 1f;
        public float B = 1f;
        public float A = 1f;

        public SceneColor() { }

        public SceneColor(float r, float g, float b, float a = 1f)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }
    }
}