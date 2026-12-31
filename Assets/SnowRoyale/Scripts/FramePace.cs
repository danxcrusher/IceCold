using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SnowRoyale
{
    /// <summary>
    /// Keeps the game smooth on every phone. It starts as fast as the screen allows. When the phone cannot keep up,
    /// it first draws the world with fewer pixels, and if that does not help it picks a slower but steady speed:
    /// 120, then 60, then 30 pictures a second. The text and buttons always stay sharp.
    /// </summary>
    public sealed partial class FramePace
    {
        // Lines of pixels on the short side of the screen, sharpest first.
        static readonly int[] Sharpness = { 1080, 900, 720, 600, 500 };
        const float Settling = 2f;
        const float Window = 1f;
        /// <summary>A frame this long is loading or a pause, and says nothing about the phone's speed.</summary>
        const float Hiccup = 0.25f;

        // What this phone could handle in the last match, so the next one starts smooth. Zero before the first.
        [AutoStaticsCleanup] static int knownTarget;
        [AutoStaticsCleanup] static int knownSharp;
        [AutoStaticsCleanup] static int knownExtras;

        int sharp;
        int extras;
        bool limit;
        float waitUntil, windowTime, before;
        int windowFrames, slowWindows;
        bool watching;
        /// <summary>What the player chose in the settings stays, even on a slow phone.</summary>
        bool chosenLook, chosenSpeed;

        /// <summary>Pictures a second we are aiming for.</summary>
        public int Target { get; private set; }
        public float Scale { get; private set; } = 1f;

        /// <summary>Picks a starting point for this device.</summary>
        public void Begin()
        {
            RuntimePlatform platform = Application.platform;
            bool phone = platform == RuntimePlatform.Android || platform == RuntimePlatform.IPhonePlayer;
            extras = 2;
            if (phone) Watch(ScreenSpeed(), SystemInfo.systemMemorySize, true);
            // A browser already draws in step with the screen, so only the sharpness can change.
            else if (platform == RuntimePlatform.WebGLPlayer) Watch(60, SystemInfo.systemMemorySize, false);
            // Without a limit a computer draws as fast as it can, which only makes it hot and slow.
            else if (Application.isEditor) Application.targetFrameRate = Target = 60;
            else QualitySettings.vSyncCount = 1;
            Choose();
        }

        /// <summary>Uses what the player chose in the settings. Call it again after a change.</summary>
        public void Choose()
        {
            int look = (int)GameSettings.Get(Setting.Quality), speed = (int)GameSettings.Get(Setting.Speed);
            chosenLook = look > 0;
            bool hadSpeed = chosenSpeed;
            chosenSpeed = speed > 0 && limit;
            if (chosenLook)
            {
                extras = look - 1;
                SnowLight.SetExtras(extras);
                SetSharpness(look == 3 ? 0 : look == 2 ? 1 : 3);
            }
            else SnowLight.SetExtras(extras);
            if (chosenSpeed) SetTarget(speed);
            else if (hadSpeed) SetTarget(60);
            before = 0f;
            Restart(Settling);
        }

        /// <param name="setSpeed">False when something else decides the speed.</param>
        public void Watch(int screenSpeed, int memory, bool setSpeed)
        {
            bool strong = memory >= 5500, middle = memory >= 3500;
            limit = setSpeed;
            SetTarget(strong && screenSpeed >= 110 ? 120 : strong && screenSpeed >= 85 ? 90 : 60);
            // 720 is sharp enough for the small, cheap screens these phones have.
            SetSharpness(strong ? 0 : middle ? 1 : 2);
            // Only phones with plenty of power begin with every light effect, and a web page never does.
            extras = setSpeed && memory >= 7500 ? 2 : strong || !setSpeed && !Application.isMobilePlatform ? 1 : 0;
            if (knownTarget > 0)
            {
                SetTarget(knownTarget);
                SetSharpness(knownSharp);
                extras = knownExtras;
            }
            SnowLight.SetExtras(extras);
            waitUntil = Time.unscaledTime + Settling;
            watching = true;
        }

        /// <summary>The fastest the screen can go. Many phones report 60 until a game asks for more.</summary>
        static int ScreenSpeed()
        {
            double best = Screen.currentResolution.refreshRateRatio.value;
            foreach (Resolution r in Screen.resolutions) best = System.Math.Max(best, r.refreshRateRatio.value);
            return Mathf.RoundToInt((float)best);
        }

        void SetTarget(int speed)
        {
            Target = speed;
            if (limit) Application.targetFrameRate = speed;
        }

        void SetSharpness(int step)
        {
            sharp = step;
            int lines = Mathf.Max(1, Mathf.Min(Screen.width, Screen.height));
            Scale = Mathf.Clamp((float)Sharpness[step] / lines, 0.4f, 1f);
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline) pipeline.renderScale = Scale;
        }

        /// <summary>True when the next step really draws fewer pixels on this screen.</summary>
        bool CanDrawLess() => sharp + 1 < Sharpness.Length && Scale > 0.41f;

        public void Tick(float frame)
        {
            if (!watching || Time.unscaledTime < waitUntil) return;
            if (frame > Hiccup) { Restart(0.5f); return; }
            windowTime += frame;
            windowFrames++;
            if (windowTime < Window) return;

            float average = windowTime / windowFrames;
            windowTime = 0f;
            windowFrames = 0;
            slowWindows = average * Target > 1.06f ? slowWindows + 1 : 0;
            // One slow second can happen to anybody. Two in a row is a phone that needs help.
            if (slowWindows >= 2) Help(average);
        }

        void Help(float average)
        {
            // If fewer pixels made no difference last time, the phone's brain is the slow part and not its graphics.
            bool useless = before > 0f && average > before * 0.93f;
            // Beautiful light is the first thing to go. Smooth play matters more.
            if (chosenLook && (chosenSpeed || !limit || Target <= 30)) return;
            if (extras > 0 && !chosenLook)
            {
                extras--;
                SnowLight.SetExtras(extras);
                // Changing the light also changes how the picture is made, so the sharpness has to be set again.
                SetSharpness(sharp);
            }
            else if (CanDrawLess() && !useless && !chosenLook)
            {
                before = average;
                do SetSharpness(sharp + 1); while (Scale >= 1f && CanDrawLess());
            }
            else if (Target > 30 && limit && !chosenSpeed)
            {
                // Give back the sharpness that did not help.
                if (useless && sharp > 0 && !chosenLook) SetSharpness(sharp - 1);
                before = 0f;
                SetTarget(Target > 60 ? 60 : 30);
            }
            knownTarget = Target;
            knownSharp = sharp;
            knownExtras = extras;
            Restart(0.5f);
        }

        void Restart(float seconds)
        {
            waitUntil = Time.unscaledTime + seconds;
            windowTime = 0f;
            windowFrames = slowWindows = 0;
        }
    }
}
