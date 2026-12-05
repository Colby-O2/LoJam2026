using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Horology
{
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] private TMPro.TMP_Text _hintText;
        private Vector2 _look = new Vector2(0, 0);

        void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        
        void Update()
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
        }
    }
}
