using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace NeonRush
{
    /// <summary>
    /// Единая точка ввода. Работает и с новой системой ввода (Input System),
    /// и со старой (Input Manager) — что включено в проекте, то и используется.
    /// </summary>
    public static class GameInput
    {
        /// <summary>Автопилот для тестов (режим -autoshot). В обычной игре = null.</summary>
        public class AutoInput
        {
            public float throttle, brake, steer;
            public bool nitro, lookBack;
        }

        public static AutoInput Auto;

        /// <summary>Открыто окно (ввод ника, кейс) — обычные клавиши игры не срабатывают.</summary>
        public static bool UiLock;
        static bool Blocked => Auto != null || UiLock;

#if ENABLE_INPUT_SYSTEM
        static bool Down(Key key)
        {
            var k = Keyboard.current;
            return !Blocked && k != null && k[key].wasPressedThisFrame;
        }
        /// <summary>Удерживать — взгляд назад (X или нажатый правый стик).</summary>
        public static bool LookBack
        {
            get
            {
                if (Auto != null) return Auto.lookBack;
                var k = Keyboard.current;
                var g = Gamepad.current;
                return !UiLock && (k != null && k.xKey.isPressed || g != null && g.rightStickButton.isPressed);
            }
        }
        public static bool MirrorsPressed => Down(Key.Z);

        static float _rumbleLeft;
        static bool _rumbling;

        /// <summary>Вибрация геймпада: сила 0..1 и сколько секунд.</summary>
        public static void Rumble(float power, float seconds)
        {
            var g = Gamepad.current;
            if (Auto != null || g == null) return;
            g.SetMotorSpeeds(Mathf.Clamp01(power), Mathf.Clamp01(power * 0.7f));
            _rumbleLeft = Mathf.Max(_rumbleLeft, seconds);
            _rumbling = true;
        }

        public static void TickRumble(bool stop)
        {
            if (!_rumbling) return;
            _rumbleLeft -= Time.unscaledDeltaTime;
            if (_rumbleLeft > 0f && !stop) return;
            _rumbleLeft = 0f;
            _rumbling = false;
            Gamepad.current?.ResetHaptics();
        }

        public static bool NickPressed => Down(Key.T);
        public static bool CratePressed => Down(Key.K);
        public static bool MapPressed => Down(Key.E);
        public static bool NextTrack => Down(Key.N);
        public static bool PrevTrack => Down(Key.B);
        public static bool MusicToggle => Down(Key.V);
        public static bool MusicListPressed => Down(Key.Tab);
        public static int SteerSens => Down(Key.Minus) || Down(Key.NumpadMinus) ? -1 : Down(Key.Equals) || Down(Key.NumpadPlus) ? 1 : 0;
        public static int ModeSwitch => Down(Key.W) || Down(Key.UpArrow) ? -1 : Down(Key.S) || Down(Key.DownArrow) ? 1 : 0;
#else
        static bool Down(KeyCode key) => !Blocked && Input.GetKeyDown(key);
        public static bool LookBack => Auto != null ? Auto.lookBack : !UiLock && Input.GetKey(KeyCode.X);
        public static bool MirrorsPressed => Down(KeyCode.Z);
        public static void Rumble(float power, float seconds) { }
        public static void TickRumble(bool stop) { }
        public static bool NickPressed => Down(KeyCode.T);
        public static bool CratePressed => Down(KeyCode.K);
        public static bool MapPressed => Down(KeyCode.E);
        public static bool NextTrack => Down(KeyCode.N);
        public static bool PrevTrack => Down(KeyCode.B);
        public static bool MusicToggle => Down(KeyCode.V);
        public static bool MusicListPressed => Down(KeyCode.Tab);
        public static int SteerSens => Down(KeyCode.Minus) || Down(KeyCode.KeypadMinus) ? -1 : Down(KeyCode.Equals) || Down(KeyCode.KeypadPlus) ? 1 : 0;
        public static int ModeSwitch => Down(KeyCode.W) || Down(KeyCode.UpArrow) ? -1 : Down(KeyCode.S) || Down(KeyCode.DownArrow) ? 1 : 0;
#endif

        public static float Throttle
        {
            get
            {
                if (Auto != null) return Auto.throttle;
                float v = 0f;
#if ENABLE_INPUT_SYSTEM
                var k = Keyboard.current;
                if (k != null && (k.wKey.isPressed || k.upArrowKey.isPressed)) v = 1f;
                var g = Gamepad.current;
                if (g != null) v = Mathf.Max(v, g.rightTrigger.ReadValue());
#elif ENABLE_LEGACY_INPUT_MANAGER
                if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v = 1f;
#endif
                return v;
            }
        }

        public static float Brake
        {
            get
            {
                if (Auto != null) return Auto.brake;
                float v = 0f;
#if ENABLE_INPUT_SYSTEM
                var k = Keyboard.current;
                if (k != null && (k.sKey.isPressed || k.downArrowKey.isPressed)) v = 1f;
                var g = Gamepad.current;
                if (g != null) v = Mathf.Max(v, g.leftTrigger.ReadValue());
#elif ENABLE_LEGACY_INPUT_MANAGER
                if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v = 1f;
#endif
                return v;
            }
        }

        /// <summary>-1 влево, +1 вправо.</summary>
        public static float Steer
        {
            get
            {
                if (Auto != null) return Auto.steer;
                float v = 0f;
#if ENABLE_INPUT_SYSTEM
                var k = Keyboard.current;
                if (k != null)
                {
                    if (k.aKey.isPressed || k.leftArrowKey.isPressed) v -= 1f;
                    if (k.dKey.isPressed || k.rightArrowKey.isPressed) v += 1f;
                }
                var g = Gamepad.current;
                if (g != null)
                {
                    // мёртвая зона 8 %, у центра стик мягче — легче держать полосу
                    float raw = g.leftStick.ReadUnprocessedValue().x;
                    float s = Mathf.Sign(raw) * Mathf.Pow(Mathf.Clamp01((Mathf.Abs(raw) - 0.08f) / 0.88f), 1.35f);
                    if (Mathf.Abs(s) > Mathf.Abs(v)) v = s;
                }
#elif ENABLE_LEGACY_INPUT_MANAGER
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) v -= 1f;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) v += 1f;
#endif
                return Mathf.Clamp(v, -1f, 1f);
            }
        }

        public static bool Nitro
        {
            get
            {
                if (Auto != null) return Auto.nitro;
#if ENABLE_INPUT_SYSTEM
                var k = Keyboard.current;
                var g = Gamepad.current;
                return (k != null && (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed))
                       || (g != null && g.buttonSouth.isPressed);
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#else
                return false;
#endif
            }
        }

        public static bool PausePressed
        {
            get
            {
                if (Blocked) return false;
#if ENABLE_INPUT_SYSTEM
                var k = Keyboard.current;
                var g = Gamepad.current;
                return (k != null && k.escapeKey.wasPressedThisFrame)
                       || (g != null && g.startButton.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetKeyDown(KeyCode.Escape);
#else
                return false;
#endif
            }
        }

        public static bool CameraPressed
        {
            get
            {
                if (Blocked) return false;
#if ENABLE_INPUT_SYSTEM
                var k = Keyboard.current;
                var g = Gamepad.current;
                return (k != null && k.cKey.wasPressedThisFrame)
                       || (g != null && g.buttonNorth.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetKeyDown(KeyCode.C);
#else
                return false;
#endif
            }
        }

        /// <summary>Enter / Пробел / кнопка A — «старт», «ещё раз».</summary>
        public static bool SubmitPressed
        {
            get
            {
                if (Blocked) return false;
#if ENABLE_INPUT_SYSTEM
                var k = Keyboard.current;
                var g = Gamepad.current;
                return (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame))
                       || (g != null && g.buttonSouth.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);
#else
                return false;
#endif
            }
        }

        public static bool RestartPressed
        {
            get
            {
                if (Blocked) return false;
#if ENABLE_INPUT_SYSTEM
                var k = Keyboard.current;
                return k != null && k.rKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetKeyDown(KeyCode.R);
#else
                return false;
#endif
            }
        }

        public static bool MenuPressed
        {
            get
            {
                if (Blocked) return false;
#if ENABLE_INPUT_SYSTEM
                var k = Keyboard.current;
                var g = Gamepad.current;
                return (k != null && k.mKey.wasPressedThisFrame)
                       || (g != null && g.buttonEast.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetKeyDown(KeyCode.M);
#else
                return false;
#endif
            }
        }

        /// <summary>Выбор машины в меню: -1 (A / ←), +1 (D / →), 0 — ничего.</summary>
        public static int CarSwitch
        {
            get
            {
                if (Blocked) return 0;
#if ENABLE_INPUT_SYSTEM
                var k = Keyboard.current;
                var g = Gamepad.current;
                if ((k != null && (k.aKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame))
                    || (g != null && g.dpad.left.wasPressedThisFrame)) return -1;
                if ((k != null && (k.dKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame))
                    || (g != null && g.dpad.right.wasPressedThisFrame)) return 1;
                return 0;
#elif ENABLE_LEGACY_INPUT_MANAGER
                if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) return -1;
                if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) return 1;
                return 0;
#else
                return 0;
#endif
            }
        }

        public static bool QuitPressed
        {
            get
            {
                if (Blocked) return false;
#if ENABLE_INPUT_SYSTEM
                var k = Keyboard.current;
                return k != null && k.qKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetKeyDown(KeyCode.Q);
#else
                return false;
#endif
            }
        }
    }
}
