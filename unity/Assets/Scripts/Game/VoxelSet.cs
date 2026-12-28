using System;
using System.Collections.Generic;
using ClashHorizon.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ClashHorizon.Game
{
    // A map built in small textured blocks (tools/blender/maps, Resources/Stages/<key>): drawn in 3D behind the fight
    // into a 960 x 540 point-sampled target (one art pixel = 2 px at 1080p), then outlined. The camera is level with its
    // lens shifted down, so the fight plane (depth 0) lands exactly where the 2D fight camera puts the world: the floors
    // under the fighters' feet, the walls they bounce off. Blender units: x right, y depth, z up; 1 BU = 100 world units.
    public static class VoxelSet
    {
        [Serializable] class Layer { public string file; public float[] corners; }
        [Serializable] class Meta { public float dist, eye, expo, step, oline, fogk, d0; public string fog; public Layer[] layers; }
        sealed class Set { public Meta meta; public Mesh mesh; public Texture2D atlas; public Mesh[] quads; public Texture2D[] layers; }

        public const int kW = 960, kH = 540;
        static readonly Dictionary<StageTheme, Set> sets = new Dictionary<StageTheme, Set>();
        static Material mat;
        static RenderTexture rt, outline;

        static string Key(StageTheme t) => t == StageTheme.Lunar ? "lunaire" : null;
        public static bool Has(StageTheme t) => Key(t) != null;

        static Set Load(StageTheme t)
        {
            if (!sets.TryGetValue(t, out var s)) sets[t] = s = Has(t) ? Build("Stages/" + Key(t) + "/") : null;
            return s;
        }

        static Texture2D Png(string path)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(Resources.Load<TextAsset>(path).bytes);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        // mesh.bytes: "VOX1", vertex count, block size (BU); then per vertex int16 x3 (blocks), uint16 x2 (atlas texels x 64
        // from its top left), the baked light rgba8. Four vertices per quad.
        static Set Build(string dir)
        {
            var s = new Set { meta = JsonUtility.FromJson<Meta>(Resources.Load<TextAsset>(dir + "meta").text), atlas = Png(dir + "atlas") };
            byte[] b = Resources.Load<TextAsset>(dir + "mesh").bytes;
            if (b[0] != 'V' || b[1] != 'O' || b[2] != 'X' || b[3] != '1') throw new FormatException(dir + "mesh: not a VOX1 file");
            int n = (int)BitConverter.ToUInt32(b, 4);
            float bu = BitConverter.ToSingle(b, 8);
            int pos = 12, uv = pos + n * 6, col = uv + n * 4;
            var v = new Vector3[n];
            var t = new Vector2[n];
            var c = new Color32[n];
            float aw = s.atlas.width * 64.0f, ah = s.atlas.height * 64.0f;
            for (int i = 0; i < n; i++)
            {
                v[i] = new Vector3(BitConverter.ToInt16(b, pos + i * 6), BitConverter.ToInt16(b, pos + i * 6 + 2), BitConverter.ToInt16(b, pos + i * 6 + 4)) * bu;
                t[i] = new Vector2(BitConverter.ToUInt16(b, uv + i * 4) / aw, 1.0f - BitConverter.ToUInt16(b, uv + i * 4 + 2) / ah);
                c[i] = new Color32(b[col + i * 4], b[col + i * 4 + 1], b[col + i * 4 + 2], b[col + i * 4 + 3]);
            }
            var tri = new int[n / 4 * 6];
            for (int q = 0, k = 0; q < n; q += 4)
            {
                tri[k++] = q; tri[k++] = q + 1; tri[k++] = q + 2;
                tri[k++] = q; tri[k++] = q + 2; tri[k++] = q + 3;
            }
            s.mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            s.mesh.SetVertices(v);
            s.mesh.SetUVs(0, t);
            s.mesh.SetColors(c);
            s.mesh.SetTriangles(tri, 0);
            s.mesh.UploadMeshData(true);
            // Cloud layers: finished pictures on quads at their depth (corners BL, BR, TR, TL).
            int m = s.meta.layers.Length;
            s.quads = new Mesh[m];
            s.layers = new Texture2D[m];
            for (int i = 0; i < m; i++)
            {
                float[] k = s.meta.layers[i].corners;
                var qv = new Vector3[4];
                for (int j = 0; j < 4; j++) qv[j] = new Vector3(k[j * 3], k[j * 3 + 1], k[j * 3 + 2]);
                s.quads[i] = new Mesh { vertices = qv, uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) },
                                        colors32 = new Color32[4], triangles = new[] { 0, 1, 2, 0, 2, 3 } };
                s.layers[i] = Png(dir + s.meta.layers[i].file);
            }
            return s;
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

        public static int VertexCount(StageTheme t) => Load(t)?.mesh.vertexCount ?? 0;

        // Instead of the backdrop's platforms: the whole set, after the sky, before the fight.
        public static void Draw(StageTheme theme, Rl.Camera2D cam)
        {
            var s = Load(theme);
            if (s == null) return;
            if (mat == null) mat = new Material(Resources.Load<Shader>("VoxelSet"));
            if (rt == null)
            {
                rt = new RenderTexture(kW, kH, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Point };
                outline = new RenderTexture(kW, kH, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Point };
            }
            var md = s.meta;
            ColorUtility.TryParseHtmlString(md.fog, out Color fog);
            mat.SetMatrix("_VP", GL.GetGPUProjectionMatrix(Projection(cam, md.dist, md.eye), true));
            mat.SetVector("_Fog", new Vector4(fog.r, fog.g, fog.b, 1));  // a vector: no gamma conversion
            mat.SetFloat("_Expo", md.expo); mat.SetFloat("_Step", md.step); mat.SetFloat("_FogK", md.fogk);
            mat.SetFloat("_D0", md.d0); mat.SetFloat("_OLine", md.oline);
            var prev = RenderTexture.active;
            GL.PushMatrix();
            RenderTexture.active = rt;
            GL.Clear(true, true, new Color(0, 0, 0, 0));
            mat.SetFloat("_Layer", 0);
            mat.mainTexture = s.atlas;
            mat.SetPass(0);
            Graphics.DrawMeshNow(s.mesh, Matrix4x4.identity);
            mat.SetFloat("_Layer", 1);
            for (int i = 0; i < s.quads.Length; i++)
            {
                mat.mainTexture = s.layers[i];
                mat.SetPass(0);
                Graphics.DrawMeshNow(s.quads[i], Matrix4x4.identity);
            }
            Graphics.Blit(rt, outline, mat, 1);
            RenderTexture.active = prev;
            GL.PopMatrix();
            Rl.Rebind();  // its bound material changed under it
            Rl.DrawTexturePro(outline, new UnityEngine.Rect(0, 0, kW, kH), new UnityEngine.Rect(0, 0, Rl.kScreenW, Rl.kScreenH), Rl.WHITE);
        }
    }
}
