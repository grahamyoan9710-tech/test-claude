using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using ClashHorizon.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ClashHorizon.Game
{
    // A map built in small cubes (tools/blender/maps, Resources/Stages/<key>): drawn in 3D behind the fight at the fight
    // target's own resolution (no pixel grid to crawl), so the cubes stay smooth and still when the camera moves or shakes. The camera
    // is level with its lens shifted down, so the fight plane (depth 0) lands exactly where the 2D fight camera puts the
    // world: the floors under the fighters' feet, the walls they bounce off. Blender units: x right, y depth, z up;
    // 1 BU = 100 world units.
    public static class VoxelSet
    {
        [Serializable] class Layer { public string file; public float[] corners; }
        [Serializable] class Meta { public float dist, eye, expo, fogk, d0, edge; public string fog; public Layer[] layers; public bool pixel; }
        sealed class Set { public Meta meta; public Mesh mesh; public float unit; public Mesh[] quads; public Texture2D[] layers; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct Vertex { public short x, y, z, corner; public Color32 light, alb; }

        static readonly Dictionary<StageTheme, Set> sets = new Dictionary<StageTheme, Set>();
        static Material mat;
        static RenderTexture rt;

        static readonly Dictionary<StageTheme, bool> has = new Dictionary<StageTheme, bool>();
        static string Dir(StageTheme t) => "Stages/" + StageArt.Key(t) + "/";
        public static bool Has(StageTheme t)  // a map with a set in Resources/Stages; the others keep their painted pictures
        {
            if (!has.TryGetValue(t, out var h)) has[t] = h = Resources.Load<TextAsset>(Dir(t) + "meta") != null;
            return h;
        }

        static Set Load(StageTheme t)
        {
            if (!sets.TryGetValue(t, out var s)) sets[t] = s = Has(t) ? Build(Dir(t)) : null;
            return s;
        }

        // A layer: a finished premultiplied picture. Cube sets: smooth and mipmapped (it shrinks a lot at wide zoom).
        // Pixel-art sets: no mipmaps, bilinear for the shader's crisp texels (they never shrink below a screen pixel).
        static Texture2D Png(string path, bool pixel)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, !pixel);
            tex.LoadImage(Resources.Load<TextAsset>(path).bytes);
            tex.filterMode = pixel ? FilterMode.Bilinear : FilterMode.Trilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply(!pixel, true);  // the pixels leave main memory
            return tex;
        }

        // mesh.bytes, gzip: "VOX2", face count, cube size (BU); per vertex int16 x3 (cubes), its baked light rgba8
        // (sqrt(light / 8)); per face its colour rgba8 (sRGB, glow in alpha). Four vertices per face, corners in uv order.
        static Set Build(string dir)
        {
            var s = new Set { meta = JsonUtility.FromJson<Meta>(Resources.Load<TextAsset>(dir + "meta").text) };
            byte[] b;
            using (var z = new GZipStream(new MemoryStream(Resources.Load<TextAsset>(dir + "mesh").bytes), CompressionMode.Decompress))
            using (var o = new MemoryStream()) { z.CopyTo(o); b = o.ToArray(); }
            if (b[0] != 'V' || b[1] != 'O' || b[2] != 'X' || b[3] != '2') throw new FormatException(dir + "mesh: not a VOX2 file");
            int nf = (int)BitConverter.ToUInt32(b, 4);
            float bu = BitConverter.ToSingle(b, 8);
            if (nf > 0) BuildMesh(s, b, nf, bu);  // a pixel-art set has none: it is all pictures
            var corner = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            // Layers: finished pictures on quads at their depth (corners BL, BR, TR, TL).
            int m = s.meta.layers.Length;
            s.quads = new Mesh[m];
            s.layers = new Texture2D[m];
            for (int i = 0; i < m; i++)
            {
                float[] k = s.meta.layers[i].corners;
                var qv = new Vector3[4];
                for (int j = 0; j < 4; j++) qv[j] = new Vector3(k[j * 3], k[j * 3 + 1], k[j * 3 + 2]);
                s.quads[i] = new Mesh { vertices = qv, uv = corner, colors32 = new Color32[4], triangles = new[] { 0, 1, 2, 0, 2, 3 } };
                s.layers[i] = Png(dir + s.meta.layers[i].file, s.meta.pixel);
            }
            return s;
        }

        static void BuildMesh(Set s, byte[] b, int nf, float bu)
        {
            int n = nf * 4;
            int pos = 12, lit = pos + n * 6, col = lit + n * 4;
            // 16 bytes a vertex (a fill-rate and bandwidth budget for integrated GPUs): the position in cubes as snorm16
            // with the face corner (0..3) in w, the light and the face's colour as rgba8.
            var vb = new Vertex[n];
            for (int i = 0; i < n; i++)
            {
                int f = col + (i >> 2) * 4;
                vb[i] = new Vertex
                {
                    x = BitConverter.ToInt16(b, pos + i * 6), y = BitConverter.ToInt16(b, pos + i * 6 + 2), z = BitConverter.ToInt16(b, pos + i * 6 + 4),
                    corner = (short)(i & 3),
                    light = new Color32(b[lit + i * 4], b[lit + i * 4 + 1], b[lit + i * 4 + 2], b[lit + i * 4 + 3]),
                    alb = new Color32(b[f], b[f + 1], b[f + 2], b[f + 3]),
                };
            }
            var tri = new int[nf * 6];
            for (int q = 0, k = 0; q < n; q += 4)
            {
                tri[k++] = q; tri[k++] = q + 1; tri[k++] = q + 2;
                tri[k++] = q; tri[k++] = q + 2; tri[k++] = q + 3;
            }
            const MeshUpdateFlags keep = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            s.mesh = new Mesh();
            s.mesh.SetVertexBufferParams(n, new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.SNorm16, 4),
                                         new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                                         new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8, 4));
            s.mesh.SetVertexBufferData(vb, 0, 0, n, 0, keep);
            s.mesh.SetIndexBufferParams(tri.Length, IndexFormat.UInt32);
            s.mesh.SetIndexBufferData(tri, 0, 0, tri.Length, keep);
            s.mesh.SetSubMesh(0, new SubMeshDescriptor(0, tri.Length) { vertexCount = n }, keep);  // its vertex range: some APIs draw none without it
            s.mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2.0f);  // snorm space; drawn unculled by DrawMeshNow anyway
            s.mesh.UploadMeshData(true);
            s.unit = bu * 32767.0f;
        }

        // OpenGL-style projection of Blender points (BU) into the 1280 x 720 frame, keeping the view depth in w. On the
        // fight plane (y = 0) it equals the 2D camera: world (100 x, -100 z) lands at (world - target) * zoom + offset.
        public static Matrix4x4 Projection(Rl.Camera2D cam, float dist, float eye)
        {
            float zoom = cam.zoom, k = 100.0f * zoom * dist, W = Rl.kScreenW, H = Rl.kScreenH;
            const float n = 1.0f, f = 4000.0f;
            var e = new Vector3(cam.target.x / 100.0f, -dist, -cam.target.y / 100.0f + eye);
            var m = Matrix4x4.zero;
            m.m00 = 2 * k / W; m.m01 = 2 * cam.offset.x / W - 1;
            m.m11 = 1 - 2 * cam.offset.y / H + 200.0f * eye * zoom / H; m.m12 = 2 * k / H;
            m.m21 = (f + n) / (f - n); m.m23 = -2 * f * n / (f - n);
            m.m31 = 1;
            return m * Matrix4x4.Translate(-e);
        }

        // Where a Blender point lands in the frame (for the tests and anything placed on the set).
        public static Vector2 FramePoint(Vector3 p, Rl.Camera2D cam, float dist, float eye)
        {
            Vector4 c = Projection(cam, dist, eye) * new Vector4(p.x, p.y, p.z, 1);
            return new Vector2((c.x / c.w + 1) * 0.5f * Rl.kScreenW, (1 - c.y / c.w) * 0.5f * Rl.kScreenH);
        }

        public static int VertexCount(StageTheme t) => Load(t)?.mesh?.GetSubMesh(0).vertexCount ?? 0;  // what it draws, not just holds
        public static int PictureCount(StageTheme t) => Load(t)?.layers.Length ?? 0;

        // The effects drawn the frame before light the cubes in 3D, as RenderWorld.LightArena lights the painted floors
        // (at "Haute" quality): pools in their colour, and a soft sheen on the floors in front of them, never a mirror image.
        const int kMaxLights = 16;
        static readonly Vector4[] lightP = new Vector4[kMaxLights], lightC = new Vector4[kMaxLights];
        static void SetLights(StageTheme theme, Rl.Camera2D cam)
        {
            int n = 0;
            if (Settings.Current.highQuality)
                foreach (var L in FxArt.LastLights())  // shortcut: the first 16 (they rarely pass 16), sort them if a fight does
                {
                    if (n == kMaxLights) break;
                    if (L.k < 0.02f) continue;
                    lightP[n] = new Vector4(L.at.x / 100.0f, 0.0f, -L.at.y / 100.0f, L.r / 100.0f);
                    lightC[n++] = new Vector4(L.c.r / 255.0f, L.c.g / 255.0f, L.c.b / 255.0f, L.k);
                }
            mat.SetVectorArray("_LightP", lightP);  // always 16 long: the first set fixes the array's size
            mat.SetVectorArray("_LightC", lightC);
            mat.SetFloat("_NL", n);
            mat.SetFloat("_Gain", StageArt.LightGain(theme));
        }

        // Instead of the backdrop's platforms: the whole set, after the sky, before the fight.
        public static void Draw(StageTheme theme, Rl.Camera2D cam)
        {
            var s = Load(theme);
            if (s == null) return;
            if (mat == null) mat = new Material(Resources.Load<Shader>("VoxelSet"));
            var prev = RenderTexture.active;
            int w = prev != null ? prev.width : Screen.width, h = prev != null ? prev.height : Screen.height;
            if (rt == null || rt.width != w || rt.height != h)
            {
                if (rt != null) rt.Release();
                // no MSAA: the fight's own FXAA or SSAA (Graphismes) smooths these edges with the rest, at no extra cost
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Bilinear };
            }
            var md = s.meta;
            ColorUtility.TryParseHtmlString(md.fog, out Color fog);
            mat.SetMatrix("_VP", GL.GetGPUProjectionMatrix(Projection(cam, md.dist, md.eye), true));
            mat.SetVector("_Fog", new Vector4(fog.r, fog.g, fog.b, 1));  // a vector: no gamma conversion
            mat.SetFloat("_Expo", md.expo); mat.SetFloat("_FogK", md.fogk); mat.SetFloat("_D0", md.d0); mat.SetFloat("_Edge", md.edge);
            mat.SetFloat("_Unit", s.unit);
            mat.SetFloat("_Sharp", md.pixel ? 1.0f : 0.0f);
            mat.SetVector("_Eye", new Vector4(cam.target.x / 100.0f, -md.dist, -cam.target.y / 100.0f + md.eye, 0));
            SetLights(theme, cam);
            GL.PushMatrix();
            RenderTexture.active = rt;
            GL.Clear(true, true, new Color(0, 0, 0, 0));
            if (s.mesh != null)
            {
                mat.SetPass(0);
                Graphics.DrawMeshNow(s.mesh, Matrix4x4.identity);
            }
            for (int i = s.quads.Length - 1; i >= 0; i--)  // far to near, over the cubes' depth
            {
                mat.mainTexture = s.layers[i];
                mat.SetPass(1);
                Graphics.DrawMeshNow(s.quads[i], Matrix4x4.identity);
            }
            RenderTexture.active = prev;
            GL.PopMatrix();
            Rl.Rebind();  // its bound material changed under it
            Rl.BeginBlendMode(Rl.Blend.Premul);  // the set is premultiplied: smooth cloud edges over the sky
            Rl.DrawTexturePro(rt, new UnityEngine.Rect(0, 0, w, h), new UnityEngine.Rect(0, 0, Rl.kScreenW, Rl.kScreenH), Rl.WHITE);
            Rl.BeginBlendMode(Rl.Blend.Frame);
        }
    }
}
