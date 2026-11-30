using System.Collections;
using System.Linq;
using FishNet;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting;
using FloatingOffset.Runtime.Example.Types;
using FloatingOffset.Runtime.Types;
using UnityEngine;
using UnityEngine.SceneManagement;

// UNITY, FISH-NET ONLY
namespace FloatingOffset.Runtime.Example
{
    /// <summary>
    /// Bootstraps the Offset System for use with the FishNet networking library.
    /// </summary>
    public class FishNetOffsetManager : OffsetManager
    {
        #region Fields
        [SerializeField]
        private OffsetConfiguration configuration = new OffsetConfiguration();
        #endregion

        #region Components
        /// <summary>
        /// (Server/Client) Stored reference to the FishNet network manager.
        /// </summary>
        private NetworkManager networkManager;
        /// <summary>
        /// (Server/Client) Handles scene offsetting.
        /// </summary>
        [SerializeField]
        private Offsetter offsetter;
        #endregion

        #region Plain C# Classes
        /// <summary>
        /// (Server) The OffsetProcessor used for calculating offsets. [Formerly called OffsetServer]
        /// </summary>
        private OffsetProcessor<Scene> server;
        /// <summary>
        /// (Host/Client) Keeps track of the local offset of the MainView's scene.
        /// </summary>
        private LocalUniverseState<Scene> localOffsetState;
        /// <summary>
        /// (Server) Tracks the state of all offset scenes on the server.
        /// </summary>
        private EngineUniverseState<Scene> serverOffsetSceneState;
        /// <summary>
        /// (Server/Client) Tracks registered offsettables and associates them to scenes.
        /// </summary>
        private OffsettableRegistry<Scene> offsettableRegistry;
        /// <summary>
        /// (Server/Client) Tracks registered views and associates them to scenes.
        /// </summary>
        private OffsetViewRegistry<Scene> offsetViewRegistry;
        /// <summary>
        /// (Server) Handles server-side networking functionality.
        /// </summary>
        private NetworkServerOffsetManager networkServerOffsetManager;
        /// <summary>
        /// (Client) Handles client-side networking functionality.
        /// </summary>
        private NetworkClientOffsetManager networkClientOffsetManager;
        #endregion

        private bool initialized;

        void Awake()
        {

            this.localOffsetState = new LocalUniverseState<Scene>();

            if (configuration.logging)
                Debug.Log("(Host/Client) Instantiated LocalOffsetState");

            this.offsettableRegistry = new OffsettableRegistry<Scene>(configuration.logging);



            this.offsetViewRegistry = new OffsetViewRegistry<Scene>(localOffsetState, configuration.logging);



            if (offsetter == null)
                if (gameObject.TryGetComponent(out Offsetter offsetter))
                    this.offsetter = offsetter;
                else
                    this.offsetter = gameObject.AddComponent<Offsetter>();

            if (TryGetComponent(out networkManager))
            {
                networkManager.TimeManager.SetPhysicsMode(FishNet.Managing.Timing.PhysicsMode.TimeManager);
                networkManager.ServerManager.OnServerConnectionState += OnServerStateChange;
                networkManager.ClientManager.OnClientConnectionState += OnClientStateChange;
            }

            RegisterManagerSingleton(this); //this way clients can still query their real offsets
        }
        // Called on server
        private void OnServerStateChange(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started)
            {
                if (configuration.logging)
                    Debug.Log("Initialized universe");

                serverOffsetSceneState = new EngineUniverseState<Scene>();

                networkServerOffsetManager = new NetworkServerOffsetManager(serverOffsetSceneState, offsettableRegistry, networkManager, offsetter, localOffsetState, configuration.logging);

                this.server = new OffsetProcessor<Scene>(networkServerOffsetManager, configuration.MinimumJoinDistance, configuration.MaxScenes, configuration.Hysteresis);

                networkServerOffsetManager.RegisterOffsetProcessor(this.server);


                networkManager.TimeManager.OnPreTick += networkServerOffsetManager.Process;
                networkManager.TimeManager.OnPrePhysicsSimulation += networkServerOffsetManager.PhysicsTick;
                InstanceFinder.SceneManager.OnLoadEnd += networkServerOffsetManager.OnLoadEnd;

                offsetViewRegistry.RegisterServer(server);

                if (configuration.logging)
                    Debug.Log("Offset server initialized as server");

                OnOffsetProcessorStateChange?.Invoke(true); // Initialized as server
            }
            else if (args.ConnectionState == LocalConnectionState.Stopping)
            {
                networkManager.TimeManager.OnPreTick -= networkServerOffsetManager.Process;
                networkManager.TimeManager.OnPrePhysicsSimulation -= networkServerOffsetManager.PhysicsTick;
                InstanceFinder.SceneManager.OnLoadEnd -= networkServerOffsetManager.OnLoadEnd;
            }

