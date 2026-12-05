using TMPro.EditorUtilities;
using Unity.Mathematics.Geometry;
using UnityEngine;

namespace Horology
{
    public class PendulumSwing : Actuator
    {
        private float _t = 0f;

        private void Awake()
        {
            _t = Random.value * 100f;
        }
        
        void Update()
        {
            _t += Time.deltaTime * HorologyGameManager.Preferences.PendulumSpeed;
            SetPosition(Mathf.Sin(_t * 2f * Mathf.PI) / 2f + 0.5f);
        }
    }
}
