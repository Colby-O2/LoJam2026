using UnityEngine;

namespace Horology
{
    public class Printer : InteractOption
    {
        public override string Hint()
        {
            return "Read Order";
        }
        
        public override void Interact()
        {
            Debug.Log("INTERACT WITH PRINTER");
        }
    }
}
