using UnityEngine;

namespace Horology
{
    [ExecuteAlways]
    public class SpookAlarm : InteractOption
    {
        private WatchController _watchController;
        
        private void Awake()
        {
            if (_watchController != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_watchController.gameObject);
                }
                else
                {
                    DestroyImmediate(_watchController.gameObject);
                }
            }
            
            _watchController = WatchBuilder.BuildWatch(
                HorologyGameManager.Preferences.SpookWatchConfig,
                transform,
                HorologyGameManager.Preferences.WatchAudioProfile
            ).GetComponent<WatchController>();
        }
        
        public override string Hint()
        {
            return "Pickup Alarm";
        }
        
        public override void Interact()
        {
            Debug.Log("INTERACT WITH ALARM");
        }
    }
}
