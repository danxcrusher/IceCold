using UnityEngine;

namespace SnowRoyale
{
    /// <summary>Shows the speed in a corner of test builds, so it can be read off a real phone. Players never see it.</summary>
    public sealed class SpeedLabel : MonoBehaviour
    {
        public FramePace Pace { get; set; }

        GUIStyle style;
        string text = string.Empty;
        float time, worst;
        int frames;

        void Update()
        {
            time += Time.unscaledDeltaTime;
            worst = Mathf.Max(worst, Time.unscaledDeltaTime);
            frames++;
            if (time < 1f) return;
            text = $"v{Application.version}  {frames / time:0} fps (aim {Pace.Target})  slowest {worst * 1000f:0} ms  sharp {Pace.Scale:0.00}\n"
                + $"{SystemInfo.deviceModel}  {SystemInfo.graphicsDeviceName}  {SystemInfo.systemMemorySize / 1024f:0.0} GB";
            if (NetMatch.Current != null) text += $"\nonline: others shown {NetMatch.Current.WorstDelay * 1000f:0} ms late";
            time = worst = 0f;
            frames = 0;
        }

        void OnGUI()
        {
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleLeft, fontSize = Mathf.Max(12, Screen.height / 32) };
                style.normal.textColor = Color.white;
            }
            Vector2 size = style.CalcSize(new GUIContent(text));
            // Under the player count, above the thumbs. Drawn twice because one box is too see-through on white snow.
            var spot = new Rect(Screen.safeArea.x + 8f, Screen.height * 0.13f, size.x, size.y);
            GUI.Box(spot, GUIContent.none, style);
            GUI.Label(spot, text, style);
        }
    }
}
