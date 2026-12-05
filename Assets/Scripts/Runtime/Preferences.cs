using UnityEngine;


namespace Horology
{
    [CreateAssetMenu(fileName = "DefaultPreferences", menuName = "Horology/Preferences")]
    public class Preferences : ScriptableObject
    {
        public Texture2D Cursor;
        public float PendulumSpeed = 0.5f;
        public float VisualTimeScale = 100.0f;
        public float LookSpeed = 1.0f;
        public float SideLookMin = 90;
        public int SideLookMax = 270;
        public float LookDownMin = 60;
        public float LookUpMax = -60;
        public float InteractSphereCastRadius = 0.4f;
        public WatchConfigSO SpookWatchConfig;
        public WatchAudioProfileSO WatchAudioProfile;
    }
}