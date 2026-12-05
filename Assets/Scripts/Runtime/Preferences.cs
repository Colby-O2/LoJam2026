using UnityEngine;


namespace Horology
{
    [CreateAssetMenu(fileName = "DefaultPreferences", menuName = "Horology/Preferences")]
    public class Preferences : ScriptableObject
    {
        public Texture2D Cursor;
        public float PendulumSpeed = 0.5f;
        public float VisualTimeScale = 100.0f;
    }
}