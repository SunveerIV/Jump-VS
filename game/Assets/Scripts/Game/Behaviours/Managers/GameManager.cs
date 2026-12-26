using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Netcode;
using Game.Utility;
using Game.Settings;

namespace Game.Behaviours.Managers {
    public class GameManager : MonoBehaviour {

        public static GameManager Singleton { get; private set; }

        [Header("Prefabs")]
        [SerializeField] private LevelSingleplayer levelSingleplayerPrefab;
        [SerializeField] private TwoPlayerLevel twoPlayerLevelPrefab;
        [SerializeField] private Canvas multiplayerLobbyPrefab;
        [SerializeField] private NetworkManager networkManagerPrefab;

        private GameMode gameMode;

        public GameMode GameMode {
            set => gameMode = value;
        }

        private void Awake() {
            if (Singleton != null) {
                Destroy(gameObject);
                return;
            }
            Singleton = this;
            DontDestroyOnLoad(gameObject);
            GameState.SetOrientationLock();
        }

        private void OnEnable() {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable() {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) {
            Application.targetFrameRate = 60;

            switch (scene.name) {
                case "Core Game": {
                    LoadGame();
                    break;
                }
            }
        }

        private void SpawnTwoPlayerLevel() {
            var level = Instantiate(twoPlayerLevelPrefab);
            level.NetworkObject.Spawn(destroyWithScene: true);
        }

        private void LoadGame() {
            switch (gameMode) {
                case GameMode.Singleplayer: {
                    LevelSingleplayer.Create(levelSingleplayerPrefab);
                    break;
                }
                case GameMode.Multiplayer: {
                    var networkManager = Instantiate(networkManagerPrefab);
                    networkManager.OnServerStarted += SpawnTwoPlayerLevel;
                    Instantiate(multiplayerLobbyPrefab);
                    break;
                }
            }
        }
    }
}