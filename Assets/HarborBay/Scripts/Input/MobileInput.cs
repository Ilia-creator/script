using System;
using UnityEngine;

namespace HarborBay
{
    public enum Btn { Fire, Jump, Sprint, Interact, Cover, Ability, Weapon, Switch, Pause, Gas, Brake, Handbrake, Radio, Count }

    /// <summary>
    /// Multi-touch controls: floating virtual joystick on the left, context buttons on the right,
    /// drag anywhere else on the right to look. Keyboard + mouse fallback for the editor / desktop.
    /// Button layout can be edited by dragging and is saved in PlayerPrefs.
    /// </summary>
    public class MobileInput : MonoBehaviour
    {
        public static MobileInput I { get; private set; }

        public const float RefHeight = 1080f;
        public static float GuiScale => Screen.height / RefHeight;
        public static float VW => Screen.width / GuiScale;
        public static float VH => RefHeight;

        // Outputs
        public Vector2 Move;
        public Vector2 Look;
        public float SteerTilt;
        public bool InVehicle;
        public bool Hidden;
        public bool EditMode;

        readonly bool[] held = new bool[(int)Btn.Count];
        readonly bool[] down = new bool[(int)Btn.Count];
        readonly bool[] heldNow = new bool[(int)Btn.Count];
        readonly int[] btnFinger = new int[(int)Btn.Count];

        public bool Held(Btn b) => held[(int)b];
        public bool Down(Btn b) => down[(int)b];

        // Layout: centre as fraction of the virtual screen, radius in virtual pixels
        Vector2[] pos = new Vector2[(int)Btn.Count];
        float[] radius = new float[(int)Btn.Count];

        static readonly string[] Labels =
            { "FIRE", "JUMP", "RUN", "CAR", "COVER", "SKILL", "GUNS", "SWAP", "II", "GAS", "BRAKE", "DRIFT", "RADIO" };

        const float JoyRadius = 120f;
        int joyFinger = -1, lookFinger = -1, editFinger = -1, editBtn = -1;
        Vector2 joyOrigin, joyCurrent;
        Vector3 lastMouse;
        GUIStyle labelStyle;

        [Serializable]
        class LayoutData { public float[] x; public float[] y; public float[] r; }

        void Awake()
        {
            I = this;
            for (int i = 0; i < btnFinger.Length; i++) btnFinger[i] = -1;
            LoadLayout();
            Input.multiTouchEnabled = true;
        }

        public void ResetLayout()
        {
            void Set(Btn b, float x, float y, float r) { pos[(int)b] = new Vector2(x, y); radius[(int)b] = r; }
            // on foot
            Set(Btn.Fire, 0.90f, 0.72f, 95);
            Set(Btn.Jump, 0.79f, 0.87f, 68);
            Set(Btn.Sprint, 0.77f, 0.64f, 62);
            Set(Btn.Interact, 0.93f, 0.45f, 60);
            Set(Btn.Cover, 0.83f, 0.47f, 54);
            Set(Btn.Ability, 0.67f, 0.88f, 56);
            Set(Btn.Weapon, 0.94f, 0.25f, 50);
            Set(Btn.Switch, 0.84f, 0.07f, 46);
            Set(Btn.Pause, 0.95f, 0.07f, 46);
            // vehicle
            Set(Btn.Gas, 0.91f, 0.75f, 100);
            Set(Btn.Brake, 0.78f, 0.84f, 80);
            Set(Btn.Handbrake, 0.80f, 0.62f, 58);
            Set(Btn.Radio, 0.74f, 0.07f, 46);
        }

        void LoadLayout()
        {
            ResetLayout();
            string json = PlayerPrefs.GetString("hb_layout", "");
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                var d = JsonUtility.FromJson<LayoutData>(json);
                if (d?.x == null || d.x.Length != pos.Length) return;
                for (int i = 0; i < pos.Length; i++) { pos[i] = new Vector2(d.x[i], d.y[i]); radius[i] = d.r[i]; }
            }
            catch (Exception) { ResetLayout(); }
        }

        public void SaveLayout()
        {
            var d = new LayoutData { x = new float[pos.Length], y = new float[pos.Length], r = radius };
            for (int i = 0; i < pos.Length; i++) { d.x[i] = pos[i].x; d.y[i] = pos[i].y; }
            PlayerPrefs.SetString("hb_layout", JsonUtility.ToJson(d));
            PlayerPrefs.Save();
        }

