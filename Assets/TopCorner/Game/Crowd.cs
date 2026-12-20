using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TopCorner.Game
{
    /// <summary>
    /// The fans. People are boxes merged into chunk meshes; each chunk hops as a block, with
    /// staggered timing, so a goal sends a ripple of jumping across the stands.
    /// </summary>
    public sealed class Crowd : MonoBehaviour
    {
        sealed class Chunk
        {
            public MeshBuilder Mesh = new MeshBuilder();
            public Transform Transform;
            public float Phase;
            public float Rate;
        }

        readonly Dictionary<int, Chunk> _byKey = new Dictionary<int, Chunk>();
        readonly List<Chunk> _chunks = new List<Chunk>();
        Swatches _swatches;
        System.Random _rng;
        float _excite;
        float _groan;
        float _hum = 0.15f;

        public static Crowd Create(Transform parent, Swatches swatches, int seed)
        {
            var go = new GameObject("Crowd");
            go.transform.SetParent(parent, false);
            Crowd c = go.AddComponent<Crowd>();
            c._swatches = swatches;
            c._rng = new System.Random(seed);
            return c;
        }

        /// <summary>
        /// Adds one fan standing at feet, facing the pitch along facing. chunkKey groups fans that hop together.
        /// </summary>
        public void AddFan(Vector3 feet, Vector3 facing, Color shirt, int chunkKey)
        {
            if (!_byKey.TryGetValue(chunkKey, out Chunk chunk))
            {
                chunk = new Chunk { Phase = (float)_rng.NextDouble() * Mathf.PI * 2f, Rate = 6.5f + (float)_rng.NextDouble() * 2.5f };
                _byKey[chunkKey] = chunk;
                _chunks.Add(chunk);
            }

            Quaternion rot = Quaternion.LookRotation(-facing);
            Color skin = Palette.Skin[_rng.Next(Palette.Skin.Length)];
            float height = 0.92f + (float)_rng.NextDouble() * 0.16f;
            float width = 0.38f + (float)_rng.NextDouble() * 0.08f;
            Vector3 up = Vector3.up;
            Vector3 side = rot * Vector3.right;

            MeshBuilder mb = chunk.Mesh;
            mb.Box(feet + up * (0.3f + height * 0.5f * 0.75f), new Vector3(width, height * 0.75f, 0.26f), rot, shirt, _swatches.UV(shirt), back: false);
            Vector3 head = feet + up * (0.3f + height * 0.75f + 0.12f);
            mb.Box(head, new Vector3(0.22f, 0.24f, 0.22f), rot, skin, _swatches.UV(skin), back: false);

            double roll = _rng.NextDouble();
            if (roll < 0.14)
            {
                // Arms up.
                Vector3 shoulder = feet + up * (0.3f + height * 0.7f);
                mb.Box(shoulder + side * (width * 0.5f + 0.05f) + up * 0.28f, new Vector3(0.1f, 0.56f, 0.1f), rot, shirt, _swatches.UV(shirt), back: false);
                mb.Box(shoulder - side * (width * 0.5f + 0.05f) + up * 0.28f, new Vector3(0.1f, 0.56f, 0.1f), rot, shirt, _swatches.UV(shirt), back: false);
            }
            else if (roll < 0.2)
            {
                // A scarf held up over the head.
                Color scarf = roll < 0.17 ? Palette.Accent : Palette.Home;
                mb.Box(feet + up * (0.3f + height * 0.75f + 0.5f), new Vector3(0.9f, 0.14f, 0.04f), rot, scarf, _swatches.UV(scarf), back: false);
            }
        }

        /// <summary>Turns the added fans into meshes. Call once, after every fan is added.</summary>
        public void Finish(Material material)
        {
            for (int i = 0; i < _chunks.Count; i++)
            {
                GameObject go = _chunks[i].Mesh.Spawn("Fans " + i, transform, material, castShadows: false);
                _chunks[i].Transform = go.transform;
                _chunks[i].Mesh = null;
            }
            _byKey.Clear();
        }

        /// <summary>Makes the crowd jump. 0..1; bigger moments jump higher and longer.</summary>
        public void Cheer(float intensity)
        {
            _excite = Mathf.Max(_excite, Mathf.Clamp01(intensity) * 1.2f);
            _groan = 0f;
        }

        /// <summary>A collective slump after a miss.</summary>
        public void Groan()
        {
            _groan = 1f;
        }

        /// <summary>Background restlessness: higher while a streak is on.</summary>
        public void SetHum(float hum)
        {
            _hum = Mathf.Clamp01(hum);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _excite = Mathf.MoveTowards(_excite, 0f, dt * 0.3f);
            _groan = Mathf.MoveTowards(_groan, 0f, dt * 0.5f);
            float t = Time.time;
            float jump = Mathf.Min(_excite, 1f) * 0.42f;
            for (int i = 0; i < _chunks.Count; i++)
            {
                Chunk c = _chunks[i];
                if (c.Transform == null) continue;
                float hop = jump * Mathf.Abs(Mathf.Sin(t * c.Rate + c.Phase));
                float fidget = _hum * 0.05f * Mathf.Max(0f, Mathf.Sin(t * 2.1f + c.Phase * 3f));
                float slump = -_groan * 0.1f * Mathf.Clamp01(Mathf.Sin(c.Phase) + 0.6f);
                c.Transform.localPosition = new Vector3(0f, hop + fidget + slump, 0f);
            }
        }
    }
}
