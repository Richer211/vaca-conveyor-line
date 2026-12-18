using UnityEngine;

namespace Vaca.Conveyors
{
    public class PlacementController : MonoBehaviour
    {
        public ConveyorLibrary Library;
        public ConveyorSimulation Simulation;
        public BuilderCamera CameraRig;

        public ConveyorKind Selected = ConveyorKind.Generic;
        public string Hint = "";

        ConveyorSegment ghost;
        float yaw;
        bool rightArmed;
        Vector2 rightStart;
        ConveyorSegment highlighted;

        public void Init()
        {
            if (Library.HasConveyor(ConveyorKind.Generic))
                Selected = ConveyorKind.Generic;
            else if (Library.HasConveyor(ConveyorKind.Short))
                Selected = ConveyorKind.Short;
            else
                Selected = ConveyorKind.Incline;
        }

        public void Select(ConveyorKind kind)
        {
            if (!Library.HasConveyor(kind))
            {
                Hint = "That conveyor model did not load.";
                return;
            }

            if (Selected != kind)
                DestroyGhost();
            Selected = kind;
        }

        void Update()
        {
            if (Library == null || Simulation == null)
                return;

            if (Input.GetKeyDown(KeyCode.Alpha1))
                Select(ConveyorKind.Generic);
            if (Input.GetKeyDown(KeyCode.Alpha2))
                Select(ConveyorKind.Short);
            if (Input.GetKeyDown(KeyCode.Alpha3))
                Select(ConveyorKind.Incline);
            if (Input.GetKeyDown(KeyCode.R))
                yaw = Mathf.Repeat(yaw + 90f, 360f);
            if (Input.GetKeyDown(KeyCode.Z))
                Simulation.Undo();
            if (Input.GetKeyDown(KeyCode.F) && CameraRig != null)
                Simulation.FrameAll();

            TrackRightClick();
            UpdateGhost();
        }

        void TrackRightClick()
        {
            if (Input.GetMouseButtonDown(1))
            {
                rightArmed = !GameHud.CoversPointer();
                rightStart = Input.mousePosition;
            }

            if (!Input.GetMouseButtonUp(1))
                return;
            if (!rightArmed)
                return;
            rightArmed = false;
            if (Vector2.Distance(Input.mousePosition, rightStart) > 8f)
                return;
            if (GameHud.CoversPointer())
                return;

            var target = SegmentUnderCursor();
            if (target == null)
                return;
            Simulation.RemoveSegment(target);
            Simulation.Status = "Conveyor removed. Connected neighbours stay where they are.";
            if (highlighted == target)
                highlighted = null;
        }

        void UpdateGhost()
        {
            if (highlighted != null)
            {
                highlighted.SetHighlight(false);
                highlighted = null;
            }

            if (!Library.HasConveyor(Selected))
            {
                Hint = "No conveyor model is available to place.";
                DestroyGhost();
                return;
            }

            if (ghost == null)
            {
                ghost = Library.SpawnSegment(Selected, true);
                if (ghost == null)
                    return;
            }

            var camera = CameraRig != null ? CameraRig.GetComponent<Camera>() : Camera.main;
            if (camera == null || !TryGroundPoint(camera, out Vector3 groundPoint))
            {
                ghost.gameObject.SetActive(false);
                Hint = "Point at the floor.";
                return;
            }

            ghost.gameObject.SetActive(true);
            ghost.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            ghost.transform.position = Vector3.zero;
            float minY = ghost.MinVisualWorldY();
            Bounds bounds = ghost.WorldBounds;
            ghost.transform.position = new Vector3(groundPoint.x - bounds.center.x, -minY, groundPoint.z - bounds.center.z);

            Snap snap = Input.GetKey(KeyCode.LeftAlt) ? null : FindSnap(ghost);
            if (snap != null)
                PoseUtil.Align(ghost.transform, snap.append ? ghost.Entry : ghost.Exit,
                    snap.append ? snap.partner.Exit.position : snap.partner.Entry.position,
                    snap.append ? snap.partner.Exit.rotation : snap.partner.Entry.rotation);

            bool blocked = OverlapsOthers(ghost, snap != null ? snap.partner : null);
            ghost.SetPreviewState(snap != null && !blocked, blocked);
            if (snap != null && !blocked)
            {
                snap.partner.SetHighlight(true);
                highlighted = snap.partner;
                Hint = snap.append ? "Snaps onto the exit of the highlighted conveyor." : "Snaps onto the entrance of the highlighted conveyor.";
            }
            else if (blocked)
            {
                Hint = "Too close to another conveyor.";
            }
            else
            {
                Hint = "Left click to place. R rotates. Hold Alt to ignore snapping.";
            }

            if (Input.GetMouseButtonDown(0) && !GameHud.CoversPointer() && !blocked)
                Place(snap);
        }

