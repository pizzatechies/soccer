using System.Collections.Generic;
using TopCorner.Core;
using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>The defensive wall: rival players who face the ball and jump as it's struck.</summary>
    public sealed class WallView : MonoBehaviour
    {
        readonly List<Transform> _men = new List<Transform>();
        readonly List<float> _x = new List<float>();
        readonly List<float> _z = new List<float>();
        int _count;

        public static WallView Create(Transform parent)
        {
            var go = new GameObject("Wall");
            go.transform.SetParent(parent, false);
            return go.AddComponent<WallView>();
        }

        Transform MakeMan(int index)
        {
            var root = new GameObject("Defender " + (index + 1)).transform;
            root.SetParent(transform, false);
            Material shirt = Mats.Lit(Palette.Rival, 0.25f);
            Material shorts = Mats.Lit(Palette.RivalShorts);
            Material skin = Mats.Lit(Palette.Skin[(index + 1) % Palette.Skin.Length]);
            Material hair = Mats.Lit(Palette.Hair[(index + 2) % Palette.Hair.Length]);
            Material socks = Mats.Lit(Palette.Rival, 0.25f);

            // Local space: feet at y = 0, facing +z (toward the ball).
            Prim.Limb(Prim.Make(PrimitiveType.Capsule, "Leg L", root, Vector3.zero, Vector3.one, socks), new Vector3(-0.11f, 0.78f, 0f), new Vector3(-0.13f, 0.08f, 0f), 0.16f);
            Prim.Limb(Prim.Make(PrimitiveType.Capsule, "Leg R", root, Vector3.zero, Vector3.one, socks), new Vector3(0.11f, 0.78f, 0f), new Vector3(0.13f, 0.08f, 0f), 0.16f);
            Prim.Make(PrimitiveType.Cube, "Shorts", root, new Vector3(0f, 0.83f, 0f), new Vector3(0.44f, 0.28f, 0.28f), shorts);
            Prim.Make(PrimitiveType.Cube, "Shirt", root, new Vector3(0f, 1.25f, 0f), new Vector3(0.48f, 0.6f, 0.3f), shirt);
            Prim.Make(PrimitiveType.Sphere, "Head", root, new Vector3(0f, 1.67f, 0f), new Vector3(0.26f, 0.28f, 0.26f), skin);
            Prim.Make(PrimitiveType.Sphere, "Hair", root, new Vector3(0f, 1.73f, -0.03f), new Vector3(0.28f, 0.18f, 0.27f), hair);
            // Hands guarding the front, the classic wall pose.
            Prim.Limb(Prim.Make(PrimitiveType.Capsule, "Arm L", root, Vector3.zero, Vector3.one, shirt), new Vector3(-0.27f, 1.45f, 0f), new Vector3(-0.06f, 0.95f, 0.2f), 0.13f);
            Prim.Limb(Prim.Make(PrimitiveType.Capsule, "Arm R", root, Vector3.zero, Vector3.one, shirt), new Vector3(0.27f, 1.45f, 0f), new Vector3(0.06f, 0.95f, 0.2f), 0.13f);
            return root;
        }

        /// <summary>Lines the wall up for a kick from ballPos (count may be 0).</summary>
        public void Show(IReadOnlyList<WallPlayer> wall, Vector3 ballPos)
        {
            _count = wall?.Count ?? 0;
            while (_men.Count < _count) _men.Add(MakeMan(_men.Count));
            _x.Clear();
            _z.Clear();
            for (int i = 0; i < _men.Count; i++)
            {
                bool on = i < _count;
                _men[i].gameObject.SetActive(on);
                if (!on) continue;
                var pos = new Vector3(wall[i].X, 0f, wall[i].Z);
                Vector3 face = ballPos - pos;
                face.y = 0f;
                _men[i].SetPositionAndRotation(pos, Quaternion.LookRotation(face.sqrMagnitude > 1e-4f ? face : Vector3.back));
                _x.Add(wall[i].X);
                _z.Add(wall[i].Z);
            }
        }

        /// <summary>Jumps the wall in step with the simulator's collision capsules.</summary>
        public void Sync(float timeSinceKick, bool kicked)
        {
            float jump = kicked ? ShotSimulator.WallJump(timeSinceKick) : 0f;
            for (int i = 0; i < _count; i++)
            {
                // Before the kick: a nervous shuffle, slightly out of step.
                float idle = kicked ? 0f : 0.015f * Mathf.Abs(Mathf.Sin(Time.time * 3.1f + i * 1.3f));
                Vector3 p = _men[i].position;
                p.y = jump + idle;
                _men[i].position = p;
            }
        }
    }
}
