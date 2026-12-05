using System;
using UnityEngine;

namespace Horology
{
    public class WorkArea : InteractOption
    {
        [SerializeField] private Transform _cameraLookLocation;
        [SerializeField] private WatchWorkbench _watchWorkbench;

        private bool _blockInteract = false;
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
            if (_blockInteract || !HorologyGameManager.Player.CanInteract) return;

            var movePromise = HorologyGameManager.Player.StartLookAt(this, _cameraLookLocation);
            if (movePromise == null) return;

            _blockInteract = true;
            _collider.enabled = false;

            movePromise.Then(_ =>
            {
                _watchWorkbench.EnableInput();
            });

            HorologyGameManager.Player.WaitForExit().Then(_ =>
            {
                _watchWorkbench.DisableInput();
            });

            Debug.Log("INTERACT WITH WORK AREA");
        }

        public override void InteractEnd()
        {
            _blockInteract = false;
            _collider.enabled = true;
        }
    }
}