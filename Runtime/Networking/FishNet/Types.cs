using FishNet.Broadcast;
using FishNet.Object;

// UNITY, FISH-NET ONLY
namespace FloatingOffset.Runtime.Example
{
    namespace Types
    {
        public struct ReceiveOffsetBroadcast : IBroadcast
        {
            public double OffsetX, OffsetY, OffsetZ;
            public NetworkObject ViewNob;
            public uint Tick;
        }
    }
}
