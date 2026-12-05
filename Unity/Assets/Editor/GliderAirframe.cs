using UnityEngine;

namespace HangGlider
{
    // Shared by the authoring project and the dedicated server. All points
    // below are in meters relative to the middle of the control bar.
    internal static class GliderAirframe
    {
        internal const float FinishedScale = .75f;

        // Native docking resets the pickup root's scale. Resize its geometry
        // and grip below that root so carrying and undocking preserve the size.
        internal static void ResizeFinishedBody(Transform root)
        {
            foreach (Transform part in root)
            {
                part.localPosition *= FinishedScale;
                if (part.name != "Control bar grip")
                    part.localScale *= FinishedScale;
            }
        }

        internal const int NoseSegments = 8;
        static readonly float[] Field = { .035f, .09f, .16f, .24f, .34f, .46f, .58f, .70f, .81f, .91f };
        internal const int LastTop = NoseSegments + 12;
        internal const int RingSize = LastTop + 13;

        internal static Vector3 Rail(int side, float span)
        {
            return new Vector3(side * 2.82f * span, Mathf.Lerp(1.235f, 1.15f, span),
                Mathf.Lerp(1.58f, -1.17f, span));
        }

        internal static Vector3 Point(int side, float span, int index)
        {
            Vector3 rail = Rail(side, span);
            float tip = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.97f, 1, span));
            float radius = Mathf.Lerp(.059f, .035f, span) * (1 - .72f * tip);
            float depth = radius * 1.55f;
            if (index <= NoseSegments)
            {
                float angle = Mathf.Lerp(-Mathf.PI / 2, Mathf.PI / 2, index / (float)NoseSegments);
                return rail + new Vector3(0, Mathf.Sin(angle) * radius, Mathf.Cos(angle) * depth);
            }

            bool lower = index > LastTop;
            int station = lower ? LastTop - (index - LastTop - 1) : index;
            float rear = -1.31f + .045f * span + .055f * Mathf.Sin(span * Mathf.PI) + .026f * tip;
            float chord = rail.z - rear;
            float hem = Mathf.Min(.024f, chord * .10f);
            int step = station - NoseSegments;
            float distance = step == 12 ? chord : step == 11 ? chord - hem : Field[step - 1] * (chord - hem);
            float t = distance / chord;
            float camber = Mathf.Min(.145f, chord * .09f);
            float height = Mathf.Lerp(radius, -.026f * (1 - span), t) + camber * Mathf.Sin(Mathf.PI * t);
            if (lower)
            {
                float sleeve = 1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01(distance / (depth * 2.9f)));
                height -= Mathf.Lerp(.004f, 2 * radius, sleeve);
            }
            return rail + new Vector3(0, height, -distance);
        }

        internal const string CollisionGroup = "Airframe collision";
        // Allow the rounded end of the capsule to cover the flat timber end.
        internal const float BarColliderLength = 1.505f;
        internal static readonly Vector3 Tail = new Vector3(0, 1.17f, -1.27f);
        internal static Vector3 Nose => Rail(1, 0);
        internal static Vector3 CrossSpar => Rail(1, .68f) - Vector3.up * .022f;
        internal static Vector3 Apex => Vector3.Lerp(Nose, Tail, (Nose.z - .02f) / (Nose.z - Tail.z)) - Vector3.up * .028f;

        // A single convex skin covers the triangular sail. Separate timber
        // capsules leave the volume between the sail and the bar open.
        internal static MeshCollider AddCollision(Transform root, Mesh existingWing = null)
        {
            var group = Child(root, CollisionGroup);
            var wing = group.gameObject.AddComponent<MeshCollider>();
            wing.convex = true;
            wing.sharedMesh = existingWing != null ? existingWing : WingEnvelope();
            AddSpar(group, "Keel", Nose, Tail, .047f);
            var cross = CrossSpar;
            AddSpar(group, "Cross spar", new Vector3(-cross.x, cross.y, cross.z), cross, .033f);
            AddSpar(group, "Left upright", new Vector3(-.69f, 0, 0), Apex, .036f);
            AddSpar(group, "Right upright", new Vector3(.69f, 0, 0), Apex, .036f);
            return wing;
        }

        static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child.transform;
        }

        static void AddSpar(Transform parent, string name, Vector3 from, Vector3 to, float radius)
        {
            var child = Child(parent, name);
            var axis = to - from;
            child.localPosition = (from + to) * .5f;
            child.localRotation = Quaternion.FromToRotation(Vector3.up, axis.normalized);
            var shape = child.gameObject.AddComponent<CapsuleCollider>();
            shape.direction = 1;
            shape.radius = radius;
            shape.height = axis.magnitude + radius * 2;
        }

        static Mesh WingEnvelope()
        {
            // Sample the spar sleeve, crown, trailing edge and underside from
            // the same section as the cloth. PhysX cooks the outer convex hull.
            float[] spans = { -1, -.97f, -.65f, -.32f, 0, .32f, .65f, .97f, 1 };
            int[] section = { 0, 2, 4, 6, 8, 12, 14, 16, 18, LastTop, LastTop + 1, RingSize - 2 };
            int width = section.Length;
            var vertices = new Vector3[spans.Length * width];
            var indices = new System.Collections.Generic.List<int>();
            for (int s = 0; s < spans.Length; s++)
            {
                int row = s * width;
                for (int k = 0; k < width; k++)
                {
                    int station = section[k];
                    var point = Point(spans[s] < 0 ? -1 : 1, Mathf.Abs(spans[s]), station);
                    // The sparse hull chords sit slightly inside the curved crown.
                    if (station <= LastTop)
                        point.y += .008f * Mathf.Clamp01(station / (float)NoseSegments);
                    vertices[row + k] = point;
                    if (s == 0) continue;
                    int a = row + k, b = row + (k + 1) % width;
                    indices.AddRange(new[] { a - width, a, b, a - width, b, b - width });
                }
            }
            // Close the two very narrow end sections for the convex cooker.
            int last = vertices.Length - width;
            for (int k = 1; k < width - 1; k++)
                indices.AddRange(new[] { 0, k, k + 1, last, last + k + 1, last + k });
            var mesh = new Mesh { name = "Wing ground collision", vertices = vertices, triangles = indices.ToArray() };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
