using UnityEngine;

namespace Horology
{
    public class SpookAlarm : InteractOption
    {
        private WatchController _watchController;

        private void Awake()
        {
            if (_watchController != null)
            {
                _watchController = WatchBuilder.BuildWatch(
                    HorologyGameManager.Preferences.SpookWatchConfig,
                    transform,
                    HorologyGameManager.Preferences.WatchAudioProfile
                ).GetComponent<WatchController>();
            }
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
