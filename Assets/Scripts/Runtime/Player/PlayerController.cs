using System;
using ColbyO.VNTG.Example;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Horology
{
    public class PlayerController : MonoBehaviour
    {
        private enum LookAtState
        {
            NotLooking,
            GoingTo,
            Looking,
            Leaving,
        }
        
        [SerializeField] private TMPro.TMP_Text _hintText;
        
        private MathExt.Transform _startPosition;

        private LookAtState _lookState = LookAtState.NotLooking;
        private MathExt.Transform _lookAtFrom;
        
        private Vector2 _look = new Vector2(0, 0);
        private float _lookAtStartTime = 0;
        private InteractOption _interactObject = null;

        void Awake()
        {
            _startPosition = transform;
            HorologyGameManager.Player = this;
        }

        void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        
        void Update()
        {
            if (_lookState == LookAtState.NotLooking) MouseMovement();
            
            Preferences prefs = HorologyGameManager.Preferences;
            _hintText.text = "";
            if (Physics.SphereCast(transform.position, prefs.InteractSphereCastRadius, transform.forward, out var hit, 10, 1 << LayerMask.NameToLayer("Interactable")))
            {
                if (hit.transform.TryGetComponent(out InteractOption opt))
                {
                    if (Mouse.current.leftButton.wasPressedThisFrame)
                    {
                        opt.Interact();
                    }
                    else
                    {
                        _hintText.text = opt.Hint();
                    }
                }
            }

            if (_lookState == LookAtState.Looking && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                StopLookAt();
            }
            
            StepLookAt();
        }

        private void MouseMovement()
        {
            Preferences prefs = HorologyGameManager.Preferences;
            Vector2 d = Mouse.current.delta.value;
            _look.x += d.x * prefs.LookSpeed;
            _look.y -= d.y * prefs.LookSpeed;

            if (_look.x < prefs.SideLookMin) _look.x = prefs.SideLookMin;
            if (_look.x > prefs.SideLookMax) _look.x = prefs.SideLookMax;
            if (_look.y < prefs.LookDownMin) _look.y = prefs.LookDownMin;
            if (_look.y > prefs.LookUpMax) _look.y = prefs.LookUpMax;
            transform.rotation = Quaternion.AngleAxis(_look.x, Vector3.up) * Quaternion.Euler(_look.y, 0, 0);
        }

        private void StepLookAt()
        {
            if (_lookState == LookAtState.GoingTo)
            {
                float t = Time.time - _lookAtStartTime;
                if (t > 1) t = 1;
                MathExt.Transform.Lerp(_startPosition, _lookAtFrom, t)
                    .ApplyTo(transform);
                if (t >= 1)
                {
                    _lookState = LookAtState.Looking;
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    
                }
            }

            if (_lookState == LookAtState.Leaving)
            {
                float t = Time.time - _lookAtStartTime;
                if (t > 1) t = 1;
                MathExt.Transform.Lerp(_lookAtFrom, _startPosition, t)
                    .ApplyTo(transform);
                if (t >= 1)
                {
                    _lookState = LookAtState.NotLooking;
                }
            }
        }

        public void StopLookAt()
        {
            if (_lookState != LookAtState.Looking) return;
            _lookState = LookAtState.Leaving;
            _lookAtStartTime = Time.time;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (_interactObject)
            {
                _interactObject.InteractEnd();
                _interactObject = null;
            }
        }
        
        public void StartLookAt(InteractOption obj, MathExt.Transform position)
        {
            if (_lookState != LookAtState.NotLooking) return;
            StartLookAt(position);
            _interactObject = obj;
        }

        public void StartLookAt(MathExt.Transform position)
        {
            if (_lookState != LookAtState.NotLooking) return;
            _interactObject = null;
            _startPosition = transform;
            _lookState = LookAtState.GoingTo;
            _lookAtFrom = position;
            _lookAtStartTime = Time.time;
        }
    }
}
