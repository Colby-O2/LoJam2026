using UnityEngine;

namespace Horology
{
    public class InteractOption : MonoBehaviour
    {
        public virtual string Hint()
        {
            return "Interact";
        }
        public virtual void Interact()
        {
            
        }
        public virtual void InteractEnd()
        {
            
        }
    }
}