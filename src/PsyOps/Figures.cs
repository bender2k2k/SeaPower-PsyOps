using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SeaPower;
using UnityEngine;

namespace PsyOps
{
    /// <summary>The surfers seen: one mesh for each posture, board included, a small texture, painted with the helicopter's own shader.</summary>
    internal static class Figures
    {
        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
        static readonly Material[] Paints = new Material[2];
        static readonly List<GameObject> Drops = new List<GameObject>();
        static bool _read; static Texture2D _tex, _spec;

        static string Folder => Path.Combine(Path.GetDirectoryName(typeof(Figures).Assembly.Location) ?? "", "people");

        public static void Reset() { for (int i = 0; i < 2; i++) { if (Paints[i] != null) UnityEngine.Object.Destroy(Paints[i]); Paints[i] = null; } }

        /// <summary>BPM1, as in Boarding Parties: name, vertices (position, normal, uv; metres), 16-bit triangles.</summary>
        static void Load()
        {
            if (_read) return; _read = true;
            try
            {
                using (var r = new BinaryReader(File.OpenRead(Path.Combine(Folder, "surfers.mesh"))))
                {
                    if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "BPM1") throw new InvalidDataException("not a BPM1 file");
                    int n = r.ReadInt32();
                    for (int i = 0; i < n; i++)
                    {
                        string name = Encoding.ASCII.GetString(r.ReadBytes(r.ReadInt32())); int nv = r.ReadInt32(), ni = r.ReadInt32();
                        var v = new Vector3[nv]; var no = new Vector3[nv]; var uv = new Vector2[nv]; var t = new int[ni];
                        for (int k = 0; k < nv; k++) { v[k] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) * U.M; no[k] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); uv[k] = new Vector2(r.ReadSingle(), r.ReadSingle()); }
                        for (int k = 0; k < ni; k++) t[k] = r.ReadUInt16();
                        var m = new Mesh { name = "PsyOps_" + name, vertices = v, normals = no, uv = uv, triangles = t };
                        m.RecalculateTangents(); m.RecalculateBounds(); m.UploadMeshData(true); Meshes[name] = m;
                    }
                }
                _tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { anisoLevel = 2 };
                ImageConversion.LoadImage(_tex, File.ReadAllBytes(Path.Combine(Folder, "surfers.png")));
                Plugin.Log("Figures: " + Meshes.Count + " postures");
            }
            catch (Exception e) { Plugin.Log("Figures: " + e.Message); }
        }

        static Material Paint(int who, ObjectBase like)
        {
            if (Paints[who] != null) return Paints[who];
            Load(); if (_tex == null) return null;
            foreach (Renderer r in like.GetComponentsInChildren<Renderer>(true))
            {
                Material s = r is MeshRenderer ? r.sharedMaterial : null;
                if (s == null || !s.HasProperty("_Color") || !s.HasProperty("_MainTex") || s.renderQueue >= 2500) continue;
                var m = new Material(s) { name = "PsyOps_surfer" };
                m.SetTexture("_MainTex", _tex); m.SetTextureScale("_MainTex", Vector2.one);
                m.SetTextureOffset("_MainTex", new Vector2(0f, who == 0 ? 0f : 0.5f));            // two men in one texture, one above the other
                m.SetColor("_Color", new Color(0.7f, 0.7f, 0.7f, 1f));
                if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null);
                if (m.HasProperty("_SpecTex"))
                {
                    if (_spec == null) { _spec = new Texture2D(2, 2); var c = new Color(0.1f, 0.1f, 0.1f, 0.25f); _spec.SetPixels(new[] { c, c, c, c }); _spec.Apply(); }
                    m.SetTexture("_SpecTex", _spec);
                }
                return Paints[who] = m;
            }
            return null;
        }

        public static Figure New(int who, ObjectBase like)
        {
            Material m = Paint(who, like); if (m == null) return null;
            var g = new GameObject("PsyOps_surfer"); var f = new Figure { G = g, F = g.AddComponent<MeshFilter>(), R = g.AddComponent<MeshRenderer>() };
            f.R.sharedMaterial = m; f.Pose("jump"); return f;
        }

        internal sealed class Figure
        {
            public GameObject G; public MeshFilter F; public MeshRenderer R; string _pose; bool _on = true;
            public void Pose(string p) { if (p != _pose && Meshes.TryGetValue(p, out Mesh m)) { _pose = p; F.sharedMesh = m; } }
            public void Show(bool on) { _on = on; if (R != null) R.enabled = on; }
            public void Put(Vector3 at, float pitch, float heading, float roll)
            {
                if (G == null) return; G.transform.position = at; G.transform.eulerAngles = new Vector3(pitch, heading, roll);
                Camera c = Camera.main; bool see = _on && (c == null || (c.transform.position - at).sqrMagnitude < 1600f); if (R.enabled != see) R.enabled = see;
            }
            public void Kill() { if (G != null) UnityEngine.Object.Destroy(G); G = null; }
        }

        /// <summary>A little foam where they go in.</summary>
        public static void Splash(Vector3 at)
        {
            try
            {
                if (!Meshes.TryGetValue("splash", out Mesh m) || (Paints[0] ?? Paints[1]) == null) return;
                var g = new GameObject("PsyOps_splash"); g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = Paints[0] ?? Paints[1];
                g.transform.position = at; g.AddComponent<Foam>();
            }
            catch { }
        }

        internal sealed class Foam : MonoBehaviour
        {
            float _t;
            void Update()
            {
                _t += GameTime.deltaTime; float u = _t / 1.1f; if (u >= 1f) { Destroy(gameObject); return; }
                transform.localScale = new Vector3(0.4f + u, Mathf.Max(0.02f, 4f * u * (1f - u)), 0.4f + u);
            }
        }
    }
}
