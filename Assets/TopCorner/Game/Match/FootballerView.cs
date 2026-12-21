using TopCorner.Core.Match;
using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>What the view needs from a footballer for one frame; the replay stores these too.</summary>
    public struct PlayerPose
    {
        public Vector3 Pos;
        public Vector3 Vel;
        public Vector3 Dir;
        public float RunPhase;
        public float KickAnim;
        public float TackleAnim;
        public float HeaderAnim;
        public float DiveAnim;
        public float DiveSide;
        public float DiveHeight;
        public bool Holding;
        public bool Celebrating;

        public static PlayerPose From(Footballer f)
        {
            return new PlayerPose
            {
                Pos = f.Pos.ToUnity(), Vel = f.Vel.ToUnity(), Dir = f.Dir.ToUnity(), RunPhase = f.RunPhase,
                KickAnim = f.KickAnim, TackleAnim = f.TackleAnim, HeaderAnim = f.HeaderAnim,
                DiveAnim = f.DiveAnim, DiveSide = f.DiveSide, DiveHeight = f.DiveHeight,
                Holding = f.Holding, Celebrating = f.Celebrating,
            };
        }
    }

    /// <summary>Kit colours for one side, with materials shared by all its players.</summary>
    public sealed class KitMaterials
    {
        public Material Shirt, Trim, Shorts, Socks, KeeperShirt, Gloves;
        public readonly Material[] Skin = new Material[Palette.Skin.Length];
        public readonly Material[] Hair = new Material[Palette.Hair.Length];

        /// <summary>
        /// The club's kit. Pass the other side as rival: when the two shirts look alike (teams can be
        /// recoloured), this side swaps to its trim colour, or to white or black, so the sides stay apart.
        /// </summary>
        public static KitMaterials For(Club club, Club rival = null)
        {
            Color shirt = Palette.Hex(club.Kit);
            Color trim = Palette.Hex(club.Trim);
            if (rival != null)
            {
                Color other = Palette.Hex(rival.Kit);
                if (Alike(shirt, other))
                {
                    Color swap = !Alike(trim, other) ? trim : Alike(Palette.White, other) ? Palette.Hex("#1B1B22") : Palette.White;
                    trim = shirt;
                    shirt = swap;
                }
            }
            var k = new KitMaterials
            {
                Shirt = Mats.Lit(shirt, 0.3f),
                Trim = Mats.Lit(trim, 0.3f),
                Shorts = Mats.Lit(Palette.Hex(club.Shorts), 0.2f),
                Socks = Mats.Lit(shirt, 0.2f),
                KeeperShirt = Mats.Lit(Palette.Hex(club.KeeperKit), 0.3f),
                Gloves = Mats.Lit(Palette.Gloves, 0.3f),
            };
            for (int i = 0; i < k.Skin.Length; i++) k.Skin[i] = Mats.Lit(Palette.Skin[i]);
            for (int i = 0; i < k.Hair.Length; i++) k.Hair[i] = Mats.Lit(Palette.Hair[i]);
            k.ShirtColor = shirt;
            return k;
        }

        /// <summary>The shirt colour this side actually wears.</summary>
        public Color ShirtColor;

        /// <summary>True when two colours are hard to tell apart on the pitch.</summary>
        public static bool Alike(Color a, Color b)
        {
            float dr = a.r - b.r, dg = a.g - b.g, db = a.b - b.b;
            return dr * dr * 0.3f + dg * dg * 0.59f + db * db * 0.11f < 0.03f;
        }
    }

    /// <summary>
    /// One footballer built from primitives: hips, shirt, shorts, limbs and head. Poses come from the
    /// simulation's cues (running, kicking, sliding, heading, diving, holding, celebrating).
    /// </summary>
    public sealed class FootballerView : MonoBehaviour
    {
        const float HipHeight = 0.95f;

        Transform _body, _torso, _head, _hair, _shorts;
        Transform _legL, _legR, _armL, _armR, _footL, _footR, _handL, _handR;
        Transform _marker;
        Material _markerMat;
        float _yaw;
        bool _keeper;
        static Mesh _ringMesh;

        public static FootballerView Create(Transform parent, KitMaterials kit, bool keeper, int number, int look)
        {
            var go = new GameObject((keeper ? "Keeper " : "Player ") + number);
            go.transform.SetParent(parent, false);
            FootballerView v = go.AddComponent<FootballerView>();
            v._keeper = keeper;
            v.Build(kit, keeper, look);
            return v;
        }

        void Build(KitMaterials kit, bool keeper, int look)
        {
            Material shirt = keeper ? kit.KeeperShirt : kit.Shirt;
            Material skin = kit.Skin[look % kit.Skin.Length];
            Material hair = kit.Hair[(look / 2 + look) % kit.Hair.Length];
            Material hands = keeper ? kit.Gloves : skin;

            _body = new GameObject("Body").transform;
            _body.SetParent(transform, false);
            _torso = Prim.Make(PrimitiveType.Capsule, "Shirt", _body, new Vector3(0f, 0.32f, 0f), new Vector3(0.42f, 0.34f, 0.27f), shirt);
            Prim.Make(PrimitiveType.Cube, "Collar", _torso, new Vector3(0f, 0.92f, 0f), new Vector3(0.55f, 0.12f, 0.6f), kit.Trim, false);
            _shorts = Prim.Make(PrimitiveType.Cube, "Shorts", _body, new Vector3(0f, -0.02f, 0f), new Vector3(0.4f, 0.22f, 0.25f), kit.Shorts);
            _head = Prim.Make(PrimitiveType.Sphere, "Head", _body, new Vector3(0f, 0.78f, 0f), new Vector3(0.24f, 0.27f, 0.25f), skin);
            _hair = Prim.Make(PrimitiveType.Sphere, "Hair", _head, new Vector3(0f, 0.22f, -0.06f), new Vector3(1.04f, 0.6f, 1.02f), hair, false);
            _legL = Prim.Make(PrimitiveType.Capsule, "Leg L", _body, Vector3.zero, Vector3.one, kit.Socks);
            _legR = Prim.Make(PrimitiveType.Capsule, "Leg R", _body, Vector3.zero, Vector3.one, kit.Socks);
            _footL = Prim.Make(PrimitiveType.Cube, "Boot L", _body, Vector3.zero, new Vector3(0.11f, 0.08f, 0.24f), kit.Shorts, false);
            _footR = Prim.Make(PrimitiveType.Cube, "Boot R", _body, Vector3.zero, new Vector3(0.11f, 0.08f, 0.24f), kit.Shorts, false);
            _armL = Prim.Make(PrimitiveType.Capsule, "Arm L", _body, Vector3.zero, Vector3.one, shirt);
            _armR = Prim.Make(PrimitiveType.Capsule, "Arm R", _body, Vector3.zero, Vector3.one, shirt);
            _handL = Prim.Make(PrimitiveType.Sphere, "Hand L", _body, Vector3.zero, Vector3.one * (keeper ? 0.15f : 0.1f), hands, false);
            _handR = Prim.Make(PrimitiveType.Sphere, "Hand R", _body, Vector3.zero, Vector3.one * (keeper ? 0.15f : 0.1f), hands, false);

            _markerMat = new Material(Mats.Unlit(Palette.Accent));
            if (_ringMesh == null) _ringMesh = Prim.Ring(0.55f, 0.75f, 40, Color.white, Color.white);
            var ring = Prim.MeshObject("Marker", transform, _ringMesh, _markerMat);
            _marker = ring.transform;
            _marker.localPosition = new Vector3(0f, 0.03f, 0f);
            _marker.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.SetActive(false);
        }

        void OnDestroy()
        {
            if (_markerMat != null) Destroy(_markerMat);
        }

        /// <summary>Shows the ring under the player you control (or the pass target, in another colour).</summary>
        public void SetMarker(bool on, Color color)
        {
            if (_marker.gameObject.activeSelf != on) _marker.gameObject.SetActive(on);
            if (on) _markerMat.color = color;
        }

        public void Sync(in PlayerPose p, float dt, bool snap)
        {
            Vector3 flatVel = new Vector3(p.Vel.x, 0f, p.Vel.z);
            float speed = flatVel.magnitude;
            Vector3 face = new Vector3(p.Dir.x, 0f, p.Dir.z);
            if (face.sqrMagnitude < 1e-4f) face = speed > 0.3f ? flatVel : transform.forward;
            float targetYaw = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
            _yaw = snap ? targetYaw : Mathf.LerpAngle(_yaw, targetYaw, 1f - Mathf.Exp(-14f * dt));
            transform.SetPositionAndRotation(new Vector3(p.Pos.x, 0f, p.Pos.z), Quaternion.Euler(0f, _yaw, 0f));

            float run = Mathf.Clamp01(speed / 7.5f);
            float phase = p.RunPhase;
            float swing = Mathf.Sin(phase) * Mathf.Lerp(0.05f, 0.5f, run);
            float bob = Mathf.Abs(Mathf.Cos(phase)) * 0.06f * run;
            float lean = 8f * run;

            float hipY = HipHeight + bob;
            Vector3 hipOffset = Vector3.zero;
            Quaternion bodyRot = Quaternion.identity;

            Vector3 footL = new Vector3(-0.12f, -hipY + 0.06f, swing);
            Vector3 footR = new Vector3(0.12f, -hipY + 0.06f, -swing);
            footL.y += Mathf.Max(0f, -Mathf.Sin(phase)) * 0.18f * run;
            footR.y += Mathf.Max(0f, Mathf.Sin(phase)) * 0.18f * run;
            Vector3 handL = new Vector3(-0.3f, 0.12f, -swing * 0.7f);
            Vector3 handR = new Vector3(0.3f, 0.12f, swing * 0.7f);

            if (p.KickAnim > 0f)
            {
                // Wind back, then swing through: the kick cue counts down from 0.3 s.
                float t = 1f - p.KickAnim / 0.3f;
                float k = t < 0.35f ? -Mathf.Sin(t / 0.35f * Mathf.PI * 0.5f) : Mathf.Sin((t - 0.35f) / 0.65f * Mathf.PI);
                footR = new Vector3(0.1f, -hipY + 0.12f + Mathf.Max(0f, k) * 0.45f, k * 0.75f);
                footL = new Vector3(-0.14f, -hipY + 0.06f, -0.08f);
                handL = new Vector3(-0.5f, 0.25f, 0.1f);
                handR = new Vector3(0.45f, 0.18f, -0.15f);
                lean = -6f * Mathf.Max(0f, k);
            }
            if (p.TackleAnim > 0f)
            {
                // A slide: low, leaning back, front leg out.
                float s = Mathf.Sin(Mathf.Clamp01(1f - p.TackleAnim / 0.45f) * Mathf.PI);
                hipY = Mathf.Lerp(hipY, 0.35f, s);
                footR = Vector3.Lerp(footR, new Vector3(0.1f, -0.28f, 0.85f), s);
                footL = Vector3.Lerp(footL, new Vector3(-0.15f, -0.3f, 0.35f), s);
                handL = Vector3.Lerp(handL, new Vector3(-0.45f, -0.25f, -0.25f), s);
                lean = Mathf.Lerp(lean, -42f, s);
            }
            if (p.HeaderAnim > 0f)
            {
                float s = Mathf.Sin(Mathf.Clamp01(1f - p.HeaderAnim / 0.45f) * Mathf.PI);
                hipOffset.y += 0.45f * s;
                handL = new Vector3(-0.42f, 0.32f, 0.05f);
                handR = new Vector3(0.42f, 0.32f, 0.05f);
                footL.y += 0.1f * s;
                lean = 18f * s;
            }

            if (_keeper && p.DiveAnim > 0f)
            {
                float d = Mathf.Clamp01((1f - p.DiveAnim) / 0.35f);
                float side = p.DiveSide == 0f ? 1f : Mathf.Sign(p.DiveSide);
                float roll = Mathf.Lerp(0f, 80f, d) * side;
                bodyRot = Quaternion.Euler(0f, 0f, -roll);
                hipY = Mathf.Lerp(hipY, 0.35f + 1.1f * p.DiveHeight, d);
                handL = new Vector3(-0.12f, 0.95f, 0.1f);
                handR = new Vector3(0.12f, 0.95f, 0.1f);
                footL = new Vector3(-0.2f, -0.85f, 0f);
                footR = new Vector3(0.2f, -0.85f, 0f);
                lean = 0f;
            }
            else if (p.Holding)
            {
                handL = new Vector3(-0.12f, 0.2f, 0.3f);
                handR = new Vector3(0.12f, 0.2f, 0.3f);
            }
            if (p.Celebrating)
            {
                float t = Time.time * 7f + p.Pos.x;
                hipOffset.y += Mathf.Abs(Mathf.Sin(t)) * 0.18f;
                handL = new Vector3(-0.35f, 0.95f + 0.08f * Mathf.Sin(t), 0.05f);
                handR = new Vector3(0.35f, 0.95f - 0.08f * Mathf.Sin(t), 0.05f);
                lean = 0f;
            }

            _body.localPosition = new Vector3(0f, hipY, 0f) + hipOffset;
            _body.localRotation = bodyRot * Quaternion.Euler(lean, 0f, 0f);

            Prim.Limb(_legL, new Vector3(-0.11f, -0.08f, 0f), footL, 0.17f);
            Prim.Limb(_legR, new Vector3(0.11f, -0.08f, 0f), footR, 0.17f);
            _footL.localPosition = footL + new Vector3(0f, -0.04f, 0.06f);
            _footR.localPosition = footR + new Vector3(0f, -0.04f, 0.06f);
            Prim.Limb(_armL, new Vector3(-0.24f, 0.52f, 0f), handL, 0.12f);
            Prim.Limb(_armR, new Vector3(0.24f, 0.52f, 0f), handR, 0.12f);
            _handL.localPosition = handL;
            _handR.localPosition = handR;
        }
    }
}
