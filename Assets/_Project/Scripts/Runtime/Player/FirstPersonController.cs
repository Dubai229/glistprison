using UnityEngine;
using UnityEngine.InputSystem;

namespace GlistPrison.Player
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField] private Transform hands;
        [SerializeField] private GameObject worldModel;
        [SerializeField] private float walkSpeed = 3.8f;
        [SerializeField] private float sprintSpeed = 6f;
        [SerializeField] private float sensitivity = 0.1f;
        private CharacterController motor;
        private AudioListener listener;
        private float verticalSpeed;
        private float pitch;
        private float stride;
        private bool hasControl;
        private IPrisonInteractable target;

        public bool HasControl => hasControl;
        public bool IsCrouching { get; private set; }
        public float Pitch => pitch;
        public Camera ViewCamera => viewCamera;

        private void Awake()
        {
            motor = GetComponent<CharacterController>();
            if (viewCamera != null)
                listener = viewCamera.GetComponent<AudioListener>();
            SetControl(false);
        }

        public void SetControl(bool enabled)
        {
            hasControl = enabled;
            if (viewCamera != null) viewCamera.enabled = enabled;
            if (listener != null) listener.enabled = enabled;
            if (hands != null) hands.gameObject.SetActive(enabled);
            if (worldModel != null) worldModel.SetActive(!enabled);
            if (motor != null) motor.enabled = enabled;
            target = null;
        }

        private void Update()
        {
            if (!hasControl || Keyboard.current == null || Mouse.current == null)
                return;
            var keyboard = Keyboard.current;
            if (keyboard.escapeKey.wasPressedThisFrame)
                ReleaseCursor();
            if (keyboard.tabKey.wasPressedThisFrame)
            {
                bool capture = Cursor.lockState != CursorLockMode.Locked;
                Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !capture;
            }
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                Move(Vector2.zero, false, false, false, Time.deltaTime);
                target = null;
                return;
            }

            Vector2 look = Mouse.current.delta.ReadValue() * sensitivity;
            transform.Rotate(0, look.x, 0);
            pitch = Mathf.Clamp(pitch - look.y, -80, 80);
            Vector2 axes = new((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
                (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
            Move(axes, keyboard.leftShiftKey.isPressed, keyboard.leftCtrlKey.isPressed,
                keyboard.spaceKey.wasPressedThisFrame, Time.deltaTime);

            target = null;
            if (Physics.Raycast(viewCamera.transform.position, viewCamera.transform.forward, out var hit, 2.8f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                target = hit.collider.GetComponentInParent<IPrisonInteractable>();
            if (target != null && keyboard.eKey.wasPressedThisFrame)
                target.Interact(this);
        }

        // Kept independent of devices so movement can also be driven by replay/tests.
        public void Move(Vector2 axes, bool sprint, bool crouch, bool jump, float deltaTime)
        {
            if (motor == null || !motor.enabled || deltaTime <= 0)
                return;
            if (!crouch && IsCrouching)
            {
                Vector3 bottom = transform.position + Vector3.up * 0.35f;
                Vector3 top = transform.position + Vector3.up * 1.5f;
                crouch = Physics.CheckCapsule(bottom, top, 0.3f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);
                // Ignore our own character collider when testing the standing space.
                if (crouch)
                {
                    motor.enabled = false;
                    crouch = Physics.CheckCapsule(bottom, top, 0.3f, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore);
                    motor.enabled = true;
                }
            }
            IsCrouching = crouch;
            motor.height = crouch ? 1.1f : 1.85f;
            motor.center = Vector3.up * (motor.height / 2);
            if (motor.isGrounded && verticalSpeed < 0) verticalSpeed = -2;
            if (jump && motor.isGrounded && !crouch) verticalSpeed = 5;
            verticalSpeed += Physics.gravity.y * deltaTime;
            float speed = crouch ? 1.9f : sprint ? sprintSpeed : walkSpeed;
            Vector2 input = Vector2.ClampMagnitude(axes, 1);
            Vector3 movement = transform.right * input.x + transform.forward * input.y;
            motor.Move((movement * speed + Vector3.up * verticalSpeed) * deltaTime);

            stride += input.magnitude * speed * deltaTime * 2.2f;
            float bob = motor.isGrounded ? Mathf.Sin(stride * 2) * input.magnitude * 0.018f : 0;
            if (viewCamera != null)
            {
                viewCamera.transform.localPosition = Vector3.Lerp(viewCamera.transform.localPosition,
                    Vector3.up * ((crouch ? 0.92f : 1.62f) + bob), 14 * deltaTime);
                viewCamera.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            }
            if (hands != null)
                hands.localRotation = Quaternion.Euler(Mathf.Sin(stride) * input.magnitude * 3, 0,
                    Mathf.Sin(stride * 0.5f) * input.magnitude * 2);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && hasControl) ReleaseCursor();
        }

        private void OnDisable()
        {
            if (hasControl) ReleaseCursor();
        }

        private static void ReleaseCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnGUI()
        {
            if (!hasControl) return;
            GUI.Label(new Rect(20, Screen.height - 44, Screen.width - 40, 35),
                "WASD — ходить   Shift — бег   Ctrl — присесть   Space — прыжок   E — действие   Tab — мышь   Esc — меню");
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                GUI.Label(new Rect(Screen.width / 2f - 4, Screen.height / 2f - 10, 20, 20), "+");
                if (target != null)
                    GUI.Box(new Rect(Screen.width / 2f - 170, Screen.height / 2f + 36, 340, 32), "[E] " + target.Prompt);
            }
            else
                GUI.Box(new Rect(Screen.width / 2f - 180, Screen.height / 2f - 20, 360, 40), "Tab — начать прогулку по тюрьме");
        }
    }

    public interface IPrisonInteractable
    {
        string Prompt { get; }
        void Interact(FirstPersonController actor);
    }
}
