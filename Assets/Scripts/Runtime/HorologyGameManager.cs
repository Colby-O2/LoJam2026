using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

using PlazmaGames.Core;

namespace Horology
{
    public class HorologyGameManager : GameManager
    {
        [SerializeField] private GameObject _monoSystemHolder;

        [SerializeField] private Preferences _preferences;

        public static Preferences Preferences { get => (Instance as HorologyGameManager)._preferences; }

        public static Scheduler GlobalScheduler = new Scheduler();

        public static bool IsPaused { get; set; }
        public static bool LockMovement { get; set; }
        public static bool HasStarted { get; set; }
        public static float VisualTimeScale = 1;
        public static PlayerController Player = null;

        private void Awake()
        {
            Application.runInBackground = true;
            Application.targetFrameRate = 1000;
        }

        private void Start()
        {
            //HideCursor();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoad;
            SceneManager.sceneUnloaded += OnSceneUnload;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoad;
            SceneManager.sceneUnloaded -= OnSceneUnload;
        }

        private void Update()
        {
            GlobalScheduler.Tick(Time.deltaTime);
        }

        private void OnApplicationFocus(bool focus)
        {
            if (focus)
            {
                UseCustomCursor();
            }
        }

        public static void UseCustomCursor()
        {
            if (Instance)
            {
                Cursor.SetCursor(Preferences.Cursor, Vector2.zero, CursorMode.Auto);
            }
        }

        public static void HideCursor()
        {
            UseCustomCursor();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public static void ShowCursor()
        {
            UseCustomCursor();
            Cursor.lockState = CursorLockMode.Confined;
            Cursor.visible = true;
        }

        public override string GetApplicationName()
        {
            return nameof(HorologyGameManager);
        }

        public override string GetApplicationVersion()
        {
            return "v0.0.1";
        }

        protected override void OnInitalized()
        {
            _monoSystemHolder.SetActive(true);
        }

        private void OnSceneLoad(Scene scene, LoadSceneMode mode)
        {

        }

        private void OnSceneUnload(Scene scene)
        {
            RemoveAllEventListeners();
        }

        public static void QuitGame()
        {
            Application.Quit();
        }
    }
}