        public bool Visible(Btn b)
        {
            if (Hidden) return false;
            switch (b)
            {
                case Btn.Pause: return true;
                case Btn.Interact: case Btn.Ability: return true;
                case Btn.Fire: case Btn.Jump: case Btn.Sprint: case Btn.Cover: case Btn.Weapon: case Btn.Switch:
                    return !InVehicle;
                case Btn.Gas: case Btn.Brake: case Btn.Handbrake: case Btn.Radio:
                    return InVehicle;
            }
            return false;
        }

        Vector2 Center(Btn b) => new Vector2(pos[(int)b].x * VW, pos[(int)b].y * VH);
        float Radius(Btn b) => radius[(int)b] * GameSettings.ButtonScale;

        int HitButton(Vector2 p)
        {
            for (int i = 0; i < (int)Btn.Count; i++)
            {
                var b = (Btn)i;
                if (!Visible(b)) continue;
                if ((p - Center(b)).magnitude <= Radius(b) * 1.1f) return i;
            }
            return -1;
        }

        static Vector2 ToGui(Vector2 screen) => new Vector2(screen.x / GuiScale, (Screen.height - screen.y) / GuiScale);

        void Update()
        {
            Array.Clear(heldNow, 0, heldNow.Length);
            Move = Vector2.zero;
            Look = Vector2.zero;

            ProcessTouches();
            if (!Application.isMobilePlatform) ProcessKeyboardMouse();

            SteerTilt = Mathf.Clamp(Input.acceleration.x * 2.2f, -1f, 1f);
            if (Move.sqrMagnitude > 1f) Move.Normalize();

            for (int i = 0; i < held.Length; i++)
            {
                down[i] = heldNow[i] && !held[i];
                held[i] = heldNow[i];
            }
        }

        void ProcessTouches()
        {
            float sens = 0.16f * GameSettings.LookSensitivity;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                Vector2 p = ToGui(t.position);
                int id = t.fingerId;

                switch (t.phase)
                {
                    case TouchPhase.Began:
                        if (EditMode)
                        {
                            editBtn = HitButton(p);
                            if (editBtn >= 0) editFinger = id;
                            break;
                        }
                        if (Hidden) break;
                        int hit = HitButton(p);
                        if (hit >= 0) btnFinger[hit] = id;
                        else if (joyFinger < 0 && p.x < VW * 0.45f && p.y > VH * 0.3f)
                        {
                            joyFinger = id; joyOrigin = p; joyCurrent = p;
                        }
                        else if (lookFinger < 0) lookFinger = id;
                        break;

                    case TouchPhase.Moved:
                    case TouchPhase.Stationary:
                        if (EditMode && id == editFinger && editBtn >= 0)
                        {
                            pos[editBtn] = new Vector2(Mathf.Clamp01(p.x / VW), Mathf.Clamp01(p.y / VH));
                            break;
                        }
                        if (id == joyFinger) joyCurrent = p;
                        // Look with a free finger, or by dragging from the fire button (aim while shooting)
                        if (id == lookFinger || id == btnFinger[(int)Btn.Fire])
                        {
                            Vector2 d = t.deltaPosition / GuiScale * sens;
                            Look += new Vector2(d.x, GameSettings.InvertY ? -d.y : d.y);
                        }
                        break;

                    case TouchPhase.Ended:
                    case TouchPhase.Canceled:
                        if (id == editFinger) { editFinger = -1; editBtn = -1; SaveLayout(); }
                        if (id == joyFinger) joyFinger = -1;
                        if (id == lookFinger) lookFinger = -1;
                        for (int b = 0; b < btnFinger.Length; b++) if (btnFinger[b] == id) btnFinger[b] = -1;
                        break;
                }
            }

            for (int b = 0; b < btnFinger.Length; b++)
            {
                if (btnFinger[b] >= 0 && !Visible((Btn)b)) btnFinger[b] = -1;
                if (btnFinger[b] >= 0) heldNow[b] = true;
            }

