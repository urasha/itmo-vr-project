using UnityEngine;
using UnityEngine.Rendering;

namespace LastSignal.Game
{
    /// <summary>16 spans x 6 sides, reused buffers; no joints, rope physics, shadows or per-frame allocation.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class TetheredCableVisual : MonoBehaviour
    {
        public Transform anchor, end;
        public TetheredPlug plug;
        public Material rubber;
        public float radius = .010f, slack = .24f, tabletop = .90f;
        public Bounds benchBounds;
        const int Spans = 16, Sides = 6;
        Mesh mesh;
        Vector3[] vertices = new Vector3[(Spans + 1) * (Sides + 1)];
        Vector3[] normals = new Vector3[(Spans + 1) * (Sides + 1)];
        Vector2[] uv = new Vector2[(Spans + 1) * (Sides + 1)];
        Vector4[] tangents = new Vector4[(Spans + 1) * (Sides + 1)];
        Vector3 oldStart, oldEnd, oldForward;
        bool dirty = true;
        void Awake()
        {
            mesh = new Mesh { name = "Dynamic tether tube" }; mesh.MarkDynamic();
            var triangles = new int[Spans * Sides * 6]; int index = 0;
            for (int span = 0; span < Spans; span++) for (int side = 0; side < Sides; side++)
            {
                int a = span * (Sides + 1) + side, b = a + Sides + 1;
                triangles[index++] = a; triangles[index++] = a + 1; triangles[index++] = b;
                triangles[index++] = a + 1; triangles[index++] = b + 1; triangles[index++] = b;
            }
            mesh.vertices = vertices; mesh.triangles = triangles;
            GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = GetComponent<MeshRenderer>(); renderer.sharedMaterial = rubber;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
        }
        Vector3 Point(float t, Vector3 start, Vector3 finish)
        {
            // As the tether reaches its limit, straighten its bend instead of showing implausible extra slack.
            float bend = plug == null ? 1 : Mathf.Clamp01((plug.cableLength - Vector3.Distance(start, finish)) / .24f);
            var a = start - Vector3.up * .14f;
            var b = finish - end.forward * .12f;
            float u = 1 - t;
            Vector3 p = u * u * u * start + 3 * u * u * t * a + 3 * u * t * t * b + t * t * t * finish;
            p.y -= Mathf.Sin(Mathf.PI * t) * slack;
            p = Vector3.Lerp(Vector3.Lerp(start, finish, t), p, bend);
            float lower = p.x >= benchBounds.min.x && p.x <= benchBounds.max.x && p.z >= benchBounds.min.z && p.z <= benchBounds.max.z ? tabletop + radius : radius + .012f;
            p.y = Mathf.Max(p.y, lower); return p;
        }
        void LateUpdate()
        {
            Vector3 start = anchor.position, finish = end.position;
            if (!dirty && (start - oldStart).sqrMagnitude < .000001f && (finish - oldEnd).sqrMagnitude < .000001f && (end.forward - oldForward).sqrMagnitude < .00001f) return;
            dirty = false; oldStart = start; oldEnd = finish; oldForward = end.forward;
            float length = 0; Vector3 previous = start;
            for (int span = 0; span <= Spans; span++)
            {
                float t = span / (float)Spans; var p = Point(t, start, finish);
                var tangent = (Point(Mathf.Min(1, t + .015f), start, finish) - Point(Mathf.Max(0, t - .015f), start, finish)).normalized;
                Vector3 side = Vector3.Cross(tangent, Mathf.Abs(tangent.y) < .9f ? Vector3.up : Vector3.right).normalized;
                Vector3 other = Vector3.Cross(tangent, side).normalized;
                length += Vector3.Distance(previous, p); previous = p;
                for (int s = 0; s <= Sides; s++)
                {
                    float angle = s * Mathf.PI * 2 / Sides; var normal = side * Mathf.Cos(angle) + other * Mathf.Sin(angle);
                    int i = span * (Sides + 1) + s;
                    vertices[i] = transform.InverseTransformPoint(p + normal * radius);
                    normals[i] = transform.InverseTransformDirection(normal);
                    Vector3 tangentU = transform.InverseTransformDirection(-side * Mathf.Sin(angle) + other * Mathf.Cos(angle));
                    tangents[i] = new Vector4(tangentU.x, tangentU.y, tangentU.z, 1);
                    uv[i] = new Vector2(s / (float)Sides * radius * Mathf.PI * 2 * 3, length * 3);
                }
            }
            mesh.vertices = vertices; mesh.normals = normals; mesh.uv = uv; mesh.tangents = tangents; mesh.RecalculateBounds();
        }
        void OnDestroy() { if (mesh != null) Destroy(mesh); }
    }
}
