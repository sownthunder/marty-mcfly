using UnityEngine;

namespace Saab900Turbo
{
    [DisallowMultipleComponent]
    public sealed class SaabDoor : MonoBehaviour
    {
        [SerializeField] private string interactionName = "Door";
        [SerializeField] private Vector3 hingeAxisInParent = Vector3.up;
        [SerializeField] private float openAngle = 67f;
        [SerializeField, Min(1f)] private float degreesPerSecond = 135f;

        private Quaternion closedRotation;
        private float angle;

        public string InteractionName => interactionName;
        public bool IsOpen { get; private set; }

        private void Awake()
        {
            closedRotation = transform.localRotation;
        }

        private void Update()
        {
            float target = IsOpen ? openAngle : 0f;
            if (angle == target)
                return;

            angle = Mathf.MoveTowards(angle, target, degreesPerSecond * Time.deltaTime);
            transform.localRotation = Quaternion.AngleAxis(angle, hingeAxisInParent) * closedRotation;
        }

        public void Toggle() => SetOpen(!IsOpen);

        public void SetOpen(bool open) => IsOpen = open;

        public void Configure(string label, Vector3 worldAxis, float maximumAngle, float speed)
        {
            interactionName = label;
            Transform parent = transform.parent;
            hingeAxisInParent = parent ? parent.InverseTransformDirection(worldAxis).normalized : worldAxis.normalized;
            openAngle = maximumAngle;
            degreesPerSecond = speed;
        }
    }
}
