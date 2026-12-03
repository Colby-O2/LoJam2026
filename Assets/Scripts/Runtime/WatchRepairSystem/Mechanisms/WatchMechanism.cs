using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public abstract class WatchMechanism : MonoBehaviour
    {
        protected WatchController Controller { get; private set; }
        protected WatchSimulation Sim => Controller.Sim;
        protected WatchAudio Audio => Controller.Audio;

        public void BindController(WatchController controller)
        {
            Controller = controller;
        }

        public virtual void OnSlotStateChanged(WatchSlot slot, WatchPart part, bool isRemoved) { }

        protected static bool IsGearChainIntact(IReadOnlyList<WatchSlot> slots, out string missingSlotName)
        {
            missingSlotName = null;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] != null && !slots[i].IsFunctional)
                {
                    missingSlotName = slots[i].SlotName;
                    return false;
                }
            }
            return true;
        }

        protected static void StepLinkageAnimation(
            WatchSlot slot,
            Vector3 pushDir,
            ref float pressT,
            float travel,
            float dt)
        {
            if (slot == null || !slot.IsOccupied) return;

            if (pressT > 0.0f)
            {
                pressT = Mathf.Max(0.0f, pressT - dt * 7.0f);
                float depth = Mathf.Sin(pressT * Mathf.PI) * travel;
                slot.SetInstalledOffset(pushDir * depth);
            }
            else
            {
                slot.SetInstalledOffset(Vector3.zero);
            }
        }
    }
}