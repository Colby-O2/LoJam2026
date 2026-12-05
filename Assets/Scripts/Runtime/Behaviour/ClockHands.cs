using UnityEngine;

namespace Horology
{
    public class ClockHands : MonoBehaviour
    {
        [SerializeField] private Actuator _hourHand;
        [SerializeField] private Actuator _minuteHand;
        [SerializeField] private Actuator _secondHand;
        
        [SerializeField] private float _t = 0f;
        
        private float _randHour;
        private float _randMinute;
        private float _randSecond;

        private void Awake()
        {
            _randHour = Random.value;
            _randMinute = Random.value;
            _randSecond = Random.value;
        }
        
        private void Update()
        {
            _t += Time.deltaTime * HorologyGameManager.VisualTimeScale * HorologyGameManager.Preferences.VisualTimeScale;
            _hourHand.SetPosition((_t / 60f / 60f + _randHour) % 1f);
            _minuteHand.SetPosition((_t / 60f + _randMinute) % 1f);
            _secondHand.SetPosition((_t + _randSecond) % 1f);
        }
    }
}
