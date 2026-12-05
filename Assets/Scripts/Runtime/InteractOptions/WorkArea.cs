using UnityEngine;

namespace Horology
{
    public class WorkArea : InteractOption
    {
        public override string Hint()
        {
            return "Fix Clock";
        }
        
        public override void Interact()
        {
            Debug.Log("INTERACT WITH WORK AREA");
        }
    }
}
