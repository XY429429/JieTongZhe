using UnityEngine;

namespace JT
{

    [DefaultExecutionOrder(-1000)]
    public class InputDriver : MonoBehaviour
    {
        void Update() { JTInput.Tick(); }
    }
}
