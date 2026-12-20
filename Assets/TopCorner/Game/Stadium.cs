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
        const float LineWidth = 0.12f;
        const float LineY = 0.012f;
        const float FanSpacing = 0.72f;
        const float Occupancy = 0.82f;

        public NetView Net { get; private set; }
        public Crowd Crowd { get; private set; }
        public LedBoards Boards { get; private set; }
        public Light Sun { get; private set; }

        Swatches _sw;
        MeshBuilder _structure;
        MeshBuilder _lamps;
        System.Random _rng;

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

            Sun = Sky.ApplyLighting();
            Sky.Build(transform);
            BuildPitch();
            BuildMarkings();
            BuildGoal();
            Net = NetView.Build(transform);

            Crowd = Crowd.Create(transform, _sw, 7);
            Boards = LedBoards.Create(transform);
            BuildBoards();
            BuildStands();
            BuildFloodlights();
            BuildCornerFlags();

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
            const float x0 = -48f, x1 = 48f, z0 = -72f, z1 = 9f;
            const float tile = 11f; // two mowing stripes per texture repeat
            grass.Quad(new Vector3(x0, 0f, z0), new Vector3(x1, 0f, z0), new Vector3(x1, 0f, z1), new Vector3(x0, 0f, z1), Vector3.up, Color.white,
                new Vector2(x0 / tile, z0 / tile), new Vector2(x1 / tile, z0 / tile), new Vector2(x1 / tile, z1 / tile), new Vector2(x0 / tile, z1 / tile));
            GameObject g = grass.Spawn("Pitch", transform, Mats.LitTextured(Tex.Grass(), Color.white, 0.05f), castShadows: false);

            var apron = new MeshBuilder();
            apron.Quad(new Vector3(-140f, -0.02f, -160f), new Vector3(140f, -0.02f, -160f), new Vector3(140f, -0.02f, 90f), new Vector3(-140f, -0.02f, 90f),
                Vector3.up, Palette.Shadow, _sw.UV(Palette.Concrete));
            apron.Spawn("Apron", g.transform, Mats.Lit(Palette.Concrete, 0.05f), castShadows: false);
        }

        void BuildMarkings()
        {
            var mb = new MeshBuilder();
            Color c = Palette.Chalk;
            Line(mb, new Vector2(-TouchX, 0f), new Vector2(TouchX, 0f), c);
            Line(mb, new Vector2(-TouchX, 0f), new Vector2(-TouchX, HalfwayZ), c);
            Line(mb, new Vector2(TouchX, 0f), new Vector2(TouchX, HalfwayZ), c);
            Line(mb, new Vector2(-TouchX, HalfwayZ), new Vector2(TouchX, HalfwayZ), c);

            // Penalty area and goal area.
            Rect(mb, 20.16f, 16.5f, c);
            Rect(mb, 9.16f, 5.5f, c);

            // Penalty spot, the arc outside the area, the centre circle and the corner arcs.
            Arc(mb, new Vector2(0f, -11f), 0.11f, 0f, 360f, c, filled: true);
            float half = Mathf.Acos(5.5f / 9.15f) * Mathf.Rad2Deg;
            Arc(mb, new Vector2(0f, -11f), 9.15f, 180f - half, 180f + half, c);
            Arc(mb, new Vector2(0f, HalfwayZ), 9.15f, 90f, 270f, c);
            Arc(mb, new Vector2(0f, HalfwayZ), 0.15f, 0f, 360f, c, filled: true);
            Arc(mb, new Vector2(-TouchX, 0f), 1f, 90f, 180f, c);
            Arc(mb, new Vector2(TouchX, 0f), 1f, 180f, 270f, c);

            GameObject go = mb.Spawn("Markings", transform, Mats.Lit(Palette.Chalk, 0.05f), castShadows: false);
            go.transform.localPosition = new Vector3(0f, LineY, 0f);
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

        void BuildGoal()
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
            frame.Spawn("Goal frame", transform, Mats.Lit(Palette.Frame, 0.65f));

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
            support.Spawn("Goal supports", transform, Mats.Lit(Palette.Pylon, 0.4f));
        }

        void BuildCornerFlags()
        {
            foreach (float x in new[] { -TouchX, TouchX })
            {
                var mb = new MeshBuilder();
                mb.Cylinder(new Vector3(x, 0f, 0f), new Vector3(x, 1.5f, 0f), 0.025f, 8, Palette.White, Vector2.zero);
                mb.Spawn("Corner post", transform, Mats.Lit(Palette.White, 0.3f));
                var flag = new MeshBuilder();
                float dir = -Mathf.Sign(x);
                flag.Tri(new Vector3(x, 1.5f, 0f), new Vector3(x, 1.12f, 0f), new Vector3(x + dir * 0.45f, 1.31f, -0.1f), Vector3.back, Palette.Accent, Vector2.zero);
                flag.Spawn("Corner flag", transform, Mats.Unlit(Palette.Accent), castShadows: false);
            }
        }

        // ---------------------------------------------------------------- boards

        void BuildBoards()
        {
            int a = Boards.AddChannel(Tex.Board(Palette.Home, Palette.Accent), Color.white, 0.12f);
            int b = Boards.AddChannel(Tex.Board(Palette.Rival, Palette.White), Color.white, -0.1f);
            int ribbon = Boards.AddChannel(Tex.Board(Palette.Home, Palette.Good), Color.white, 0.06f);
            const float seg = 8f, h = 0.95f;

            // Behind the goal, facing the pitch.
            for (int i = 0; i < 10; i++)
            {
                float x = -40f + i * seg;
                Boards.AddStrip(i % 2 == 0 ? a : b, new Vector3(x, 0f, 4.6f), new Vector3(seg, 0f, 0f), h, Vector3.back, 10f);
                Backing(new Vector3(x + seg * 0.5f, h * 0.5f, 4.85f), new Vector3(seg, h, 0.3f), Quaternion.identity);
            }

            // Along both touchlines.
            foreach (float side in new[] { -1f, 1f })
            {
                for (int i = 0; i < 8; i++)
                {
                    float z = 3f - (i + 1) * seg;
                    Vector3 start = new Vector3(side * 38f, 0f, side > 0 ? z : z + seg);
                    Vector3 along = new Vector3(0f, 0f, side > 0 ? seg : -seg);
                    Boards.AddStrip((i + (side > 0 ? 1 : 0)) % 2 == 0 ? a : b, start, along, h, new Vector3(-side, 0f, 0f), 10f);
                    Backing(new Vector3(side * 38.25f, h * 0.5f, z + seg * 0.5f), new Vector3(0.3f, h, seg), Quaternion.identity);
                }
            }

            // LED ribbon along the upper tier's front behind the goal.
            Boards.AddStrip(ribbon, new Vector3(-62f, 8.45f, 18.98f), new Vector3(124f, 0f, 0f), 0.95f, Vector3.back);
        }

        void Backing(Vector3 center, Vector3 size, Quaternion rot)
        {
            _structure.Box(center, size, rot, Palette.Shadow, _sw.UV(Palette.Shadow));
        }

        // ---------------------------------------------------------------- stands

        void BuildStands()
        {
            // Behind the goal: a lower tier, a dark concourse band, an upper tier, a roof.
            Tier(new Vector3(-62f, 0f, 9f), Vector3.right, Vector3.forward, 124f, 16, 0.8f, 0.42f, 0.6f, 0f, 0, HomeShirt);
            _structure.Box(new Vector3(0f, 8.2f, 22.2f), new Vector3(124f, 3.2f, 0.6f), Quaternion.identity, Palette.Shadow, _sw.UV(Palette.Shadow));
            Tier(new Vector3(-62f, 0f, 19f), Vector3.right, Vector3.forward, 124f, 12, 0.85f, 0.55f, 9.4f, 8.4f, 1, HomeShirt);
            Roof(new Vector3(0f, 19.6f, 24f), new Vector3(126f, 0.5f, 14f), Quaternion.Euler(-6f, 0f, 0f), new Vector3(-62f, 18.7f, 17.1f), Vector3.right, 124f, Vector3.back);

            // Along each touchline: one tier and a roof. The far end of the left stand holds the away fans.
            Tier(new Vector3(-41f, 0f, 9f), Vector3.back, Vector3.left, 70f, 18, 0.8f, 0.42f, 0.6f, 0f, 2, AwayCornerShirt);
            Tier(new Vector3(41f, 0f, -61f), Vector3.forward, Vector3.right, 70f, 18, 0.8f, 0.42f, 0.6f, 0f, 3, HomeShirt);
            Roof(new Vector3(-50f, 12.6f, -26f), new Vector3(15f, 0.5f, 72f), Quaternion.Euler(0f, 0f, -6f), new Vector3(-42.6f, 11.7f, 9f), Vector3.back, 70f, Vector3.right);
            Roof(new Vector3(50f, 12.6f, -26f), new Vector3(15f, 0.5f, 72f), Quaternion.Euler(0f, 0f, 6f), new Vector3(42.6f, 11.7f, -61f), Vector3.forward, 70f, Vector3.left);

            // Back walls so the sky never shows through below the roofs.
            _structure.Box(new Vector3(0f, 10f, 30.6f), new Vector3(126f, 20f, 0.8f), Quaternion.identity, Palette.StandsTrim, _sw.UV(Palette.StandsTrim));
            _structure.Box(new Vector3(-56.2f, 6.5f, -26f), new Vector3(0.8f, 13f, 72f), Quaternion.identity, Palette.StandsTrim, _sw.UV(Palette.StandsTrim));
            _structure.Box(new Vector3(56.2f, 6.5f, -26f), new Vector3(0.8f, 13f, 72f), Quaternion.identity, Palette.StandsTrim, _sw.UV(Palette.StandsTrim));
        }

        Color HomeShirt(float along, int row)
        {
            Color[] c = Palette.Crowd;
            return c[_rng.Next(c.Length)];
        }

        Color AwayCornerShirt(float along, int row)
        {
            if (along > 48f) return _rng.NextDouble() < 0.8 ? Palette.Rival : Palette.White;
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
                var basePos = new Vector3(x, 0f, 36f);
                var head = new Vector3(x, 44f, 36f);
                _structure.Cylinder(basePos, head, 0.7f, 10, Palette.Pylon, _sw.UV(Palette.Pylon), caps: false);

                Vector3 toPitch = (new Vector3(0f, 0f, -10f) - head).normalized;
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
}
