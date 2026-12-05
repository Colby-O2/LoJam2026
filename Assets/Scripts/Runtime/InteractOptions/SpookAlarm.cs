using PlazmaGames.Math;
using UnityEngine;

namespace Horology
{
    public class SpookAlarm : InteractOption
    {
        private WatchController _watchController;

        private void Awake()
        {
            _watchController = WatchBuilder.BuildWatch(
                HorologyGameManager.Preferences.SpookWatchConfig,
                transform,
                HorologyGameManager.Preferences.WatchAudioProfile
            ).GetComponent<WatchController>();
            _watchController.SetManualDamage("AlarmSetCrown", PartDamageKind.LooseMechanism);
            _watchController.SetManualDamage("AlarmReleaseLever", PartDamageKind.LooseMechanism);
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
