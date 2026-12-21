using TopCorner.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace TopCorner.Game
{
    /// <summary>
    /// Builds the whole stadium from code: pitch and markings, goal, net, LED boards, stands with
    /// fans, roofs, floodlights and sky. The goal line is z = 0 and the pitch runs toward -z.
    /// </summary>
    public sealed class Stadium : MonoBehaviour
    {
        const float TouchX = 34f;
        const float HalfwayZ = -52.5f;
        /// <summary>The goal line at the far end, where the team you play against attacks.</summary>
        public const float FarGoalZ = -105f;
        const float LineWidth = 0.12f;
        const float LineY = 0.012f;
        const float FanSpacing = 0.72f;
        const float Occupancy = 0.74f;

        public NetView Net { get; private set; }
        /// <summary>The net of the goal at z=-105.</summary>
        public NetView FarNet { get; private set; }
        public Crowd Crowd { get; private set; }
        public LedBoards Boards { get; private set; }
        public Light Sun { get; private set; }

        Swatches _sw;
        MeshBuilder _structure;
        MeshBuilder _lamps;
        System.Random _rng;
        Transform _far;

        static readonly Quaternion Turn = Quaternion.Euler(0f, 180f, 0f);

        /// <summary>The same spot seen from the other end: a half turn about the centre spot.</summary>
        static Vector3 M(Vector3 p) => new Vector3(-p.x, p.y, FarGoalZ - p.z);
        static Vector3 MD(Vector3 d) => new Vector3(-d.x, d.y, -d.z);

        public static Stadium Build(Transform parent)
        {
            var go = new GameObject("Stadium");
            go.transform.SetParent(parent, false);
            Stadium s = go.AddComponent<Stadium>();
            s.Create();
            return s;
        }

        void Create()
        {
            _rng = new System.Random(2026);
            _sw = new Swatches();
            _structure = new MeshBuilder();
            _lamps = new MeshBuilder();
            Material atlas = Mats.LitTextured(_sw.Texture, Color.white, 0.1f);

            _far = new GameObject("Far end").transform;
            _far.SetParent(transform, false);
            _far.localPosition = new Vector3(0f, 0f, FarGoalZ);
            _far.localRotation = Turn;

            Sun = Sky.ApplyLighting();
            Sky.Build(transform);
            BuildPitch();
            BuildMarkings();
            BuildGoal(transform);
            BuildGoal(_far);
            Net = NetView.Build(transform);
            FarNet = NetView.Build(_far);

            Crowd = Crowd.Create(transform, _sw, 7);
            Boards = LedBoards.Create(transform);
            BuildBoards();
            BuildStands();
            BuildFloodlights();
            BuildCornerFlags(transform);
            BuildCornerFlags(_far);

            _sw.Bake();
            Crowd.Finish(atlas);
            Boards.Finish();
            _structure.Spawn("Stands", transform, atlas);
            GameObject lamps = _lamps.Spawn("Lamps", transform, Mats.Unlit(Palette.Glow(Palette.Floodlight, 4f)), castShadows: false);
            lamps.GetComponent<MeshRenderer>().receiveShadows = false;
        }

        // ---------------------------------------------------------------- pitch

        void BuildPitch()
        {
            var grass = new MeshBuilder();
            const float x0 = -48f, x1 = 48f, z0 = FarGoalZ - 9f, z1 = 9f;
            const float tile = 11f; // two mowing stripes per texture repeat
            grass.Quad(new Vector3(x0, 0f, z0), new Vector3(x1, 0f, z0), new Vector3(x1, 0f, z1), new Vector3(x0, 0f, z1), Vector3.up, Color.white,
                new Vector2(x0 / tile, z0 / tile), new Vector2(x1 / tile, z0 / tile), new Vector2(x1 / tile, z1 / tile), new Vector2(x0 / tile, z1 / tile));
            GameObject g = grass.Spawn("Pitch", transform, Mats.LitTextured(Tex.Grass(), Color.white, 0.05f), castShadows: false);

            var apron = new MeshBuilder();
            apron.Quad(new Vector3(-140f, -0.02f, -195f), new Vector3(140f, -0.02f, -195f), new Vector3(140f, -0.02f, 90f), new Vector3(-140f, -0.02f, 90f),
                Vector3.up, Palette.Shadow, _sw.UV(Palette.Concrete));
            apron.Spawn("Apron", g.transform, Mats.Lit(Palette.Concrete, 0.05f), castShadows: false);
        }

        void BuildMarkings()
        {
            // One end's markings, drawn at both ends; the halfway line and centre circle once.
            var end = new MeshBuilder();
            Color c = Palette.Chalk;
            Line(end, new Vector2(-TouchX, 0f), new Vector2(TouchX, 0f), c);
            Line(end, new Vector2(-TouchX, 0f), new Vector2(-TouchX, HalfwayZ), c);
            Line(end, new Vector2(TouchX, 0f), new Vector2(TouchX, HalfwayZ), c);

            // Penalty area and goal area.
            Rect(end, 20.16f, 16.5f, c);
            Rect(end, 9.16f, 5.5f, c);

            // Penalty spot, the arc outside the area and the corner arcs.
            Arc(end, new Vector2(0f, -11f), 0.11f, 0f, 360f, c, filled: true);
            float half = Mathf.Acos(5.5f / 9.15f) * Mathf.Rad2Deg;
            Arc(end, new Vector2(0f, -11f), 9.15f, 270f - half, 270f + half, c);
            Arc(end, new Vector2(-TouchX, 0f), 1f, 270f, 360f, c);
            Arc(end, new Vector2(TouchX, 0f), 1f, 180f, 270f, c);

            foreach (Transform parent in new[] { transform, _far })
            {
                GameObject go = end.Spawn("Markings", parent, Mats.Lit(Palette.Chalk, 0.05f), castShadows: false);
                go.transform.localPosition = new Vector3(0f, LineY, 0f);
            }

            var middle = new MeshBuilder();
            Line(middle, new Vector2(-TouchX, HalfwayZ), new Vector2(TouchX, HalfwayZ), c);
            Arc(middle, new Vector2(0f, HalfwayZ), 9.15f, 0f, 360f, c);
            Arc(middle, new Vector2(0f, HalfwayZ), 0.15f, 0f, 360f, c, filled: true);
            GameObject mid = middle.Spawn("Halfway markings", transform, Mats.Lit(Palette.Chalk, 0.05f), castShadows: false);
            mid.transform.localPosition = new Vector3(0f, LineY, 0f);
        }

        static void Rect(MeshBuilder mb, float halfWidth, float depth, Color c)
        {
            Line(mb, new Vector2(-halfWidth, 0f), new Vector2(-halfWidth, -depth), c);
            Line(mb, new Vector2(halfWidth, 0f), new Vector2(halfWidth, -depth), c);
            Line(mb, new Vector2(-halfWidth, -depth), new Vector2(halfWidth, -depth), c);
        }

        static void Line(MeshBuilder mb, Vector2 a, Vector2 b, Color c)
        {
            Vector2 d = (b - a).normalized;
            Vector2 n = new Vector2(-d.y, d.x) * (LineWidth * 0.5f);
            a -= d * (LineWidth * 0.5f);
            b += d * (LineWidth * 0.5f);
            mb.Quad(V(a - n), V(b - n), V(b + n), V(a + n), Vector3.up, c, Vector2.zero);
        }

        /// <summary>An arc on the ground; angles in degrees, 0 = +x, 90 = +z.</summary>
        static void Arc(MeshBuilder mb, Vector2 center, float radius, float fromDeg, float toDeg, Color c, bool filled = false)
        {
            int steps = Mathf.Max(8, Mathf.CeilToInt(Mathf.Abs(toDeg - fromDeg) / 4f));
            float inner = filled ? 0f : radius - LineWidth * 0.5f;
            float outer = filled ? radius : radius + LineWidth * 0.5f;
            for (int i = 0; i < steps; i++)
            {
                float a0 = Mathf.Lerp(fromDeg, toDeg, i / (float)steps) * Mathf.Deg2Rad;
                float a1 = Mathf.Lerp(fromDeg, toDeg, (i + 1) / (float)steps) * Mathf.Deg2Rad;
                var d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                var d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                mb.Quad(V(center + d0 * inner), V(center + d1 * inner), V(center + d1 * outer), V(center + d0 * outer), Vector3.up, c, Vector2.zero);
            }
        }

        static Vector3 V(Vector2 groundXZ)
        {
            return new Vector3(groundXZ.x, 0f, groundXZ.y);
        }

        // ---------------------------------------------------------------- goal

        void BuildGoal(Transform parent)
        {
            var frame = new MeshBuilder();
            float px = Pitch.GoalHalfWidth + Pitch.PostRadius;
            float bar = Pitch.GoalHeight + Pitch.PostRadius;
            float z = Pitch.PostRadius;
            float r = Pitch.PostRadius;
            Color w = Palette.Frame;
            frame.Cylinder(new Vector3(-px, 0f, z), new Vector3(-px, bar + r, z), r, 16, w, Vector2.zero);
            frame.Cylinder(new Vector3(px, 0f, z), new Vector3(px, bar + r, z), r, 16, w, Vector2.zero);
            frame.Cylinder(new Vector3(-px - r, bar, z), new Vector3(px + r, bar, z), r, 16, w, Vector2.zero);
            frame.Spawn("Goal frame", parent, Mats.Lit(Palette.Frame, 0.65f));

            var support = new MeshBuilder();
            float back = Pitch.NetDepth;
            const float s = 0.025f;
            Color g = Palette.Pylon;
            support.Cylinder(new Vector3(-px, 0f, back), new Vector3(-px, bar, back), s, 8, g, Vector2.zero);
            support.Cylinder(new Vector3(px, 0f, back), new Vector3(px, bar, back), s, 8, g, Vector2.zero);
            support.Cylinder(new Vector3(-px, bar, back), new Vector3(px, bar, back), s, 8, g, Vector2.zero);
            support.Cylinder(new Vector3(-px, bar, z), new Vector3(-px, bar, back), s, 8, g, Vector2.zero);
            support.Cylinder(new Vector3(px, bar, z), new Vector3(px, bar, back), s, 8, g, Vector2.zero);
            support.Cylinder(new Vector3(-px, s, z), new Vector3(-px, s, back), s, 8, g, Vector2.zero);
            support.Cylinder(new Vector3(px, s, z), new Vector3(px, s, back), s, 8, g, Vector2.zero);
            support.Cylinder(new Vector3(-px, s, back), new Vector3(px, s, back), s, 8, g, Vector2.zero);
            support.Spawn("Goal supports", parent, Mats.Lit(Palette.Pylon, 0.4f));
        }

        void BuildCornerFlags(Transform parent)
        {
            foreach (float x in new[] { -TouchX, TouchX })
            {
                var mb = new MeshBuilder();
                mb.Cylinder(new Vector3(x, 0f, 0f), new Vector3(x, 1.5f, 0f), 0.025f, 8, Palette.White, Vector2.zero);
                mb.Spawn("Corner post", parent, Mats.Lit(Palette.White, 0.3f));
                var flag = new MeshBuilder();
                float dir = -Mathf.Sign(x);
                flag.Tri(new Vector3(x, 1.5f, 0f), new Vector3(x, 1.12f, 0f), new Vector3(x + dir * 0.45f, 1.31f, -0.1f), Vector3.back, Palette.Accent, Vector2.zero);
                flag.Spawn("Corner flag", parent, Mats.Unlit(Palette.Accent), castShadows: false);
            }
        }

        // ---------------------------------------------------------------- boards

        void BuildBoards()
        {
            int a = Boards.AddChannel(Tex.Board(Palette.Home, Palette.Accent), Color.white, 0.12f);
            int b = Boards.AddChannel(Tex.Board(Palette.Rival, Palette.White), Color.white, -0.1f);
            int ribbon = Boards.AddChannel(Tex.Board(Palette.Home, Palette.Good), Color.white, 0.06f);
            const float seg = 8f, h = 0.95f;

            // Behind each goal, facing the pitch.
            for (int i = 0; i < 10; i++)
            {
                float x = -40f + i * seg;
                var start = new Vector3(x, 0f, 4.6f);
                var along = new Vector3(seg, 0f, 0f);
                Boards.AddStrip(i % 2 == 0 ? a : b, start, along, h, Vector3.back, 10f);
                Boards.AddStrip(i % 2 == 0 ? b : a, M(start), MD(along), h, MD(Vector3.back), 10f);
                var backing = new Vector3(x + seg * 0.5f, h * 0.5f, 4.85f);
                Backing(backing, new Vector3(seg, h, 0.3f), Quaternion.identity);
                Backing(M(backing), new Vector3(seg, h, 0.3f), Quaternion.identity);
            }

            // Along both touchlines.
            foreach (float side in new[] { -1f, 1f })
            {
                for (int i = 0; i < 14; i++)
                {
                    float z = 3f - (i + 1) * seg;
                    Vector3 start = new Vector3(side * 38f, 0f, side > 0 ? z : z + seg);
                    Vector3 along = new Vector3(0f, 0f, side > 0 ? seg : -seg);
                    Boards.AddStrip((i + (side > 0 ? 1 : 0)) % 2 == 0 ? a : b, start, along, h, new Vector3(-side, 0f, 0f), 10f);
                    Backing(new Vector3(side * 38.25f, h * 0.5f, z + seg * 0.5f), new Vector3(0.3f, h, seg), Quaternion.identity);
                }
            }

            // LED ribbon along the upper tier's front behind the goal.
            var ribbonStart = new Vector3(-62f, 8.45f, 18.98f);
            var ribbonAlong = new Vector3(124f, 0f, 0f);
            Boards.AddStrip(ribbon, ribbonStart, ribbonAlong, 0.95f, Vector3.back);
            Boards.AddStrip(ribbon, M(ribbonStart), MD(ribbonAlong), 0.95f, MD(Vector3.back));
        }

        void Backing(Vector3 center, Vector3 size, Quaternion rot)
        {
            _structure.Box(center, size, rot, Palette.Shadow, _sw.UV(Palette.Shadow));
        }

        // ---------------------------------------------------------------- stands

        void BuildStands()
        {
            // Behind each goal: a lower tier, a dark concourse band, an upper tier, a roof and a back wall.
            EndStand(false);
            EndStand(true);

            // Along each touchline, the full length: one tier and a roof. A block of the left stand holds the away fans.
            float length = -FarGoalZ + 18f;
            float midZ = FarGoalZ * 0.5f;
            Tier(new Vector3(-41f, 0f, 9f), Vector3.back, Vector3.left, length, 18, 0.8f, 0.42f, 0.6f, 0f, 2, AwayBlockShirt);
            Tier(new Vector3(41f, 0f, 9f - length), Vector3.forward, Vector3.right, length, 18, 0.8f, 0.42f, 0.6f, 0f, 3, HomeShirt);
            Roof(new Vector3(-50f, 12.6f, midZ), new Vector3(15f, 0.5f, length + 2f), Quaternion.Euler(0f, 0f, -6f), new Vector3(-42.6f, 11.7f, 9f), Vector3.back, length, Vector3.right);
            Roof(new Vector3(50f, 12.6f, midZ), new Vector3(15f, 0.5f, length + 2f), Quaternion.Euler(0f, 0f, 6f), new Vector3(42.6f, 11.7f, 9f - length), Vector3.forward, length, Vector3.left);

            // Back walls so the sky never shows through below the roofs.
            _structure.Box(new Vector3(-56.2f, 6.5f, midZ), new Vector3(0.8f, 13f, length + 2f), Quaternion.identity, Palette.StandsTrim, _sw.UV(Palette.StandsTrim));
            _structure.Box(new Vector3(56.2f, 6.5f, midZ), new Vector3(0.8f, 13f, length + 2f), Quaternion.identity, Palette.StandsTrim, _sw.UV(Palette.StandsTrim));
        }

        void EndStand(bool far)
        {
            Vector3 P(Vector3 p) => far ? M(p) : p;
            Vector3 D(Vector3 d) => far ? MD(d) : d;
            Quaternion R(Quaternion q) => far ? Turn * q : q;
            int id = far ? 4 : 0;

            Tier(P(new Vector3(-62f, 0f, 9f)), D(Vector3.right), D(Vector3.forward), 124f, 16, 0.8f, 0.42f, 0.6f, 0f, id, HomeShirt);
            _structure.Box(P(new Vector3(0f, 8.2f, 22.2f)), new Vector3(124f, 3.2f, 0.6f), R(Quaternion.identity), Palette.Shadow, _sw.UV(Palette.Shadow));
            Tier(P(new Vector3(-62f, 0f, 19f)), D(Vector3.right), D(Vector3.forward), 124f, 12, 0.85f, 0.55f, 9.4f, 8.4f, id + 1, HomeShirt);
            Roof(P(new Vector3(0f, 19.6f, 24f)), new Vector3(126f, 0.5f, 14f), R(Quaternion.Euler(-6f, 0f, 0f)), P(new Vector3(-62f, 18.7f, 17.1f)), D(Vector3.right), 124f, D(Vector3.back));
            _structure.Box(P(new Vector3(0f, 10f, 30.6f)), new Vector3(126f, 20f, 0.8f), R(Quaternion.identity), Palette.StandsTrim, _sw.UV(Palette.StandsTrim));
        }

        Color HomeShirt(float along, int row)
        {
            Color[] c = Palette.Crowd;
            return c[_rng.Next(c.Length)];
        }

        Color AwayBlockShirt(float along, int row)
        {
            if (along > 70f && along < 100f) return _rng.NextDouble() < 0.8 ? Palette.Rival : Palette.White;
            return HomeShirt(along, row);
        }

        /// <summary>
        /// A block of stepped rows. frontStart is the ground point at the front corner where the
        /// tier starts; rows run along `along` and climb away from the pitch along `outward`.
        /// </summary>
        void Tier(Vector3 frontStart, Vector3 along, Vector3 outward, float length, int rows, float rowDepth, float rise,
                  float firstRowY, float bottomY, int standId, System.Func<float, int, Color> shirt)
        {
            Quaternion rot = Quaternion.LookRotation(outward);
            Vector3 mid = frontStart + along * (length * 0.5f);
            for (int i = 0; i < rows; i++)
            {
                float top = firstRowY + i * rise;
                Color step = i % 2 == 0 ? Palette.Stands : Palette.StandsTrim;
                Vector3 center = mid + outward * ((i + 0.5f) * rowDepth) + Vector3.up * ((top + bottomY) * 0.5f);
                _structure.Box(center, new Vector3(length, top - bottomY, rowDepth), rot, step, _sw.UV(step), back: i == rows - 1);

                for (float s = FanSpacing * 0.5f; s < length; s += FanSpacing)
                {
                    if (_rng.NextDouble() > Occupancy) continue;
                    float jitter = ((float)_rng.NextDouble() - 0.5f) * 0.16f;
                    Vector3 feet = frontStart + along * (s + jitter) + outward * ((i + 0.55f) * rowDepth) + Vector3.up * top;
                    int chunk = standId * 1000 + Mathf.FloorToInt(s / 6f) * 2 + (i < rows / 2 ? 0 : 1);
                    Crowd.AddFan(feet, -outward, shirt(s, i), chunk);
                }
            }
        }

        /// <summary>A roof slab plus a row of floodlight lamps along its front edge.</summary>
        void Roof(Vector3 center, Vector3 size, Quaternion rot, Vector3 lampStart, Vector3 lampAlong, float lampLength, Vector3 lampFacing)
        {
            _structure.Box(center, size, rot, Palette.Shadow, _sw.UV(Palette.Shadow), bottom: true);
            for (float s = 2f; s < lampLength - 1f; s += 3.5f)
            {
                Vector3 c = lampStart + lampAlong * s;
                Vector3 side = lampAlong * 0.55f;
                Vector3 up = (Vector3.up * 0.8f + lampFacing * 0.6f).normalized * 0.32f;
                _lamps.Quad(c - side - up, c + side - up, c + side + up, c - side + up, lampFacing, Color.white, Vector2.zero);
            }
        }

        // ---------------------------------------------------------------- floodlight towers

        void BuildFloodlights()
        {
            foreach (float x in new[] { -68f, 68f })
            {
                Tower(new Vector3(x, 0f, 36f), new Vector3(0f, 0f, -10f));
                Tower(M(new Vector3(x, 0f, 36f)), M(new Vector3(0f, 0f, -10f)));
            }
        }

        void Tower(Vector3 basePos, Vector3 aim)
        {
            Vector3 head = basePos + Vector3.up * 44f;
            _structure.Cylinder(basePos, head, 0.7f, 10, Palette.Pylon, _sw.UV(Palette.Pylon), caps: false);

            Vector3 toPitch = (aim - head).normalized;
            Quaternion rot = Quaternion.LookRotation(-toPitch);
            _structure.Box(head + Vector3.up * 2.5f, new Vector3(10f, 6f, 0.8f), rot, Palette.Shadow, _sw.UV(Palette.Shadow));

            Vector3 right = rot * Vector3.right;
            Vector3 up = rot * Vector3.up;
            Vector3 face = head + Vector3.up * 2.5f + toPitch * 0.45f;
            for (int i = 0; i < 4; i++)
            for (int j = 0; j < 3; j++)
            {
                Vector3 c = face + right * ((i - 1.5f) * 2.3f) + up * ((j - 1f) * 1.8f);
                Vector3 hx = right * 0.95f, hy = up * 0.7f;
                _lamps.Quad(c - hx - hy, c + hx - hy, c + hx + hy, c - hx + hy, toPitch, Color.white, Vector2.zero);
            }
        }
    }
}
