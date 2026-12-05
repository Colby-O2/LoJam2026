using System;
using ColbyO.VNTG.Example;
using PlazmaGames.Core;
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

        public bool CanInteract => _lookState == LookAtState.NotLooking;

        private MathExt.Transform _startPosition;

        private Promise _movingPromise;
        private Promise _stopPromise;

        private LookAtState _lookState = LookAtState.NotLooking;
        private MathExt.Transform _lookAtFrom;

        private Vector2 _look = Vector2.zero;
        private float _lookAtStartTime = 0f;
        private InteractOption _interactObject = null;

        private void Awake()
        {
            _startPosition = transform;
            HorologyGameManager.Player = this;
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void Update()
        {
            _hintText.text = "";

            if (_lookState == LookAtState.NotLooking)
            {
                MouseMovement();
                HandleInteraction();
            }
            else if (_lookState == LookAtState.Looking && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                StopLookAt();
            }

            StepLookAt();
        }

        private void HandleInteraction()
        {
            Preferences prefs = HorologyGameManager.Preferences;
            int interactMask = 1 << LayerMask.NameToLayer("Interactable");

            if (Physics.SphereCast(transform.position, prefs.InteractSphereCastRadius, transform.forward, out var hit, 10f, interactMask))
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
        }

        private void MouseMovement()
        {
            Preferences prefs = HorologyGameManager.Preferences;
            Vector2 d = Mouse.current.delta.value;
            _look.x = Mathf.Clamp(_look.x + d.x * prefs.LookSpeed, prefs.SideLookMin, prefs.SideLookMax);
            _look.y = Mathf.Clamp(_look.y - d.y * prefs.LookSpeed, prefs.LookDownMin, prefs.LookUpMax);
            transform.rotation = Quaternion.AngleAxis(_look.x, Vector3.up) * Quaternion.Euler(_look.y, 0, 0);
        }

        private void StepLookAt()
        {
            if (_lookState == LookAtState.GoingTo)
            {
                float t = Mathf.Clamp01(Time.time - _lookAtStartTime);
                MathExt.Transform.Lerp(_startPosition, _lookAtFrom, t)
                    .ApplyTo(transform);

                if (t >= 1f)
                {
                    _lookState = LookAtState.Looking;
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    Promise.ResolveExisting(ref _movingPromise);
                }
            }
            else if (_lookState == LookAtState.Leaving)
            {
                float t = Mathf.Clamp01(Time.time - _lookAtStartTime);
                MathExt.Transform.Lerp(_lookAtFrom, _startPosition, t)
                    .ApplyTo(transform);

                if (t >= 1f)
                {
                    if (_interactObject)
                    {
                        _interactObject.InteractEnd();
                        _interactObject = null;
                    }

                    _lookState = LookAtState.NotLooking;
                    Promise.ResolveExisting(ref _movingPromise);
                }
            }
        }

        public Promise WaitForExit()
        {
            return Promise.CreateExisting(ref _stopPromise);
        }

        public void StopLookAt()
        {
            if (_lookState != LookAtState.Looking) return;

            _lookState = LookAtState.Leaving;
            _lookAtStartTime = Time.time;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            Promise.ResolveExisting(ref _stopPromise);
        }

        public Promise StartLookAt(InteractOption obj, MathExt.Transform position)
        {
            if (_lookState != LookAtState.NotLooking) return null;
            StartLookAt(position);
            _interactObject = obj;
            return Promise.CreateExisting(ref _movingPromise);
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