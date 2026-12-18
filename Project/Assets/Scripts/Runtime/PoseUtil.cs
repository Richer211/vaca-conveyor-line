using UnityEngine;

namespace Vaca.Conveyors
{
    public static class PoseUtil
    {
        public static void Align(Transform root, Transform socket, Vector3 targetPosition, Quaternion targetRotation)
        {
            Vector3 socketLocalPos = Quaternion.Inverse(root.rotation) * (socket.position - root.position);
            Quaternion socketLocalRot = Quaternion.Inverse(root.rotation) * socket.rotation;
            root.rotation = targetRotation * Quaternion.Inverse(socketLocalRot);
            root.position = targetPosition - (root.rotation * socketLocalPos);
        }

        public static bool SelfCheck()
        {
            var rootGo = new GameObject("pose-self-check");
            var socketGo = new GameObject("socket");
            socketGo.transform.SetParent(rootGo.transform, false);
            socketGo.transform.localPosition = new Vector3(0f, 0.5f, 2f);
            socketGo.transform.localRotation = Quaternion.Euler(10f, 20f, 0f);

            Vector3 targetPos = new Vector3(3f, 4f, 5f);
            Quaternion targetRot = Quaternion.Euler(0f, 90f, 15f);
            Align(rootGo.transform, socketGo.transform, targetPos, targetRot);

            bool positionOk = Vector3.Distance(socketGo.transform.position, targetPos) < 0.001f;
            bool rotationOk = Quaternion.Angle(socketGo.transform.rotation, targetRot) < 0.5f;
            Object.Destroy(rootGo);
            if (!positionOk || !rotationOk)
            {
                Debug.LogError("Conveyor snap math failed its self-check.");
                return false;
            }

            return true;
        }
    }
}
