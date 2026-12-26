using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
using Game.Constants;
using Game.Interfaces;
using Game.Behaviours.Players;
using Game.Behaviours.Platforms;
using Game.Behaviours.Colliders;
using Game.UI;
using Game.Utility;

namespace Game.Behaviours.Managers {
    public class TwoPlayerLevel : NetworkBehaviour, ILevel {

        [SerializeField] private PlatformMultiplayer platformMultiplayerPrefab;
        [SerializeField] private PlayerMultiplayer playerMultiplayerPrefab;
        [SerializeField] private SingleplayerCanvas singleplayerCanvasPrefab;
        [SerializeField] private KillCollider killColliderPrefab;
        [SerializeField] private BorderManager borderPrefab;

        private BorderManager borders;
        private SingleplayerCanvas gui;
        
        private Dictionary<int, PlatformMultiplayer> platforms;
        private List<PlayerMultiplayer> players;
        private byte numPlayers;
        
        private float highestPlatform;
        
        private ushort platformIndex = 0;
        
        public override void OnNetworkSpawn() {
            base.OnNetworkSpawn();
            InitializeClient();
            InitializeServer();
        }

        private void InitializeClient() {
            if (!IsClient) return;
            
            InitializeGui();
        }

        private void InitializeServer() {
            if (!IsServer) return;
            
            NetworkManager.OnClientConnectedCallback += OnClientConnected;
        }

        public override void OnNetworkDespawn() {
            if (NetworkManager == null) return;

            NetworkManager.OnClientConnectedCallback -= OnClientConnected;
        }

        private void OnClientConnected(ulong clientId) {
            if (NetworkManager.Singleton.ConnectedClients.Count < 2) return;
            
            InitializeKillCollider();
            InitializeBorders();
            
            platforms = new Dictionary<int, PlatformMultiplayer>();
            players = new List<PlayerMultiplayer>();
            numPlayers = 2;
            highestPlatform = -1f;
            InstantiatePlatform();
            float playerStartPosX = platforms[0].transform.position.x;
            foreach (ulong clientID in NetworkManager.Singleton.ConnectedClientsIds) {
                PlayerMultiplayer player = PlayerMultiplayer.Create(playerMultiplayerPrefab, new Vector2(playerStartPosX, Level.PLAYER_START_Y), this, clientID);
                players.Add(player);
            }
            StartCoroutine(UpdateEverySecond());
        }
        
        private void InitializeGui() {
            gui = SingleplayerCanvas.Create(singleplayerCanvasPrefab);
        }

        private void InitializeKillCollider() {
            KillCollider.Create(killColliderPrefab, true);
        }

        private void InitializeBorders() {
            borders = BorderManager.Create(borderPrefab, true);
        }
        
        private IEnumerator UpdateEverySecond() {
            while (true) {
                UpdateBorders();
                UpdatePlatforms();
                yield return new WaitForSeconds(1);
            }
        }
        
        private void UpdateBorders() {
            float minY = float.MaxValue;
            float maxY = float.MinValue;
            foreach (var player in FindObjectsByType<PlayerMultiplayer>(FindObjectsSortMode.None)) {
                float playerY = player.transform.position.y;
                if (playerY < minY) minY = playerY;
                if (playerY > maxY) maxY = playerY;
            }

            float averageHeight = (minY + maxY) / 2;
            borders.UpdateTransform(averageHeight, maxY - minY);
        }
        
        private void UpdatePlatforms() {
            float highestCircle = float.MinValue;
            float lowestCircle = float.MaxValue;
            foreach (PlayerMultiplayer player in players) {
                if (player.transform.position.y > highestCircle) {
                    highestCircle = player.transform.position.y;
                }

                if (player.transform.position.y < lowestCircle) {
                    lowestCircle = player.transform.position.y;
                }
            }

            while (highestCircle + 15f > highestPlatform) {
                InstantiatePlatform();
            }

            for (int i = platforms.Count - 1; i >= 0; i--) {
                PlatformMultiplayer platform = platforms[i];
                if (lowestCircle - platform.transform.position.y > Level.MAX_DIFFERENCE) {
                    platforms.Remove(platform.Index);
                    platform.NetworkObject.Despawn();
                }
            }
        }
        
        private void InstantiatePlatform() {
            highestPlatform += Level.DISTANCE_BETWEEN_PLATFORMS;
            PlatformMultiplayer platform = PlatformMultiplayer.Create(platformMultiplayerPrefab, new Vector2(Random.Range(-2f, 2f), highestPlatform), platformIndex);
            platforms.Add(platformIndex, platform);
            platformIndex++;
        }

        public void UpdateScore() => UpdateScoreServerRpc();
        
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void UpdateScoreServerRpc() => UpdateScoreClientRpc();

        [ClientRpc]
        private void UpdateScoreClientRpc() {
            this.ExecuteAtEndOfFrame(() => {
                PlayerMultiplayer[] players = FindObjectsByType<PlayerMultiplayer>(FindObjectsSortMode.None);
                bool player0IsMe = players[0].OwnerClientId == NetworkManager.Singleton.LocalClientId;
                float myScore = player0IsMe ? players[0].Score : players[1].Score;
                float otherScore = player0IsMe ? players[1].Score : players[0].Score;
            
                gui.ScoreText = myScore - otherScore;
            });
        }

        public void EndGame() => EndGameServerRpc();
            
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void EndGameServerRpc() {
            if (--numPlayers > 0) return;
            
            foreach (var player in players) {
                player.EndGameClientRpc();
            }
            SceneLoader.LoadMultiplayerEndScreen();
            Destroy(gameObject);
        }
    }
}