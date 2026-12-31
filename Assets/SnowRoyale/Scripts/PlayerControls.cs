using UnityEngine;
using UnityEngine.InputSystem;

namespace SnowRoyale
{
    /// <summary>
    /// Touch sticks and buttons on phones, WASD and mouse on computers. The space bar jumps, and Q or the
    /// right mouse button rolls. A game controller works too: sticks, right trigger to shoot, A to jump, B to roll, X to
    /// reload, Y to take a gun, Start for the settings and Select for the map. PadMenu does the pages.
    /// </summary>
    public sealed class PlayerControls : MonoBehaviour
    {
        [SerializeField] VirtualStick moveStick;
        [SerializeField] VirtualStick aimStick;
        [Tooltip("Shoots where the yeti looks, or at the locked enemy, for as long as it is held.")]
        [SerializeField] HoldButton shootButton;
        [Tooltip("Rolls where the move stick points.")]
        [SerializeField] HoldButton rollButton;
        [SerializeField] HoldButton jumpButton;
        [Tooltip("Puts a new magazine into the gun.")]
        [SerializeField] HoldButton reloadButton;
        [SerializeField] GameObject touchRoot;
        [Tooltip("Show the touch sticks in the Editor so they can be tried with a mouse.")]
        [SerializeField] bool forceTouch;

        bool touch;
        AimAssist assist;
        CanvasRenderer rollLook, reloadLook, jumpLook;
        bool padInUse;
        /// <summary>This long after the mouse was moved the player still counts as aiming by hand, in seconds.</summary>
        const float MouseRests = 0.5f;
        float mouseMoved = -9f;

        public bool SwapPressed { get; private set; }

        public void Init(AimAssist help)
        {
            assist = help;
            rollLook = rollButton.GetComponent<CanvasRenderer>();
            reloadLook = reloadButton.GetComponent<CanvasRenderer>();
            jumpLook = jumpButton.GetComponent<CanvasRenderer>();
            touch = forceTouch || Application.isMobilePlatform;
            touchRoot.SetActive(touch);
        }

        public void Drive(Combatant player, CameraRig rig, float dt)
        {
            Camera view = rig.View;
            Vector2 move = moveStick.Value;
            Vector2 aim = aimStick.Value;
            bool shoot = shootButton.IsHeld;
            bool fire = shoot || aim.sqrMagnitude > 0.2f;
            bool dodge = rollButton.TakePress(), jump = jumpButton.TakePress();
            if (reloadButton.TakePress()) player.Reload();
            // Pale while there is nothing to reload.
            if (touch) reloadLook.SetAlpha(player.IsReloading || player.Ammo >= player.Weapon.magazine ? 0.35f : 1f);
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
                jump |= keys.spaceKey.wasPressedThisFrame;
                dodge |= keys.qKey.wasPressedThisFrame;
            }
            ReadPad(player, ref move, ref aim, ref fire, ref dodge, ref jump);

            Vector3 aimWorld = new Vector3(aim.x, 0f, aim.y);
            // Pushing the stick further throws a grenade further, up to the edge of the screen.
            float distance = aimWorld.sqrMagnitude < 0.01f ? 0f
                : rig.EdgeDistance(player.Weapon, aimWorld.normalized) * Mathf.InverseLerp(0.35f, 1f, aim.magnitude);
            bool pointing = true;
            Mouse mouse = Mouse.current;
            if (!touch && !padInUse && mouse != null)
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
                dodge |= mouse.rightButton.wasPressedThisFrame;
                if (mouse.delta.ReadValue().sqrMagnitude > 4f) mouseMoved = Time.time;
                pointing = Time.time - mouseMoved < MouseRests;
            }

            assist.Guide(player, pointing, ref aimWorld, ref distance, dt);
            if (fire && aimWorld.sqrMagnitude < 0.01f)
            {
                // The shoot button alone fires the way the yeti looks. Grenades then land in the middle of the way out.
                aimWorld = Quaternion.Euler(0f, player.Yaw, 0f) * Vector3.forward;
                distance = rig.EdgeDistance(player.Weapon, aimWorld) * 0.5f;
            }

            move = Vector2.ClampMagnitude(move, 1f);
            var wish = new Vector3(move.x, 0f, move.y);
            player.MoveInput = wish;
            player.AimInput = aimWorld.sqrMagnitude > 0.01f ? aimWorld.normalized : Vector3.zero;
            player.AimDistance = distance;
            player.WantsFire = fire;
            if (jump) player.Jump();
            if (touch) jumpLook.SetAlpha(player.CanJump ? 1f : 0.35f);
            // The stick is already turned the way the camera looks, so left on the stick is left on the screen.
            if (player.Roll == null) return;
            if (dodge) player.Roll.Press(wish);
            // The button is pale until the next roll is ready.
            if (touch) rollLook.SetAlpha(Mathf.Lerp(0.35f, 1f, player.Roll.Readiness));
        }

        /// <summary>A game controller. Whatever was touched last, controller or mouse, does the aiming.</summary>
        void ReadPad(Combatant player, ref Vector2 move, ref Vector2 aim, ref bool fire, ref bool dodge, ref bool jump)
        {
            Gamepad pad = Gamepad.current;
            if (pad == null) { padInUse = false; return; }
            if (PadMenu.IsOpen) return;
            Vector2 left = pad.leftStick.ReadValue(), right = pad.rightStick.ReadValue();
            if (left.sqrMagnitude > 0.1f || right.sqrMagnitude > 0.1f || pad.rightTrigger.ReadValue() > 0.4f) padInUse = true;
            Mouse mouse = Mouse.current;
            if (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 9f || mouse.leftButton.isPressed)) padInUse = false;
            if (!padInUse) return;

            move += left;
            if (right.sqrMagnitude > 0.06f) aim = right;
            fire = pad.rightTrigger.ReadValue() > 0.4f;
            dodge |= pad.buttonEast.wasPressedThisFrame;
            jump |= pad.buttonSouth.wasPressedThisFrame;
            if (pad.buttonWest.wasPressedThisFrame) player.Reload();
            SwapPressed |= pad.buttonNorth.wasPressedThisFrame;
        }
    }
}
