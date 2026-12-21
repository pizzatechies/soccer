using UnityEngine;
using UnityEngine.Rendering;

namespace TopCorner.Game
{
    /// <summary>The dusk sky dome, the key light, ambient light and fog.</summary>
    public static class Sky
    {
        const float Radius = 480f;
        const int Segments = 48;

        // Direction the sun's light travels: from behind the shooter's left shoulder toward the goal.
        public static readonly Quaternion SunRotation = Quaternion.Euler(38f, 40f, 0f);

        public static GameObject Build(Transform parent)
        {
            float[] rings = { -30f, -4f, 0f, 3f, 8f, 16f, 28f, 45f, 65f, 90f };
            var mb = new MeshBuilder();
            Vector3 sunAway = SunRotation * Vector3.forward;
            var toSun = new Vector2(-sunAway.x, -sunAway.z).normalized;

            for (int r = 0; r < rings.Length - 1; r++)
            {
                float e0 = rings[r], e1 = rings[r + 1];
                for (int s = 0; s < Segments; s++)
                {
                    float a0 = s / (float)Segments * Mathf.PI * 2f;
                    float a1 = (s + 1) / (float)Segments * Mathf.PI * 2f;
                    Vector3 p00 = Dir(e0, a0), p10 = Dir(e0, a1), p11 = Dir(e1, a1), p01 = Dir(e1, a0);
                    Color c00 = ColorAt(e0, a0, toSun), c10 = ColorAt(e0, a1, toSun);
                    Color c11 = ColorAt(e1, a1, toSun), c01 = ColorAt(e1, a0, toSun);
                    QuadColors(mb, p00 * Radius, p10 * Radius, p11 * Radius, p01 * Radius, c00, c10, c11, c01);
                }
            }

            GameObject go = mb.Spawn("Sky", parent, Mats.UnlitBackground(), castShadows: false);
            go.GetComponent<MeshRenderer>().receiveShadows = false;
            return go;
        }

        static void QuadColors(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color ca, Color cb, Color cc, Color cd)
        {
            // Two triangles so each corner keeps its own colour; the sky shader draws both sides.
            Vector3 inward = -(a + c).normalized;
            mb.TriColors(a, b, c, inward, ca, cb, cc);
            mb.TriColors(a, c, d, inward, ca, cc, cd);
        }

        static Vector3 Dir(float elevationDeg, float azimuth)
        {
            float e = elevationDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(e) * Mathf.Sin(azimuth), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Cos(azimuth));
        }

        static Color ColorAt(float elevationDeg, float azimuth, Vector2 toSun)
        {
            var flat = new Vector2(Mathf.Sin(azimuth), Mathf.Cos(azimuth));
            float sunward = (Vector2.Dot(flat, toSun) + 1f) * 0.5f; // 0 facing away from the sun, 1 toward it
            Color horizon = Color.Lerp(Color.Lerp(Palette.Horizon, Palette.SkyMid, 0.35f), Palette.Horizon * 1.15f, sunward);
            if (elevationDeg <= 0f) return Color.Lerp(horizon, Palette.Fog, Mathf.InverseLerp(0f, -12f, elevationDeg));
            if (elevationDeg <= 3f) return horizon;
            if (elevationDeg <= 16f) return Color.Lerp(horizon, Palette.SkyMid, Mathf.InverseLerp(3f, 16f, elevationDeg));
            if (elevationDeg <= 45f) return Color.Lerp(Palette.SkyMid, Palette.SkyTop, Mathf.InverseLerp(16f, 45f, elevationDeg));
            return Palette.SkyTop;
        }

        /// <summary>Key light, gradient ambient and fog for the dusk look. Uses the scene's light if there is one.</summary>
        public static Light ApplyLighting()
        {
            Light sun = RenderSettings.sun;
            if (sun == null)
            {
                foreach (Light l in Object.FindObjectsByType<Light>())
                {
                    if (l.type == LightType.Directional) { sun = l; break; }
                }
            }
            if (sun == null)
            {
                var go = new GameObject("Sun");
                sun = go.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.transform.rotation = SunRotation;
            sun.color = Palette.KeyLight;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            RenderSettings.sun = sun;

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.AmbientSky;
            RenderSettings.ambientEquatorColor = Palette.AmbientEquator;
            RenderSettings.ambientGroundColor = Palette.AmbientGround;

            // The scene has no baked lighting for this look, so the ambient probe is written by hand.
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(Palette.AmbientEquator * 0.5f);
            sh.AddDirectionalLight(Vector3.up, Palette.AmbientSky, 0.55f);
            sh.AddDirectionalLight(Vector3.down, Palette.AmbientGround, 0.25f);
            RenderSettings.ambientProbe = sh;
            RenderSettings.reflectionIntensity = 0.4f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Palette.Fog;
            RenderSettings.fogStartDistance = 70f;
            RenderSettings.fogEndDistance = 340f;
            return sun;
        }
    }
}