            initialized = true;
        }
        // Called on server and client
        private void OnClientStateChange(ClientConnectionStateArgs args)
        {
            // Called on client only
            if (args.ConnectionState == LocalConnectionState.Started && networkServerOffsetManager == null)
            {
                networkClientOffsetManager = new NetworkClientOffsetManager(configuration.logging, localOffsetState, offsettableRegistry, offsetter);
                networkManager.ClientManager.RegisterBroadcast<ReceiveOffsetBroadcast>(OnClientReceivedOffset);
                OnOffsetProcessorStateChange?.Invoke(false); // Initialized as client
            }
            else if (args.ConnectionState == LocalConnectionState.Stopping && networkServerOffsetManager == null)
            {
                networkManager.ClientManager.UnregisterBroadcast<ReceiveOffsetBroadcast>(OnClientReceivedOffset);
            }

            initialized = true;
        }
        // client-side
        public void OnClientReceivedOffset(ReceiveOffsetBroadcast msg, Channel channel)
        {
            networkClientOffsetManager.OffsetClient(msg);
            if (msg.Tick == 0)
                OnInitialOffset?.Invoke();
        }
        void OnDestroy()
        {
            networkManager.ServerManager.OnServerConnectionState -= OnServerStateChange;
            networkManager.ClientManager.OnClientConnectionState -= OnClientStateChange;
            networkManager.TimeManager.OnPreTick -= networkServerOffsetManager.Process;
            networkManager.TimeManager.OnPrePhysicsSimulation -= networkServerOffsetManager.PhysicsTick;
            InstanceFinder.SceneManager.OnLoadEnd -= networkServerOffsetManager.OnLoadEnd;
        }

        /// <summary>
        /// Called immediately before RegisterView is called.
        /// </summary>
        public void SetupViewBeforeRegister(IOffsetObject<Scene> view)
        {
            GameObject go = ((MonoBehaviour)view).gameObject;
            var nob = go.GetComponent<NetworkObject>();

            if (nob != null && !nob.IsOwner)
            {
                Vector3d initial_offset = serverOffsetSceneState.GetOffset(go.scene);

                StartCoroutine(SendInitialOffsetWhenReady(nob, initial_offset));
            }
        }

        private IEnumerator SendInitialOffsetWhenReady(NetworkObject nob, Vector3d initial_offset)
        {
            int timeout = 240;
            while (!nob.Owner.IsActive && timeout > 0)
            {
                yield return null;
                timeout--;
            }
            if (nob.Owner.IsLocalClient || !nob.Owner.IsValid)
                yield break;

            if (timeout < 1 && configuration.logging)
                Debug.LogWarning("Network object owner did not resolve within 240 ticks, initial scene offset may be incorrect.");

            ReceiveOffsetBroadcast responseMsg = new ReceiveOffsetBroadcast
            {
                OffsetX = initial_offset.x,
                OffsetY = initial_offset.y,
                OffsetZ = initial_offset.z,
                ViewNob = nob,
                Tick = 0
            };
            if (configuration.logging)
                Debug.Log($"({InstanceFinder.TimeManager.Tick}) Sending initial offset {initial_offset} to client {nob.Owner}");

            nob.Owner.Broadcast(responseMsg);

            OnInitialOffset?.Invoke();
        }

        public override Scene[] GetScenes() => server == null ? new Scene[] { localOffsetState.MainView.GetSceneKey() } : serverOffsetSceneState.offsetScenes.ToArray();

        public override float GetCalculatedSceneRadius(Scene scene) => server.GetRadius(server.GetSceneOffset(scene));
        public override Vector3d GetCalculatedOffset(Scene scene) => server.GetSceneOffset(scene);

        public override Scene GetLocalScene() => localOffsetState.GetMainSceneKey();
        public override OffsetConfiguration GetOffsetConfiguration() => configuration;


        public override void TeleportTo(OffsetView view, Vector3d position)
        {
            if (!server.TryTeleportTo(view, position))
                Debug.LogWarning("The view being teleported is not in a known OffsetScene. It will be teleported as though from (0,0,0).");
        }

        public override Vector3d GetActualOffset(Scene scene) => server == null ? localOffsetState.current_offset : serverOffsetSceneState.GetOffset(scene);
        public override void RegisterKeyed(ISceneKeyedObject<Scene> offsettable, bool ignore = false) => offsettableRegistry.RegisterOffsettable(offsettable, ignore);
        public override void UnregisterKeyed(ISceneKeyedObject<Scene> offsettable) => offsettableRegistry.UnregisterKeyedObject(offsettable);
        public override void RegisterView(OffsetView view)
        {
            bool isLocalPlayer = view.TryGetComponent(out NetworkObject nob) && nob.ClientManager.Connection != null && nob.OwnerId == nob.ClientManager.Connection.ClientId;

            if (Manager.IsLogging())
                Debug.Log($"{view.gameObject.name} is owner: {isLocalPlayer} spawned: {nob.IsSpawned} owner: {nob.IsOwner} ownerID: {nob.OwnerId}");

            if (server != null)
                SetupViewBeforeRegister(view);

            offsetViewRegistry.RegisterView(view, isLocalPlayer);
        }
        public override void UnregisterView(OffsetView offsetView) => offsetViewRegistry.UnregisterView(offsetView);
        public override bool HasScene(Scene scene) => serverOffsetSceneState != null ? serverOffsetSceneState.HasScene(scene) : localOffsetState.GetMainSceneKey() == scene;
        public override bool IsServerActive() => server != null;
        public override bool IsLogging() => configuration.logging;
        public override int OffsettableCount() => offsettableRegistry.Count;
        public override int CountRegisteredViews() => offsetViewRegistry.CountRegisteredViews();
        public override int CountActualViews() => offsetViewRegistry.CountViews();

        public override Scene GetCalculatedNearbyScene(Vector3d position) => server.GetNearbyScene(position);

        public override bool IsInitialized() => initialized;
    }
}