            if (joyFinger >= 0 && !Hidden)
            {
                Vector2 v = (joyCurrent - joyOrigin) / JoyRadius;
                if (v.magnitude > 1f) v.Normalize();
                if (v.magnitude < 0.12f) v = Vector2.zero;
                Move += new Vector2(v.x, -v.y);
            }
        }

        void ProcessKeyboardMouse()
        {
            if (Hidden && !Input.GetKey(KeyCode.Escape)) return;
            Vector2 k = Vector2.zero;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) k.x -= 1;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) k.x += 1;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) k.y += 1;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) k.y -= 1;
            Move += k;

            Vector3 m = Input.mousePosition;
            if (Input.GetMouseButton(1) && Input.touchCount == 0)
            {
                Vector2 d = (Vector2)(m - lastMouse) * 0.25f * GameSettings.LookSensitivity;
                Look += new Vector2(d.x, GameSettings.InvertY ? -d.y : d.y);
            }
            lastMouse = m;

            void Key(Btn b, bool v) { if (v && Visible(b)) heldNow[(int)b] = true; }
            bool overUi = Input.mousePosition.x > Screen.width * 0.6f && Input.mousePosition.y > Screen.height * 0.85f;
            Key(Btn.Fire, Input.GetMouseButton(0) && Input.touchCount == 0 && !overUi);
            Key(Btn.Jump, Input.GetKey(KeyCode.Space));
            Key(Btn.Sprint, Input.GetKey(KeyCode.LeftShift));
            Key(Btn.Interact, Input.GetKey(KeyCode.F));
            Key(Btn.Cover, Input.GetKey(KeyCode.C));
            Key(Btn.Ability, Input.GetKey(KeyCode.Q));
            Key(Btn.Weapon, Input.GetKey(KeyCode.Tab));
            Key(Btn.Switch, Input.GetKey(KeyCode.X));
            Key(Btn.Pause, Input.GetKey(KeyCode.Escape) || Input.GetKey(KeyCode.P));
            Key(Btn.Gas, Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow));
            Key(Btn.Brake, Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow));
            Key(Btn.Handbrake, Input.GetKey(KeyCode.Space));
            Key(Btn.Radio, Input.GetKey(KeyCode.R));
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            joyFinger = lookFinger = editFinger = -1;
            for (int b = 0; b < btnFinger.Length; b++) btnFinger[b] = -1;
        }

        // ---------- Drawing ----------
        void OnGUI()
        {
            GUI.depth = 2;
            if (Hidden && !EditMode) return;
            GUI.matrix = Matrix4x4.Scale(new Vector3(GuiScale, GuiScale, 1f));
            if (labelStyle == null)
                labelStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 22,
                    normal = { textColor = Color.white }
                };

            float a = GameSettings.ButtonOpacity;
            bool wasHidden = Hidden;
            if (EditMode) Hidden = false;

            // Joystick
            if (!EditMode)
            {
                Vector2 basePos = joyFinger >= 0 ? joyOrigin : new Vector2(VW * 0.14f, VH * 0.74f);
                Vector2 knob = joyFinger >= 0 ? joyOrigin + Vector2.ClampMagnitude(joyCurrent - joyOrigin, JoyRadius) : basePos;
                DrawCircle(basePos, JoyRadius, new Color(1f, 1f, 1f, a * 0.35f));
                DrawCircle(knob, 52f, new Color(1f, 0.4f, 0.75f, a + 0.2f));
            }

            for (int i = 0; i < (int)Btn.Count; i++)
            {
                var b = (Btn)i;
                bool vis = EditMode ? (InVehicle ? Visible(b) : Visible(b)) : Visible(b);
                if (!vis) continue;
                Vector2 c = Center(b);
                float r = Radius(b);
                Color col = b == Btn.Fire || b == Btn.Gas ? new Color(1f, 0.3f, 0.55f) :
                            b == Btn.Ability ? new Color(0.3f, 0.9f, 1f) : new Color(0.15f, 0.12f, 0.25f);
                col.a = held[i] ? Mathf.Min(1f, a + 0.35f) : a;
                if (b == Btn.Ability && GameManager.Instance && !GameManager.Instance.AbilityReady)
                    col = new Color(0.3f, 0.3f, 0.35f, a);
                DrawCircle(c, r, col);
                labelStyle.fontSize = Mathf.RoundToInt(Mathf.Clamp(r * 0.32f, 16f, 28f));
                GUI.Label(new Rect(c.x - r, c.y - r, r * 2f, r * 2f), Labels[i], labelStyle);
            }

            if (EditMode)
            {
                GUI.Label(new Rect(0, 140, VW, 60), "Drag the buttons to move them", labelStyle);
                if (GUI.Button(new Rect(VW * 0.5f - 230, 210, 220, 80), "Done")) { EditMode = false; SaveLayout(); }
                if (GUI.Button(new Rect(VW * 0.5f + 10, 210, 220, 80), "Reset")) { ResetLayout(); SaveLayout(); }
            }
            Hidden = wasHidden;
        }

        public static void DrawCircle(Vector2 c, float r, Color col)
        {
            var old = GUI.color;
            GUI.color = col;
            GUI.DrawTexture(new Rect(c.x - r, c.y - r, r * 2f, r * 2f), UITextures.Circle);
            GUI.color = old;
        }
    }
}
