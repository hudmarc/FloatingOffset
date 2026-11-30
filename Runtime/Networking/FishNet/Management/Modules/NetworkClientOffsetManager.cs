using FishNet;
using FloatingOffset.Runtime.Example.Types;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FloatingOffset.Runtime
{
    // UNITY ONLY
    public class NetworkClientOffsetManager
    {
        private Offsetter offsetter;
        private bool logging;
        private LocalUniverseState<Scene> localOffsetState;
        private OffsettableRegistry<Scene> offsettableRegistry;

        public NetworkClientOffsetManager(bool logging, LocalUniverseState<Scene> localOffsetState, OffsettableRegistry<Scene> offsettableRegistry, Offsetter offsetter)
        {
            this.logging = logging;
            this.localOffsetState = localOffsetState;
            this.offsettableRegistry = offsettableRegistry;
            this.offsetter = offsetter;
            if (logging)
                UnityEngine.Debug.Log("(Client) Instantiated NetworkClientOffsetManager");
        }

        public void OffsetClient(ReceiveOffsetBroadcast msg)
        {
            var new_offset = new Vector3d(msg.OffsetX, msg.OffsetY, msg.OffsetZ);
            if (logging)
                Debug.Log($"({InstanceFinder.TimeManager.Tick}) OFFSET CLIENT: [Local Scene]\n{localOffsetState.current_offset}->{new_offset} ]");

            offsetter.Offset(localOffsetState.current_offset, new_offset, msg.ViewNob.gameObject.scene, offsettableRegistry);

            localOffsetState.current_offset = new_offset;
        }
    }
}
