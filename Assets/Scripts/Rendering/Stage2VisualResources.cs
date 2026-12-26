using UnityEngine;

namespace AbujaRush.Rendering
{
    [CreateAssetMenu(menuName = "Abuja Rush/Stage 2 Visual Resources", fileName = "Stage2VisualResources")]
    public class Stage2VisualResources : ScriptableObject
    {
        public Shader atmosphericSky;
        public Shader wetAsphalt;
        public Shader foliageTranslucency;
        public Shader waterCaustics;
        public Shader carPaintFresnel;
        public Shader asoRock;
        public Shader volumetricFog;
    }
}
