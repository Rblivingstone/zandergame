using System.Runtime.InteropServices;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace ZanderGame
{
    /// <summary>
    /// Every control in one place: keyboard + mouse AND an Xbox-layout (XInput)
    /// controller such as the GameSir Kaleid wired controller.
    ///
    /// Works with BOTH of Unity's input systems:
    ///  * the new Input System package (reliable for XInput gamepads, hot-plugging), and
    ///  * the classic Input Manager (axes in ProjectSettings/InputManager.asset).
    /// Whichever is enabled in Project Settings > Player > Active Input Handling is used;
    /// with "Both", controller input from either one counts.
    ///
    ///   Action              Keyboard / mouse          Controller (Xbox layout)
    ///   ------------------  ------------------------  ------------------------
    ///   Move                WASD / arrows             Left stick (or D-pad)
    ///   Look                Mouse                     Right stick
    ///   Jump                Space                     A
    ///   Dash (stamina)      Left Shift                LT (hold) or L3
    ///   Shoot (hold)        Left mouse / F            RT (hold) - let go in the GREEN zone!
    ///   Dunk (hold = hang)  C                         X   (near a hoop, holding the ball)
    ///   Drop / place ball   Q / right mouse           B
    ///   Use / steal         E                         Y
    ///   Camera behind       -                         RB (or R3)
    ///   Hint                H                         LB
    ///   Super Shots         Tab                       View (two squares)
    ///   Pause               Esc                       Menu (three lines)
    ///   Restart room        P (away from E)           Pause menu
    /// On-screen text uses tokens like {SHOOT} that Expand() turns into the button
    /// for whichever device was used last.
    /// </summary>
    public static class Controls
    {
        public enum Pad { A, B, X, Y, LB, RB, View, Menu, L3, R3 }

        public const float StickDeadzone = 0.15f;   // Hall-effect sticks barely drift
        public const float TriggerPress = 0.45f;
        public const float LookSpeed = 170f;        // degrees per second at full right stick

        /// <summary>True when the controller was the last device used (switches prompts).</summary>
        public static bool UsingGamepad { get; private set; }

        static int _frame = -1;
        static bool _rtHeld, _rtDown, _ltHeld;
        static float _dpadYPrev, _stickYPrev;
        static int _menuNav;
        static Vector2 _leftStick, _rightStick, _dpad;

        // ================================================================ backends
#if ENABLE_LEGACY_INPUT_MANAGER
        static float Axis(string name)
        {
            try { return Input.GetAxisRaw(name); }
            catch (System.ArgumentException) { return 0f; }   // axis not defined in InputManager
        }

        // Xbox / XInput button numbers on Windows match the Pad enum order:
        // A=0, B=1, X=2, Y=3, LB=4, RB=5, View=6, Menu=7, L3=8, R3=9
        static KeyCode LegacyPad(Pad p) => KeyCode.JoystickButton0 + (int)p;
#endif

#if ENABLE_INPUT_SYSTEM
        static ButtonControl NewPad(Gamepad gp, Pad p)
        {
            switch (p)
            {
                case Pad.A: return gp.buttonSouth;
                case Pad.B: return gp.buttonEast;
                case Pad.X: return gp.buttonWest;
                case Pad.Y: return gp.buttonNorth;
                case Pad.LB: return gp.leftShoulder;
                case Pad.RB: return gp.rightShoulder;
                case Pad.View: return gp.selectButton;
                case Pad.Menu: return gp.startButton;
                case Pad.L3: return gp.leftStickButton;
                default: return gp.rightStickButton;
            }
        }

        static Key NewKey(KeyCode k)
        {
            switch (k)
            {
                case KeyCode.Space: return Key.Space;
                case KeyCode.LeftShift: return Key.LeftShift;
                case KeyCode.RightShift: return Key.RightShift;
                case KeyCode.Return: return Key.Enter;
                case KeyCode.KeypadEnter: return Key.NumpadEnter;
                case KeyCode.Escape: return Key.Escape;
                case KeyCode.Tab: return Key.Tab;
                case KeyCode.UpArrow: return Key.UpArrow;
                case KeyCode.DownArrow: return Key.DownArrow;
                case KeyCode.LeftArrow: return Key.LeftArrow;
                case KeyCode.RightArrow: return Key.RightArrow;
                case KeyCode.W: return Key.W;
                case KeyCode.A: return Key.A;
                case KeyCode.S: return Key.S;
                case KeyCode.D: return Key.D;
                case KeyCode.F: return Key.F;
                case KeyCode.C: return Key.C;
                case KeyCode.Q: return Key.Q;
                case KeyCode.E: return Key.E;
                case KeyCode.H: return Key.H;
                case KeyCode.P: return Key.P;
                default: return Key.None;
            }
        }
#endif

        static bool PadDown(Pad p)
        {
            bool r = false;
#if ENABLE_LEGACY_INPUT_MANAGER
            r |= Input.GetKeyDown(LegacyPad(p));
#endif
#if ENABLE_INPUT_SYSTEM
            var gp = Gamepad.current;
            if (gp != null) r |= NewPad(gp, p).wasPressedThisFrame;
#endif
            return r;
        }

        static bool PadHeld(Pad p)
        {
            bool r = false;
#if ENABLE_LEGACY_INPUT_MANAGER
            r |= Input.GetKey(LegacyPad(p));
#endif
#if ENABLE_INPUT_SYSTEM
            var gp = Gamepad.current;
            if (gp != null) r |= NewPad(gp, p).isPressed;
#endif
            return r;
        }

        static bool KeyDown(KeyCode k)
        {
            bool r = false;
#if ENABLE_LEGACY_INPUT_MANAGER
            r |= Input.GetKeyDown(k);
#endif
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var key = NewKey(k);
            if (kb != null && key != Key.None) r |= kb[key].wasPressedThisFrame;
#endif
            return r;
        }

        static bool KeyHeld(KeyCode k)
        {
            bool r = false;
#if ENABLE_LEGACY_INPUT_MANAGER
            r |= Input.GetKey(k);
#endif
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var key = NewKey(k);
            if (kb != null && key != Key.None) r |= kb[key].isPressed;
#endif
            return r;
        }

        static bool MouseDown(int button)
        {
            bool r = false;
#if ENABLE_LEGACY_INPUT_MANAGER
            r |= Input.GetMouseButtonDown(button);
#endif
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            if (m != null) r |= (button == 0 ? m.leftButton : m.rightButton).wasPressedThisFrame;
#endif
            return r;
        }

        static bool MouseHeld(int button)
        {
            bool r = false;
#if ENABLE_LEGACY_INPUT_MANAGER
            r |= Input.GetMouseButton(button);
#endif
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            if (m != null) r |= (button == 0 ? m.leftButton : m.rightButton).isPressed;
#endif
            return r;
        }

        static Vector2 Radial(Vector2 v)
        {
            float m = v.magnitude;
            if (m < StickDeadzone) return Vector2.zero;
            return v / m * Mathf.Clamp01((m - StickDeadzone) / (1f - StickDeadzone));
        }

        static Vector2 Bigger(Vector2 a, Vector2 b) => a.sqrMagnitude >= b.sqrMagnitude ? a : b;

        /// <summary>Name of the connected controller (for the pause menu), or null.</summary>
        public static string ControllerName
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                if (Gamepad.current != null) return Gamepad.current.displayName;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
                foreach (var n in Input.GetJoystickNames())
                    if (!string.IsNullOrEmpty(n)) return n;
#endif
                return null;
            }
        }

        /// <summary>Updates edge states once per frame. Called by ControlsDriver (early) and lazily.</summary>
        public static void Tick()
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;

            Vector2 ls = Vector2.zero, rs = Vector2.zero, dp = Vector2.zero;
            float rt = 0f, lt = 0f;