        void Place(Snap snap)
        {
            ghost.SetPreview(false);
            Simulation.Register(ghost);
            if (snap != null && !Input.GetKey(KeyCode.LeftAlt))
            {
                bool linked = snap.append
                    ? Simulation.Link(snap.partner, ghost)
                    : Simulation.Link(ghost, snap.partner);
                Simulation.Status = linked ? "Placed and connected." : "Placed.";
            }
            else
            {
                Simulation.Status = "Placed.";
            }

            ghost.UpdateSupport();
            ghost.SetHighlight(false);
            ghost = null;
        }

        Snap FindSnap(ConveyorSegment candidate)
        {
            Snap best = null;
            foreach (var segment in Simulation.Segments)
            {
                if (segment.Next == null)
                    Consider(candidate.Entry, segment.Exit, segment, true, ref best);
                if (segment.Previous == null)
                    Consider(candidate.Exit, segment.Entry, segment, false, ref best);
            }

            return best;
        }

        static void Consider(Transform ghostSocket, Transform targetSocket, ConveyorSegment partner, bool append, ref Snap best)
        {
            if (ghostSocket == null || targetSocket == null)
                return;
            float threshold = Mathf.Clamp(partner.Length * 0.3f, partner.BeltWidth * 0.8f, partner.Length * 0.45f);
            float dx = ghostSocket.position.x - targetSocket.position.x;
            float dz = ghostSocket.position.z - targetSocket.position.z;
            float distance = Mathf.Sqrt(dx * dx + dz * dz);
            if (distance > threshold)
                return;
            if (best != null && distance >= best.distance)
                return;
            best = new Snap { partner = partner, append = append, distance = distance };
        }

        bool OverlapsOthers(ConveyorSegment candidate, ConveyorSegment allowed)
        {
            Bounds ghostBounds = Shrink(candidate.WorldBounds);
            foreach (var segment in Simulation.Segments)
            {
                if (segment == allowed)
                    continue;
                if (ghostBounds.Intersects(Shrink(segment.WorldBounds)))
                    return true;
            }

            return false;
        }

        static Bounds Shrink(Bounds bounds)
        {
            bounds.extents *= 0.8f;
            return bounds;
        }

        ConveyorSegment SegmentUnderCursor()
        {
            var camera = CameraRig != null ? CameraRig.GetComponent<Camera>() : Camera.main;
            if (camera == null)
                return null;
            Ray ray = camera.ScreenPointToRay(Input.mousePosition);
            var hits = Physics.RaycastAll(ray, 100000f);
            ConveyorSegment best = null;
            float bestDistance = float.MaxValue;
            foreach (var hit in hits)
            {
                var segment = hit.collider.GetComponentInParent<ConveyorSegment>();
                if (segment == null || segment.IsPreview || hit.distance >= bestDistance)
                    continue;
                bestDistance = hit.distance;
                best = segment;
            }

            return best;
        }

        bool TryGroundPoint(Camera camera, out Vector3 point)
        {
            Ray ray = camera.ScreenPointToRay(Input.mousePosition);
            var hits = Physics.RaycastAll(ray, 100000f);
            float bestDistance = float.MaxValue;
            bool found = false;
            point = Vector3.zero;
            foreach (var hit in hits)
            {
                if (hit.collider.GetComponent<GroundMarker>() == null || hit.distance >= bestDistance)
                    continue;
                bestDistance = hit.distance;
                point = hit.point;
                found = true;
            }

            return found;
        }

        void DestroyGhost()
        {
            if (ghost == null)
                return;
            Destroy(ghost.gameObject);
            ghost = null;
        }

        class Snap
        {
            public ConveyorSegment partner;
            public bool append;
            public float distance;
        }
    }

    public class GroundMarker : MonoBehaviour
    {
    }
}
