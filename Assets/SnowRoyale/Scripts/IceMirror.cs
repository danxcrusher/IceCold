using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SnowRoyale
{
    /// <summary>
    /// Mirrors yetis and trees in the frozen lake (a planar reflection). A second camera looks from under the ice,
    /// and the ground's shader lays its picture on the ice. It rests while the lake is not on the screen.
    /// </summary>
    public sealed class IceMirror : MonoBehaviour
    {
        const int Lines = 360;
        static readonly int PictureId = Shader.PropertyToID("_IceMirror");
        static readonly int OnId = Shader.PropertyToID("_IceMirrorOn");

        [SerializeField] Camera view;
        [SerializeField] Vector2 lake;
        [Tooltip("Metres from the middle of the lake to its furthest shore, and some more for the size of the screen.")]
        [SerializeField] float reach = 115f;
        [Tooltip("Everything that stands on the ground, but not the ground itself.")]
        [SerializeField] LayerMask seen;

        Camera under;
        RenderTexture picture;
        float level;

        void Start() => level = GroundMap.Height(new Vector3(lake.x, 0f, lake.y));

        // After the camera has moved.
        void LateUpdate()
        {
            Vector3 eye = view.transform.position;
            bool near = (new Vector2(eye.x, eye.z) - lake).magnitude < reach;
            if (near) Look();
            if (under != null) under.enabled = near;
            Shader.SetGlobalFloat(OnId, near ? 1f : 0f);
        }

        void Look()
        {
            if (under == null)
            {
                under = new GameObject("Ice Mirror View").AddComponent<Camera>();
                under.transform.SetParent(transform, false);
                under.clearFlags = CameraClearFlags.SolidColor;
                under.backgroundColor = Color.clear;
                under.allowHDR = under.allowMSAA = false;
                under.cullingMask = seen;
                under.depth = view.depth - 1f;
                UniversalAdditionalCameraData about = under.GetUniversalAdditionalCameraData();
                about.renderShadows = false;
                about.requiresDepthOption = about.requiresColorOption = CameraOverrideOption.Off;
                // The second renderer in the list is the simple one, without ambient occlusion.
                about.SetRenderer(1);
            }
            int width = Mathf.Max(1, Mathf.RoundToInt(Lines * view.aspect));
            if (picture == null || picture.width != width)
            {
                Release();
                picture = new RenderTexture(width, Lines, 16, RenderTextureFormat.ARGB32) { name = "Ice Mirror" };
                under.targetTexture = picture;
                Shader.SetGlobalTexture(PictureId, picture);
            }
            // Turn the world upside down at the height of the ice.
            var flip = Matrix4x4.identity;
            flip.m11 = -1f;
            flip.m13 = 2f * level;
            under.transform.position = flip.MultiplyPoint(view.transform.position);
            under.worldToCameraMatrix = view.worldToCameraMatrix * flip;
            // Also swap left and right. Without this every surface would show its back.
            under.projectionMatrix = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f)) * view.projectionMatrix;
        }

        void OnDisable()
        {
            if (under != null) under.enabled = false;
            Shader.SetGlobalFloat(OnId, 0f);
        }

        void OnDestroy() => Release();

        void Release()
        {
            if (picture == null) return;
            if (under != null) under.targetTexture = null;
            picture.Release();
            Destroy(picture);
            picture = null;
        }
    }
}
