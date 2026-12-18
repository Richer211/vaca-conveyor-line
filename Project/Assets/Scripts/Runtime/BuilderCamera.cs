using UnityEngine;

namespace Vaca.Conveyors
{
    public class BuilderCamera : MonoBehaviour
    {
        public float referenceLength = 2f;
        public Vector3 target;
        public float distance = 12f;
        public float yaw = 35f;
        public float pitch = 48f;

        bool looking;
        Camera cam;

        public void Configure(float length)
        {
            referenceLength = Mathf.Max(0.2f, length);
            target = Vector3.zero;
            distance = referenceLength * 6.5f;
            yaw = 32f;
            pitch = 46f;
            cam = GetComponent<Camera>();
            if (cam == null)
                return;
            cam.nearClipPlane = Mathf.Clamp(referenceLength * 0.002f, 0.01f, 0.4f);
            cam.farClipPlane = Mathf.Max(2000f, referenceLength * 400f);
        }

        public void Frame(Bounds bounds)
        {
            target = bounds.center;
            distance = Mathf.Clamp(bounds.extents.magnitude * 2.6f, referenceLength * 1.5f, referenceLength * 40f);
        }

        void LateUpdate()
        {
            if (cam == null)
                cam = GetComponent<Camera>();

            if (Input.GetMouseButtonDown(1))
                looking = !GameHud.CoversPointer();
            if (!Input.GetMouseButton(1))
                looking = false;

            if (looking)
            {
                yaw += Input.GetAxis("Mouse X") * 4f;
                pitch -= Input.GetAxis("Mouse Y") * 2.5f;
                pitch = Mathf.Clamp(pitch, 18f, 80f);
            }

            float panSpeed = Mathf.Max(referenceLength, distance * 0.2f) * (Input.GetKey(KeyCode.LeftShift) ? 2.4f : 1.15f);
            Vector3 planarForward = Vector3.ProjectOnPlane(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, Vector3.up).normalized;
            Vector3 planarRight = Vector3.Cross(Vector3.up, planarForward);
            Vector3 pan = Vector3.zero;
            if (Input.GetKey(KeyCode.W)) pan += planarForward;
            if (Input.GetKey(KeyCode.S)) pan -= planarForward;
            if (Input.GetKey(KeyCode.D)) pan += planarRight;
            if (Input.GetKey(KeyCode.A)) pan -= planarRight;
            target += pan * panSpeed * Time.deltaTime;

            if (Input.GetMouseButton(2) && !GameHud.CoversPointer())
            {
                target -= planarRight * Input.GetAxis("Mouse X") * distance * 0.08f;
                target -= planarForward * Input.GetAxis("Mouse Y") * distance * 0.08f;
            }

            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.0001f && !GameHud.CoversPointer())
                distance *= Mathf.Pow(0.86f, scroll * 10f);
            distance = Mathf.Clamp(distance, referenceLength * 0.35f, referenceLength * 80f);

            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            transform.SetPositionAndRotation(target + rotation * new Vector3(0f, 0f, -distance), rotation);
        }
    }
}
