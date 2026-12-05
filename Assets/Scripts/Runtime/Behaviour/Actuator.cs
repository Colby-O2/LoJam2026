using UnityEngine;

namespace Horology
{
    public class Actuator : MonoBehaviour
    {
        [SerializeField] private Vector3 _min;
        [SerializeField] private Vector3 _max;
        

        public void SetPosition(float percent)
        {
            transform.localEulerAngles = Vector3.LerpUnclamped(_min, _max, percent);
        }
    }
}
