using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CyberNetExamples
{
    /// <summary>
    /// Stays while an example is played: loads the fight, puts the example on top of every fight that is loaded (also after
    /// Restart in the pause menu), and goes back to the menu with Backspace. In the menu it is gone, and nothing of it is left in the game.
    /// </summary>
    public class ExampleDirector : MonoBehaviour
    {
        public const string MenuScene = "ExamplesMenu", FightScene = "FightSpace";

        public static ExampleDirector Instance { get; private set; }

        public ExampleKind Kind { get; private set; }
        public Material Flash { get; private set; }
        /// <summary>The fight with the example on it; null while it loads.</summary>
        public ExampleFight Fight { get; private set; }

        public static void Play(ExampleKind kind, Material flash)
        {
            if (Instance == null)
            {
                var go = new GameObject("Example");
                DontDestroyOnLoad(go);
                Instance = go.AddComponent<ExampleDirector>();
            }
            Instance.Kind = kind;
            Instance.Flash = flash;
            Time.timeScale = 1f;
            PlatformerLevel.PlayFromTheStart();
            PlatformerLevel.SkipToBattle = true; // straight into the fight
            SceneManager.LoadScene(FightScene);
        }

        private void OnEnable() => SceneManager.sceneLoaded += Loaded;

        private void OnDisable() => SceneManager.sceneLoaded -= Loaded;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != FightScene) return;
            var go = new GameObject("Example fight");
            SceneManager.MoveGameObjectToScene(go, scene);
            Fight = go.AddComponent<ExampleFight>();
            Fight.Init(Kind, Flash);
        }

        private void Update()
        {
            if (Keys.Pressed(Key.Backspace)) ToMenu();
        }

        /// <summary>Back to the list of examples. (Pressing Play on a single example in the editor, there is no list to go back to.)</summary>
        public static void ToMenu()
        {
            bool menu = Application.CanStreamedLevelBeLoaded(MenuScene);
            if (!menu)
            {
                Debug.Log("[Examples] The menu is not in the scene list: stop with the Play button, or open Assets/Examples/Scenes/ExamplesMenu.");
                return;
            }
            Leave();
            SceneManager.LoadScene(MenuScene);
        }

        /// <summary>Everything as it was before the first example.</summary>
        public static void Leave()
        {
            if (Instance != null) Destroy(Instance.gameObject);
            Instance = null;
            Time.timeScale = 1f;
            PlatformerLevel.PlayFromTheStart();
        }
    }

    /// <summary>The keys of the examples, on whatever keyboard they are pressed. None of them is a key of the game.</summary>
    public static class Keys
    {
        private static Key _tapped;
        private static int _tapFrame = -1;

        /// <summary>A finger on the button that stands for this key (ExampleTouch).</summary>
        public static void Tap(Key key) => (_tapped, _tapFrame) = (key, Time.frameCount);

        public static bool Pressed(Key key)
        {
            if (_tapped == key && _tapFrame == Time.frameCount) return true;
            foreach (InputDevice device in InputSystem.devices)
                if (device is Keyboard keyboard && keyboard[key].wasPressedThisFrame) return true;
            return false;
        }
    }
}
