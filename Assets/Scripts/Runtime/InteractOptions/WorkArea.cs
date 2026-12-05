using System;
using UnityEngine;

namespace Horology
{
    public class WorkArea : InteractOption
    {
        [SerializeField] private Transform _cameraLookLocation;

        private Collider _collider;

        private void Awake()
        {
            _collider = GetComponent<Collider>();
        }


        public override string Hint()
        {
            return "Fix Clock";
        }
        
        public override void Interact()
        {
            HorologyGameManager.Player.StartLookAt(this, _cameraLookLocation);
            _collider.enabled = false;
            Debug.Log("INTERACT WITH WORK AREA");
        }

        public override void InteractEnd()
        {
            _collider.enabled = true;
        }
    }
}
