using UnityEngine;
using UnityEngine.InputSystem;

namespace SnowRoyale
{
    /// <summary>Touch sticks on phones, WASD and mouse on computers.</summary>
    public sealed class PlayerControls : MonoBehaviour
    {
        [SerializeField] VirtualStick moveStick;
        [SerializeField] VirtualStick aimStick;
        [SerializeField] GameObject touchRoot;
        [Tooltip("Show the touch sticks in the Editor so they can be tried with a mouse.")]
        [SerializeField] bool forceTouch;

        bool touch;

        public bool SwapPressed { get; private set; }

        public void Init()
        {
            touch = forceTouch || Application.isMobilePlatform;
            touchRoot.SetActive(touch);
        }

        public void Drive(Combatant player, CameraRig rig)
        {
            Camera view = rig.View;
            Vector2 move = moveStick.Value;
            Vector2 aim = aimStick.Value;
            bool fire = aim.sqrMagnitude > 0.2f;
            SwapPressed = false;

            Keyboard keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.wKey.isPressed || keys.upArrowKey.isPressed) move.y += 1f;
                if (keys.sKey.isPressed || keys.downArrowKey.isPressed) move.y -= 1f;
                if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) move.x += 1f;
                if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) move.x -= 1f;
                if (keys.rKey.wasPressedThisFrame) player.Reload();
                SwapPressed = keys.eKey.wasPressedThisFrame;
            }

            Vector3 aimWorld = new Vector3(aim.x, 0f, aim.y);
            // Pushing the stick further throws a grenade further, up to the edge of the screen.
            float distance = aimWorld.sqrMagnitude < 0.01f ? 0f
                : rig.EdgeDistance(player.Weapon, aimWorld.normalized) * Mathf.InverseLerp(0.35f, 1f, aim.magnitude);
            Mouse mouse = Mouse.current;
            if (!touch && mouse != null)
            {
                Ray ray = view.ScreenPointToRay(mouse.position.ReadValue());
                // Find the snow under the mouse. On a hill the first guess is off, so guess again from there.
                Vector3 pointed = player.Position;
                for (int i = 0; i < 5; i++)
                {
                    Vector3 chest = GroundMap.OnGround(pointed, Combatant.MuzzleHeight);
                    if (!new Plane(Vector3.up, chest).Raycast(ray, out float away)) break;
                    pointed = ray.GetPoint(away);
                }
                aimWorld = pointed - player.Position;
                aimWorld.y = 0f;
                distance = aimWorld.magnitude;
                fire = mouse.leftButton.isPressed;
            }

            move = Vector2.ClampMagnitude(move, 1f);
            player.MoveInput = new Vector3(move.x, 0f, move.y);
            player.AimInput = aimWorld.sqrMagnitude > 0.01f ? aimWorld.normalized : Vector3.zero;
            player.AimDistance = distance;
            player.WantsFire = fire;
        }
    }
}
