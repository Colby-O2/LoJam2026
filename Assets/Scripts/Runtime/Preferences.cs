using UnityEngine;


namespace Horology
{
    [CreateAssetMenu(fileName = "DefaultPreferences", menuName = "Horology/Preferences")]
    public class Preferences : ScriptableObject
    {
        public Texture2D Cursor;
    }
}