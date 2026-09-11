using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// The one place that reads the legacy Input Manager, so every action has a single keyboard
    /// binding and a single gamepad binding. Gameplay code asks for actions, never for keys.
    /// </summary>
    public static class GameInput
    {
        // Keyboard bindings (mutable so a settings screen can rebind at runtime).
        public static KeyCode CastKey = KeyCode.Space;
        public static KeyCode InteractKey = KeyCode.E;
        public static KeyCode JournalKey = KeyCode.Tab;
        public static KeyCode InventoryKey = KeyCode.I;
        public static KeyCode PauseKey = KeyCode.Escape;
        public static KeyCode QuestsKey = KeyCode.Q;
        public static KeyCode AchievementsKey = KeyCode.J;
        public static KeyCode SkipKey = KeyCode.H;

        // Gamepad bindings — legacy joystick button indices differ per platform; these are the
        // XInput-style defaults (A=0, B=1, X=2, Y=3, LB=4, RB=5, Back=6, Start=7).
        public static KeyCode PadCast = KeyCode.JoystickButton0;
        public static KeyCode PadInteract = KeyCode.JoystickButton2;
        public static KeyCode PadJournal = KeyCode.JoystickButton3;
        public static KeyCode PadInventory = KeyCode.JoystickButton1;
        public static KeyCode PadPause = KeyCode.JoystickButton7;
        public static KeyCode PadQuests = KeyCode.JoystickButton4;
        public static KeyCode PadAchievements = KeyCode.JoystickButton5;
        public static KeyCode PadSkip = KeyCode.JoystickButton6;

        // The stock Input Manager ships "Debug Horizontal"/"Debug Vertical" bound to joystick
        // axes 6/7 — the XInput D-pad on Windows. They are read only if they exist.
        const string DpadXAxis = "Debug Horizontal";
        const string DpadYAxis = "Debug Vertical";
        static bool _dpadChecked, _dpadAvailable;

        /// <summary>Raw WASD/arrow/left-stick/D-pad vector, clamped to unit length.</summary>
        public static Vector2 Move
        {
            get
            {
                var v = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
                if (v.sqrMagnitude < 0.01f) v = Dpad;
                return v.sqrMagnitude > 1f ? v.normalized : v;
            }
        }

        /// <summary>D-pad as a vector, or zero when the axes are not defined on this platform.</summary>
        public static Vector2 Dpad
        {
            get
            {
                if (!_dpadChecked)
                {
                    _dpadChecked = true;
                    try { Input.GetAxisRaw(DpadXAxis); Input.GetAxisRaw(DpadYAxis); _dpadAvailable = true; }
                    catch (System.ArgumentException) { _dpadAvailable = false; }
                }
                if (!_dpadAvailable) return Vector2.zero;
                var v = new Vector2(Input.GetAxisRaw(DpadXAxis), Input.GetAxisRaw(DpadYAxis));
                return v.sqrMagnitude < 0.04f ? Vector2.zero : v;
            }
        }

        /// <summary>Space / left click / pad A — cast, react to a bite, tap in the minigame.</summary>
        public static bool CastDown => Input.GetKeyDown(CastKey) || Input.GetMouseButtonDown(0) || Input.GetKeyDown(PadCast);

        /// <summary>Same as cast for keyboard, minus the mouse — used to reel the line back in while waiting.</summary>
        public static bool CancelCastDown => Input.GetKeyDown(CastKey) || Input.GetKeyDown(PadCast);

        public static bool InteractDown => Input.GetKeyDown(InteractKey) || Input.GetKeyDown(PadInteract);
        public static bool JournalDown => Input.GetKeyDown(JournalKey) || Input.GetKeyDown(PadJournal);
        public static bool InventoryDown => Input.GetKeyDown(InventoryKey) || Input.GetKeyDown(PadInventory);
        public static bool PauseDown => Input.GetKeyDown(PauseKey) || Input.GetKeyDown(PadPause);

        /// <summary>Q / LB — quest log (reserved for the quests feature).</summary>
        public static bool QuestsDown => Input.GetKeyDown(QuestsKey) || Input.GetKeyDown(PadQuests);
        /// <summary>J / RB — achievements (reserved for the achievements feature).</summary>
        public static bool AchievementsDown => Input.GetKeyDown(AchievementsKey) || Input.GetKeyDown(PadAchievements);

        /// <summary>H / pad Back held down — the tutorial reads this to let the player skip it.</summary>
        public static bool SkipHeld => Input.GetKey(SkipKey) || Input.GetKey(PadSkip);

        /// <summary>Escape / pad B — back out of a dialog. Same frame as PauseDown, so dialogs stack with it.</summary>
        public static bool BackDown => Input.GetKeyDown(PauseKey) || Input.GetKeyDown(PadInventory);

        /// <summary>Any button that should skip a tutorial page / dismiss a toast.</summary>
        public static bool AnyConfirmDown => CastDown || InteractDown || Input.GetKeyDown(KeyCode.Return);

        public static bool GamepadPresent
        {
            get
            {
                foreach (var n in Input.GetJoystickNames())
                    if (!string.IsNullOrEmpty(n)) return true;
                return false;
            }
        }

        /// <summary>
        /// True when the most recent input came from a gamepad rather than keyboard/mouse. Prompts
        /// can use this to pick glyphs. Kept fresh by a hidden tracker object spawned at startup.
        /// </summary>
        public static bool UsingGamepad { get; private set; }

        /// <summary>Called once per frame by the tracker; cheap scan of the two input sources.</summary>
        internal static void Sample()
        {
            bool padButton = false;
            for (var k = KeyCode.JoystickButton0; k <= KeyCode.JoystickButton19 && !padButton; k++)
                if (Input.GetKey(k)) padButton = true;

            if (padButton || Dpad.sqrMagnitude > 0f) { UsingGamepad = true; return; }

            // Keyboard/mouse: anyKey covers both, and joystick buttons were ruled out above.
            if (Input.anyKey) { UsingGamepad = false; return; }

            // A stick moving with no keyboard direction held means a pad — the shared axes cannot
            // tell the two apart, so rule the keys out explicitly.
            var axis = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if (axis.sqrMagnitude > 0.04f) UsingGamepad = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void SpawnTracker()
        {
            if (Object.FindFirstObjectByType<GameInputTracker>() != null) return;
            var go = new GameObject("GameInputTracker");
            go.hideFlags = HideFlags.HideInHierarchy;
            Object.DontDestroyOnLoad(go);
            go.AddComponent<GameInputTracker>();
        }
    }

    /// <summary>Hidden helper that keeps <see cref="GameInput.UsingGamepad"/> up to date. Never placed in a scene.</summary>
    public class GameInputTracker : MonoBehaviour
    {
        void Update() => GameInput.Sample();
    }
}
