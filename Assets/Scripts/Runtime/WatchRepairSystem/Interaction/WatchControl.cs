using System;
using UnityEngine;

namespace Horology
{
    public class WatchControl : MonoBehaviour
    {
        public string ControlId { get; set; } = string.Empty;

        public bool BlocksPartToggle { get; set; } = true;
        public Func<bool> IsActive { get; set; } = () => true;
        public Func<bool> CanInteract { get; set; } = () => true;

        public Action OnLeftClick { get; set; }
        public Action OnRightClick { get; set; }
        public Action<float> OnScroll { get; set; }

        private bool _hasPressAnim;
        private Vector3 _restPos;
        private Vector3 _pressDir;
        private float _pressTravel;
        private float _pressT;

        public void ConfigurePressAnimation(Vector3 restPos, Vector3 pressDir, float travel = 0.14f)
        {
            _hasPressAnim = true;
            _restPos = restPos;
            _pressDir = pressDir;
            _pressTravel = travel;
        }

        public void TriggerPress()
        {
            if (_hasPressAnim) _pressT = 1.0f;
        }

        private void Update()
        {
            if (!_hasPressAnim || _pressT <= 0.0f) return;

            _pressT = Mathf.Max(0.0f, _pressT - Time.deltaTime * 7.0f);
            float depth = Mathf.Sin(_pressT * Mathf.PI) * _pressTravel;
            transform.localPosition = _restPos + _pressDir * depth;
        }
    }
}