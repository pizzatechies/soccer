using TopCorner.Core;
using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>
    /// The goalkeeper, built from primitives and posed every frame from the keeper brain:
    /// side-step, dive roll, lift, and arms swinging from ready to full stretch.
    /// </summary>
    public sealed class KeeperView : MonoBehaviour
    {
        Transform _hip;
        Transform _legL, _legR, _armL, _armR, _gloveL, _gloveR;
        float _celebrate;

        public static KeeperView Create(Transform parent)
        {
            var go = new GameObject("Keeper");
            go.transform.SetParent(parent, false);
            KeeperView k = go.AddComponent<KeeperView>();
            k.Build();
            return k;
        }

        void Build()
        {
            _hip = new GameObject("Hip").transform;
            _hip.SetParent(transform, false);
            Material kit = Mats.Lit(Palette.Keeper, 0.25f);
            Material shorts = Mats.Lit(Palette.KeeperShorts);
            Material skin = Mats.Lit(Palette.Skin[0]);
            Material gloves = Mats.Lit(Palette.Gloves, 0.3f);
            Material hair = Mats.Lit(Palette.Hair[0]);

            _legL = Prim.Make(PrimitiveType.Capsule, "Leg L", _hip, Vector3.zero, Vector3.one, kit);
            _legR = Prim.Make(PrimitiveType.Capsule, "Leg R", _hip, Vector3.zero, Vector3.one, kit);
            Prim.Make(PrimitiveType.Cube, "Shorts", _hip, new Vector3(0f, -0.08f, 0f), new Vector3(0.44f, 0.28f, 0.28f), shorts);
            Prim.Make(PrimitiveType.Cube, "Shirt", _hip, new Vector3(0f, 0.3f, 0f), new Vector3(0.46f, 0.6f, 0.28f), kit);
            Prim.Make(PrimitiveType.Sphere, "Head", _hip, new Vector3(0f, 0.75f, 0f), new Vector3(0.27f, 0.29f, 0.27f), skin);
            Prim.Make(PrimitiveType.Sphere, "Hair", _hip, new Vector3(0f, 0.81f, 0.03f), new Vector3(0.29f, 0.2f, 0.28f), hair);
            _armL = Prim.Make(PrimitiveType.Capsule, "Arm L", _hip, Vector3.zero, Vector3.one, kit);
            _armR = Prim.Make(PrimitiveType.Capsule, "Arm R", _hip, Vector3.zero, Vector3.one, kit);
            _gloveL = Prim.Make(PrimitiveType.Sphere, "Glove L", _hip, Vector3.zero, Vector3.one * 0.2f, gloves);
            _gloveR = Prim.Make(PrimitiveType.Sphere, "Glove R", _hip, Vector3.zero, Vector3.one * 0.2f, gloves);
        }

        /// <summary>Arms-up celebration after a save, for a moment.</summary>
        public void Celebrate()
        {
            _celebrate = 1.2f;
        }

        /// <summary>Poses the keeper from the brain. Before the kick he bounces on his toes.</summary>
        public void Sync(KeeperBrain brain, bool kicked)
        {
            if (brain == null) return;
            KeeperPose pose = brain.Pose;
            Vector3 hip = brain.Hip.ToUnity();
            float t = Time.time;
            float dive = Mathf.Clamp01(pose.Dive01);

            if (!kicked)
            {
                hip.y += 0.035f * Mathf.Abs(Mathf.Sin(t * 4.2f));
                hip.x += 0.04f * Mathf.Sin(t * 2.1f);
            }
            _hip.position = hip;
            _hip.rotation = Quaternion.Euler(0f, 0f, -pose.Roll * Mathf.Rad2Deg);

            float sway = kicked ? 0f : 0.05f * Mathf.Sin(t * 4.2f);
            _celebrate = Mathf.Max(0f, _celebrate - Time.deltaTime);
            float up = _celebrate > 0f ? 1f : dive;

            // Hands follow the same path as the brain's arm collider: spread at chest height, then overhead.
            Vector3 handL = Vector3.Lerp(new Vector3(-0.72f, 0.35f + sway, -0.1f), new Vector3(-0.08f, 1.25f, 0f), up);
            Vector3 handR = Vector3.Lerp(new Vector3(0.72f, 0.35f - sway, -0.1f), new Vector3(0.08f, 1.25f, 0f), up);
            if (_celebrate > 0f)
            {
                handL.x -= 0.3f;
                handR.x += 0.3f;
            }
            Prim.Limb(_armL, new Vector3(-0.22f, 0.52f, 0f), handL, 0.13f);
            Prim.Limb(_armR, new Vector3(0.22f, 0.52f, 0f), handR, 0.13f);
            _gloveL.localPosition = handL;
            _gloveR.localPosition = handR;

            float spread = Mathf.Lerp(0.13f, 0.3f, dive);
            float bend = kicked ? 0f : 0.05f;
            Prim.Limb(_legL, new Vector3(-0.11f, -0.1f, 0f), new Vector3(-spread, -0.93f + bend, -bend), 0.16f);
            Prim.Limb(_legR, new Vector3(0.11f, -0.1f, 0f), new Vector3(spread, -0.93f + bend, -bend), 0.16f);
        }
    }
}
