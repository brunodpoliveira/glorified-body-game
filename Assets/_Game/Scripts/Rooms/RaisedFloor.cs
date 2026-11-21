using UnityEngine;

namespace GlorifiedBody.Rooms
{
    /// <summary>
    /// A walkable floor that stands on the room's flat floor (round 303, Bruno: "we'll need to actually deform the floor to make some
    /// parts of it higher than others"): the collision mesh of the B1 growth. The camera checks put a floor point of the room on top
    /// of it (Lift), so she stands on the growth there, not inside it.
    /// </summary>
    public sealed class RaisedFloor : MonoBehaviour
    {
        /// <summary>The most a raised floor stands over the room's floor (m). The B1 growth rises to about 1 m.</summary>
        public const float MaxRise = 1.5f;

        /// <summary>
        /// A floor point on the room's flat floor, put on top of a raised floor over it: the first solid down from MaxRise over the point,
        /// when that solid is a raised floor. Else the point as it is.
        /// </summary>
        public static Vector3 Lift(Vector3 p, int solid)
        {
            Vector3 from = p + Vector3.up * MaxRise;
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, MaxRise + 0.05f, solid, QueryTriggerInteraction.Ignore)) return p;
            if (hit.collider.GetComponent<RaisedFloor>() == null || hit.point.y < p.y) return p;
            return new Vector3(p.x, hit.point.y, p.z);
        }
    }
}
