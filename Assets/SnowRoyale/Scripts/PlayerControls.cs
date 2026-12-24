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

        public void Drive(Combatant player, Camera view)
        {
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
            Mouse mouse = Mouse.current;
            if (!touch && mouse != null)
            {
                Ray ray = view.ScreenPointToRay(mouse.position.ReadValue());
                if (new Plane(Vector3.up, player.Position + Vector3.up).Raycast(ray, out float distance))
                {
                    aimWorld = ray.GetPoint(distance) - player.Position;
                    aimWorld.y = 0f;
                }
                fire = mouse.leftButton.isPressed;
            }

            move = Vector2.ClampMagnitude(move, 1f);
            player.MoveInput = new Vector3(move.x, 0f, move.y);
            player.AimInput = aimWorld.sqrMagnitude > 0.01f ? aimWorld.normalized : Vector3.zero;
            player.WantsFire = fire;
        }
    }
}
