using UnityEngine;

namespace Horology
{
    public class DropBox : InteractOption
    {
        public override string Hint()
        {
            return "Open Box";
        }
        
        public override void Interact()
        {
            Debug.Log("INTERACT WITH DROP BOX");
        }
    }
}
