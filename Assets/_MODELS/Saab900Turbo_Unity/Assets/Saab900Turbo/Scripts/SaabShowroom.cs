using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Saab900Turbo
{
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class SaabShowroom : MonoBehaviour
    {
        [SerializeField] private Transform car;
        [SerializeField] private Vector3 carForward = Vector3.forward;
        [SerializeField] private Vector3 driverSide = Vector3.left;
        [SerializeField] private SaabDoor[] doors;
        private Camera view;
        private Vector3 aim, destination, targetAim;
        private float yaw = -41f, pitch = 18f, distance = 5.9f;
        private bool cockpit;
        private SaabDoor hovered;
#if ENABLE_LEGACY_INPUT_MANAGER && !ENABLE_INPUT_SYSTEM
        private Vector2 previousPointer;
        private bool wasDragging;
#endif

        public void Configure(Transform vehicle, Vector3 forward, Vector3 driver, SaabDoor[] interactables)
        {
            car = vehicle;
            carForward = forward;
            driverSide = driver;
            doors = interactables;
        }

        private void Start()
        {
            view = GetComponent<Camera>();
            SetView(0);
            transform.position = destination;
            aim = targetAim;
            transform.LookAt(aim);
        }

        private void Update()
        {
            if (!car)
                return;

            ReadInput(out Vector2 pointer, out Vector2 drag, out float zoom, out bool click, out bool interact);
            if (!cockpit)
            {
                yaw += drag.x * .23f;
                pitch = Mathf.Clamp(pitch - drag.y * .20f, 6f, 75f);
                distance = Mathf.Clamp(distance - zoom, 2.9f, 10f);
                UpdateOrbit();
            }

            float snap = 1f - Mathf.Exp(-11f * Time.unscaledDeltaTime);
            transform.position = Vector3.Lerp(transform.position, destination, snap);
            aim = Vector3.Lerp(aim, targetAim, snap);
            if ((aim - transform.position).sqrMagnitude > .001f)
                transform.LookAt(aim, Vector3.up);

            bool overPanel = new Rect(12, 12, 243, 226).Contains(new Vector2(pointer.x, Screen.height - pointer.y));
            hovered = overPanel ? null : FindDoor(pointer);
            if (click && hovered)
                hovered.Toggle();
            else if (interact)
            {
                SaabDoor aimed = FindDoor(new Vector2(Screen.width * .5f, Screen.height * .5f));
                if (aimed)
                    aimed.Toggle();
            }
        }

        private SaabDoor FindDoor(Vector2 pixel)
        {
            Ray ray = view.ScreenPointToRay(pixel);
            return Physics.Raycast(ray, out RaycastHit hit, 18f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)
                ? hit.collider.GetComponentInParent<SaabDoor>() : null;
        }

        private void SetView(int index)
        {
            cockpit = index == 2;
            if (cockpit)
            {
                destination = car.position + Vector3.up * 1.244f + driverSide * .384f - carForward * .120f;
                targetAim = car.position + Vector3.up * .892f + carForward * .807f + driverSide * .225f;
                return;
            }
            yaw = index == 1 ? 143f : -41f;
            pitch = index == 1 ? 23f : 17f;
            distance = 5.9f;
            UpdateOrbit();
        }

        private void UpdateOrbit()
        {
            targetAim = car.position + Vector3.up * .71f;
            Vector3 lateral = Vector3.Cross(Vector3.up, carForward);
            float radians = yaw * Mathf.Deg2Rad;
            float elevation = pitch * Mathf.Deg2Rad;
            Vector3 flat = carForward * Mathf.Cos(radians) + lateral * Mathf.Sin(radians);
            destination = targetAim + distance * (flat * Mathf.Cos(elevation) + Vector3.up * Mathf.Sin(elevation));
        }

        private void ReadInput(out Vector2 pointer, out Vector2 drag, out float zoom,
            out bool click, out bool interact)
        {
            pointer = new Vector2(Screen.width * .5f, Screen.height * .5f);
            drag = Vector2.zero;
            zoom = 0f;
            click = interact = false;
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                pointer = mouse.position.ReadValue();
                if (mouse.rightButton.isPressed)
                    drag = mouse.delta.ReadValue();
                zoom = mouse.scroll.ReadValue().y * .003f;
                click = mouse.leftButton.wasPressedThisFrame;
            }
            interact = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                drag += pad.rightStick.ReadValue() * (410f * Time.unscaledDeltaTime);
                interact |= pad.buttonSouth.wasPressedThisFrame;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            pointer = Input.mousePosition;
            bool dragging = Input.GetMouseButton(1);
            if (dragging && wasDragging)
                drag = pointer - previousPointer;
            wasDragging = dragging;
            previousPointer = pointer;
            zoom = Input.mouseScrollDelta.y * .38f;
            click = Input.GetMouseButtonDown(0);
            interact = Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.JoystickButton0);
#endif
        }

        private void OnGUI()
        {
            if (!car || doors == null)
                return;

            GUILayout.BeginArea(new Rect(12, 12, 243, 226), GUI.skin.box);
            GUILayout.Label("Saab 900 Turbo");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Front")) SetView(0);
            if (GUILayout.Button("Rear")) SetView(1);
            if (GUILayout.Button("Cockpit")) SetView(2);
            GUILayout.EndHorizontal();
            foreach (SaabDoor door in doors)
            {
                if (door && GUILayout.Button((door.IsOpen ? "Close " : "Open ") + door.InteractionName))
                    door.Toggle();
            }
            GUILayout.Space(6);
            GUILayout.Label("Right-drag to orbit. Scroll to zoom.");
            GUILayout.Label("Click a door or aim and press E.");
            GUILayout.EndArea();

            if (hovered)
                GUI.Label(new Rect(Screen.width * .5f - 120, Screen.height - 44, 240, 26),
                    (hovered.IsOpen ? "Close " : "Open ") + hovered.InteractionName, GUI.skin.box);
        }
    }
}
