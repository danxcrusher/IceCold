using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SnowRoyale
{
    /// <summary>
    /// The light of the game: sky light, sunbeams, colours, shadows and mirrors. FramePace decides how much of it
    /// this device can handle. 0: only what is free. 1: glitter, mirrored sky, sunbeams and colour grading.
    /// 2: also real soft shadows, dark corners (ambient occlusion) and yetis and trees mirrored in the ice.
    /// </summary>
    public sealed partial class SnowLight : MonoBehaviour
    {
        const string PlainSnow = "SNOW_PLAIN";

        [SerializeField] Camera view;
        [SerializeField] Light sun;
        [SerializeField] IceMirror mirror;
        [SerializeField] Renderer beams;
        [Tooltip("The round painted shadows, which real shadows replace.")]
        [SerializeField] GameObject paintedShadows;
        [Tooltip("The light of the whole sky, worked out from the sky picture by LightBuilder.")]
        [SerializeField] float[] skyLight;
        [Tooltip("The names of the quality settings without and with the heavy effects.")]
        [SerializeField] string lightQuality = "Mobile", fullQuality = "PC";

        [AutoStaticsCleanup] static SnowLight current;
        [AutoStaticsCleanup] static int extras = 2;

        /// <summary>True when fighters throw real shadows and need no painted ones.</summary>
        public static bool RealShadows => extras >= 2;

        /// <summary>How much of the light effects this device handles, 0 to 2.</summary>
        public static int Extras => extras;

        void Awake()
        {
            current = this;
            var probe = new SphericalHarmonicsL2();
            for (int i = 0; i < skyLight.Length; i++) probe[i / 9, i % 9] = skyLight[i];
            RenderSettings.ambientMode = AmbientMode.Custom;
            RenderSettings.ambientProbe = probe;
            Apply();
        }

        void OnDestroy() { if (current == this) current = null; }

        public static void SetExtras(int level)
        {
            extras = level;
            if (current != null) current.Apply();
        }

        void Apply()
        {
            int wanted = System.Array.IndexOf(QualitySettings.names, extras >= 2 ? fullQuality : lightQuality);
            if (wanted >= 0 && QualitySettings.GetQualityLevel() != wanted)
            {
                int sync = QualitySettings.vSyncCount;
                QualitySettings.SetQualityLevel(wanted, true);
                QualitySettings.vSyncCount = sync;
            }
            if (extras == 0) Shader.EnableKeyword(PlainSnow);
            else Shader.DisableKeyword(PlainSnow);
            sun.shadows = extras >= 2 ? LightShadows.Soft : LightShadows.None;
            paintedShadows.SetActive(extras < 2);
            beams.enabled = extras >= 1;
            view.GetUniversalAdditionalCameraData().renderPostProcessing = extras >= 1;
            mirror.enabled = extras >= 2;
        }
    }
}
