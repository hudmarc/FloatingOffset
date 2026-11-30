using UnityEngine;
using UnityEngine.SceneManagement;

// UNITY ONLY
namespace FloatingOffset.Runtime
{
    public class OffsetBehaviour : MonoBehaviour
    {
        public static OffsetManager manager => OffsetManager.Manager;
    }
}