#if ENABLE_LEGACY_INPUT_MANAGER
            ls = new Vector2(Axis("ZG_LeftX"), Axis("ZG_LeftY"));
            rs = new Vector2(Axis("ZG_RightX"), Axis("ZG_RightY"));
            dp = new Vector2(Axis("ZG_DPadX"), Axis("ZG_DPadY"));
            rt = Axis("ZG_RT");
            lt = Axis("ZG_LT");
#endif
#if ENABLE_INPUT_SYSTEM
            var gp = Gamepad.current;
            if (gp != null)
            {
                ls = Bigger(ls, gp.leftStick.ReadValue());
                rs = Bigger(rs, gp.rightStick.ReadValue());
                dp = Bigger(dp, gp.dpad.ReadValue());
                rt = Mathf.Max(rt, gp.rightTrigger.ReadValue());
                lt = Mathf.Max(lt, gp.leftTrigger.ReadValue());
            }
#endif
            _leftStick = Radial(ls);
            _rightStick = Radial(rs);
            _dpad = dp;

            bool rtNow = rt > TriggerPress;
            _rtDown = rtNow && !_rtHeld;
            _rtHeld = rtNow;
            _ltHeld = lt > TriggerPress;

            // menu navigation (D-pad or left stick, edge-triggered)
            float dy = dp.y, sy = _leftStick.y;
            _menuNav = 0;
            if (dy > 0.5f && _dpadYPrev <= 0.5f || sy > 0.6f && _stickYPrev <= 0.6f) _menuNav = -1;
            if (dy < -0.5f && _dpadYPrev >= -0.5f || sy < -0.6f && _stickYPrev >= -0.6f) _menuNav = 1;
            _dpadYPrev = dy;
            _stickYPrev = sy;

            // which device was used last?
            bool padActivity = _leftStick.sqrMagnitude > 0.09f || _rightStick.sqrMagnitude > 0.09f || rt > 0.3f || lt > 0.3f ||
                               Mathf.Abs(dp.x) > 0.5f || Mathf.Abs(dp.y) > 0.5f;
            for (int i = 0; i <= (int)Pad.R3 && !padActivity; i++)
                if (PadHeld((Pad)i)) padActivity = true;
            if (padActivity) UsingGamepad = true;
            else if (MouseDown(0) || MouseDown(1) || MouseLook.sqrMagnitude > 0.25f || KeyboardMoveOrKey())
                UsingGamepad = false;

            Rumble.Tick();
        }

        static bool KeyboardMoveOrKey()
        {
            foreach (var k in new[] { KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D, KeyCode.Space, KeyCode.E, KeyCode.Q,
                         KeyCode.F, KeyCode.C, KeyCode.LeftShift, KeyCode.Escape, KeyCode.UpArrow, KeyCode.DownArrow })
                if (KeyDown(k)) return true;
            return false;
        }

        // ================================================================ gameplay
        public static Vector2 Move
        {
            get
            {
                Tick();
                var v = Vector2.zero;
                if (KeyHeld(KeyCode.A) || KeyHeld(KeyCode.LeftArrow)) v.x -= 1;
                if (KeyHeld(KeyCode.D) || KeyHeld(KeyCode.RightArrow)) v.x += 1;
                if (KeyHeld(KeyCode.S) || KeyHeld(KeyCode.DownArrow)) v.y -= 1;
                if (KeyHeld(KeyCode.W) || KeyHeld(KeyCode.UpArrow)) v.y += 1;
                v += _leftStick;
                v += _dpad;
                return v.sqrMagnitude > 1f ? v.normalized : v;
            }
        }

        /// <summary>Mouse look (per-frame delta, already scaled like the classic "Mouse X/Y" axes).</summary>
        public static Vector2 MouseLook
        {
            get
            {
#if ENABLE_LEGACY_INPUT_MANAGER
                return new Vector2(Axis("Mouse X"), Axis("Mouse Y"));
#elif ENABLE_INPUT_SYSTEM
                var m = Mouse.current;
                return m != null ? m.delta.ReadValue() * 0.1f : Vector2.zero;
#else
                return Vector2.zero;
#endif
            }
        }

        /// <summary>Right stick, -1..1 (up = +1).</summary>
        public static Vector2 StickLook
        {
            get
            {
                Tick();
                return _rightStick;
            }
        }

        public static float Zoom
        {
            get
            {
#if ENABLE_LEGACY_INPUT_MANAGER
                return Axis("Mouse ScrollWheel");
#elif ENABLE_INPUT_SYSTEM
                var m = Mouse.current;
                return m != null ? m.scroll.ReadValue().y / 1200f : 0f;
#else
                return 0f;
#endif
            }
        }

        public static bool JumpDown => KeyDown(KeyCode.Space) || PadDown(Pad.A);

        public static bool Sprint
        {
            get
            {
                Tick();
                return KeyHeld(KeyCode.LeftShift) || PadHeld(Pad.L3) || _ltHeld;
            }
        }

        public static bool ShootDown
        {
            get
            {
                Tick();
                return MouseDown(0) || KeyDown(KeyCode.F) || _rtDown;
            }
        }

        public static bool ShootHeld
        {
            get
            {
                Tick();
                return MouseHeld(0) || KeyHeld(KeyCode.F) || _rtHeld;
            }
        }

        /// <summary>Dunk has its own button: X on the controller, C on the keyboard.</summary>
        public static bool DunkDown => KeyDown(KeyCode.C) || PadDown(Pad.X);
        public static bool DunkHeld => KeyHeld(KeyCode.C) || PadHeld(Pad.X);

        public static bool DropDown => KeyDown(KeyCode.Q) || MouseDown(1) || PadDown(Pad.B);
        public static bool InteractDown => KeyDown(KeyCode.E) || PadDown(Pad.Y);
        public static bool HintDown => KeyDown(KeyCode.H) || PadDown(Pad.LB);
        public static bool EasyToggleDown => KeyDown(KeyCode.Tab) || PadDown(Pad.View);
        // P, not R: R sits right next to E (steal / use) and was too easy to hit by accident
        public static bool RestartDown => KeyDown(KeyCode.P);
        public static bool RecenterDown => PadDown(Pad.RB) || PadDown(Pad.R3);
        public static bool PauseDown => KeyDown(KeyCode.Escape) || PadDown(Pad.Menu);
        public static bool ClickDown => MouseDown(0);

        public static bool AnyStart => MouseDown(0) || KeyDown(KeyCode.Return) || KeyDown(KeyCode.Space) ||
                                       PadDown(Pad.A) || PadDown(Pad.Menu);

        /// <summary>Continue after the victory screen.</summary>
        public static bool ContinueDown => KeyDown(KeyCode.Space) || KeyDown(KeyCode.Return) || PadDown(Pad.A);

        // =================================================================== menus
        /// <summary>-1 = up, +1 = down, 0 = nothing (D-pad, left stick, arrow keys, W/S).</summary>
        public static int MenuNav
        {
            get
            {
                Tick();
                if (KeyDown(KeyCode.UpArrow) || KeyDown(KeyCode.W)) return -1;
                if (KeyDown(KeyCode.DownArrow) || KeyDown(KeyCode.S)) return 1;
                return _menuNav;
            }
        }

        public static bool MenuConfirm => PadDown(Pad.A) || KeyDown(KeyCode.Return) || KeyDown(KeyCode.Space);
        public static bool MenuBack => PadDown(Pad.B);

        // ---------------------------------------------------------------- labels
        public static string Label(string action)
        {
            bool pad = UsingGamepad;
            switch (action)
            {
                case "SHOOT": return pad ? "RT" : "LEFT MOUSE";
                case "DUNK": return pad ? "X" : "C";
                case "JUMP": return pad ? "A" : "SPACE";
                case "DROP": return pad ? "B" : "Q";
                case "USE": return pad ? "Y" : "E";
                case "HINT": return pad ? "LB" : "H";
                case "EASY": return pad ? "VIEW" : "TAB";
                case "SPRINT": return pad ? "LT" : "SHIFT";
                case "PAUSE": return pad ? "MENU" : "ESC";
                case "MOVE": return pad ? "LEFT STICK" : "WASD";
                case "LOOK": return pad ? "RIGHT STICK" : "MOUSE";
                case "CAMERA": return pad ? "RB" : "MOUSE";
                case "RESTART": return pad ? "the PAUSE menu" : "P";
                case "START": return pad ? "A" : "SPACE";
                default: return action;
            }
        }

        /// <summary>Replaces {SHOOT}, {USE}, ... with the right button names.</summary>
        public static string Expand(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text;
            foreach (var key in new[] { "SHOOT", "DUNK", "JUMP", "DROP", "USE", "HINT", "EASY", "SPRINT", "PAUSE", "MOVE", "LOOK",
                         "CAMERA", "RESTART", "START" })
                text = text.Replace("{" + key + "}", Label(key));
            return text;
        }
    }

    /// <summary>Runs Controls.Tick() before any other script each frame.</summary>
    [DefaultExecutionOrder(-1000)]
    public class ControlsDriver : MonoBehaviour
    {
        void Update() => Controls.Tick();
        void OnApplicationQuit() => Rumble.Stop();
        void OnDisable() => Rumble.Stop();
    }

    /// <summary>
    /// Controller vibration through XInput (Windows). Does nothing on other
    /// platforms or if no XInput controller is connected.
    /// </summary>
    public static class Rumble
    {
        public static bool Enabled = true;
        static float _until;
        static bool _active;
        static bool _broken;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)]
        struct XInputVibration
        {
            public ushort LeftMotor;
            public ushort RightMotor;
        }

        [DllImport("xinput1_4.dll", EntryPoint = "XInputSetState")]
        static extern uint SetState14(uint userIndex, ref XInputVibration vibration);

        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputSetState")]
        static extern uint SetState910(uint userIndex, ref XInputVibration vibration);

        static bool _use910;

        static void Send(float low, float high)
        {
            if (_broken) return;
            var v = new XInputVibration
            {
                LeftMotor = (ushort)(Mathf.Clamp01(low) * 65535),
                RightMotor = (ushort)(Mathf.Clamp01(high) * 65535)
            };
            try
            {
                if (!_use910) SetState14(0, ref v);
                else SetState910(0, ref v);
            }
            catch (System.DllNotFoundException)
            {
                if (_use910) _broken = true;
                else
                {
                    _use910 = true;
                    Send(low, high);
                }
            }
            catch (System.Exception)
            {
                _broken = true;
            }
        }
#else
        static void Send(float low, float high) { }
#endif

        /// <summary>Buzz the controller. low = big motor (thud), high = small motor (buzz).</summary>
        public static void Pulse(float low, float high, float seconds)
        {
            if (!Enabled || !Controls.UsingGamepad) return;
            Send(low, high);
            _active = true;
            _until = Mathf.Max(_until, Time.unscaledTime + seconds);
        }

        public static void Tick()
        {
            if (_active && Time.unscaledTime > _until) Stop();
        }

        public static void Stop()
        {
            if (!_active) return;
            _active = false;
            Send(0, 0);
        }
    }
}
