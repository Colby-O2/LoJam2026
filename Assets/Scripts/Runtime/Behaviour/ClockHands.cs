using UnityEngine;

namespace Horology
{
    public class ClockHands : MonoBehaviour
    {
        [SerializeField] private Actuator _hourHand;
        [SerializeField] private Actuator _minuteHand;
        [SerializeField] private Actuator _secondHand;
        
        [SerializeField] private float _t = 0f;
        
        void Update()
        {
            _t += Time.deltaTime * HorologyGameManager.VisualTimeScale * HorologyGameManager.Preferences.VisualTimeScale;
            _hourHand.SetPosition((_t / 60f / 60f) % 1f);
            _minuteHand.SetPosition((_t / 60f) % 1f);
            _secondHand.SetPosition((_t) % 1f);
        }
    }
}
