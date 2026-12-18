using UnityEngine;

namespace Vaca.Conveyors
{
    public class GameHud : MonoBehaviour
    {
        public PlacementController Placement;
        public ConveyorSimulation Simulation;
        public ConveyorLibrary Library;

        GUIStyle title;
        GUIStyle body;
        GUIStyle button;
        GUIStyle helpStyle;
        bool stylesReady;

        public static float UiScale => Mathf.Clamp(Mathf.Min(Screen.height / 780f, Screen.width / 1100f), 0.72f, 1.45f);

        public static Rect PanelRect
        {
            get
            {
                Layout(out Rect panel, out _);
                return panel;
            }
        }

        public static Rect HelpRect
        {
            get
            {
                Layout(out _, out Rect help);
                return help;
            }
        }

        static void Layout(out Rect panel, out Rect help)
        {
            float scale = UiScale;
            const float margin = 12f;
            float helpHeight = 52f * scale;
            float panelWidth = Mathf.Min(330f * scale, Screen.width - margin * 2f);
            float panelHeight = Mathf.Min(400f * scale, Screen.height - margin * 2f - helpHeight - 8f);
            panel = new Rect(margin, margin, Mathf.Max(220f, panelWidth), Mathf.Max(180f, panelHeight));
            float helpWidth = Mathf.Min(Screen.width - margin * 2f, 820f * scale);
            help = new Rect(margin, panel.yMax + 8f, helpWidth, helpHeight);
        }

        public static bool CoversPointer()
        {
            Vector2 pointer = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            return PanelRect.Contains(pointer) || HelpRect.Contains(pointer);
        }

        void OnGUI()
        {
            if (Placement == null || Simulation == null)
                return;
            EnsureStyles();
            float scale = UiScale;
            title.fontSize = Mathf.RoundToInt(22f * scale);
            body.fontSize = Mathf.RoundToInt(15f * scale);
            button.fontSize = Mathf.RoundToInt(15f * scale);
            helpStyle.fontSize = Mathf.RoundToInt(14f * scale);

            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.1f, 0.11f, 0.13f, 0.94f);
            GUI.Box(PanelRect, GUIContent.none);
            GUI.Box(HelpRect, GUIContent.none);
            GUI.backgroundColor = previous;

            GUILayout.BeginArea(new Rect(PanelRect.x + 14f, PanelRect.y + 12f, PanelRect.width - 28f, PanelRect.height - 24f));
            GUILayout.Label("Conveyor line", title);
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            KindButton("1  Generic", ConveyorKind.Generic);
            KindButton("2  Short", ConveyorKind.Short);
            KindButton("3  Incline", ConveyorKind.Incline);
            GUILayout.EndHorizontal();
            GUILayout.Space(10f);
            GUILayout.Label("Belt speed  " + Simulation.SpeedMultiplier.ToString("0.00") + "x", body);
            Simulation.SpeedMultiplier = GUILayout.HorizontalSlider(Simulation.SpeedMultiplier, 0.25f, 2.5f, GUILayout.Height(22f * scale));
            GUILayout.Space(8f);
            if (GUILayout.Button("Build a demo line", button, GUILayout.Height(34f * scale)))
                Simulation.BuildDemo();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Undo", button, GUILayout.Height(32f * scale)))
                Simulation.Undo();
            if (GUILayout.Button("Clear", button, GUILayout.Height(32f * scale)))
                Simulation.ClearAll();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save", button, GUILayout.Height(32f * scale)))
                Simulation.SaveLayout();
            if (GUILayout.Button("Load", button, GUILayout.Height(32f * scale)))
                Simulation.LoadLayout();
            GUILayout.EndHorizontal();
            GUILayout.Space(10f);
            GUILayout.Label("Conveyors  " + Simulation.Segments.Count, body);
            GUILayout.Label("Products  " + Simulation.ProductCount, body);
            GUILayout.Space(8f);
            GUILayout.Label(Simulation.Status, body);
            GUILayout.Label(Placement.Hint, body);
            if (Library != null && !string.IsNullOrEmpty(Library.LoadErrors))
                GUILayout.Label(Library.LoadErrors, body);
            GUILayout.EndArea();

            GUILayout.BeginArea(new Rect(HelpRect.x + 12f, HelpRect.y + 6f, HelpRect.width - 24f, HelpRect.height - 8f));
            GUILayout.Label("Left click place    Right click remove    R rotate    Z undo\nAlt ignore snap    WASD pan    Right-drag look    Scroll zoom    F frame", helpStyle);
            GUILayout.EndArea();
        }

        void KindButton(string label, ConveyorKind kind)
        {
            bool available = Library == null || Library.HasConveyor(kind);
            Color previous = GUI.backgroundColor;
            if (Placement.Selected == kind)
                GUI.backgroundColor = new Color(0.95f, 0.62f, 0.22f);
            else if (!available)
                GUI.backgroundColor = new Color(0.35f, 0.35f, 0.35f);
            if (GUILayout.Button(label, button, GUILayout.Height(36f * UiScale)) && available)
                Placement.Select(kind);
            GUI.backgroundColor = previous;
        }

        void EnsureStyles()
        {
            if (stylesReady)
                return;
            title = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = true };
            body = new GUIStyle(GUI.skin.label) { wordWrap = true };
            button = new GUIStyle(GUI.skin.button) { wordWrap = true };
            helpStyle = new GUIStyle(GUI.skin.label) { wordWrap = true };
            title.normal.textColor = Color.white;
            body.normal.textColor = new Color(0.9f, 0.92f, 0.9f);
            helpStyle.normal.textColor = new Color(0.9f, 0.92f, 0.9f);
            stylesReady = true;
        }
    }
}
