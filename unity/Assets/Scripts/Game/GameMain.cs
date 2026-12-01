using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace ClashHorizon.Game
{
    // The game's only MonoBehaviour (app.cpp and main.cpp): the frame loop, the screens, --shot.
    // shortcut: only --screen anim so far; the other screens and options come with their phases.
    public class GameMain : MonoBehaviour
    {
        int quitAfter = -1, frames, tab;
        string screen = "";
        float time;
        readonly List<(int frame, string path)> shots = new List<(int frame, string path)>();
        RenderTexture rt;  // the frame, in raylib's raw bytes (Linear: no sRGB conversion on write)

        static int Int(string s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;  // atoi

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 1; i < args.Length; ++i)
            {
                string a = args[i];
                if (a == "--screen" && i + 1 < args.Length) screen = args[++i];
                else if (a == "--tab" && i + 1 < args.Length) tab = Int(args[++i]);
                else if (a == "--quit-after" && i + 1 < args.Length) quitAfter = Int(args[++i]);
                else if (a == "--shot" && i + 2 < args.Length) { shots.Add((Int(args[i + 1]), args[i + 2])); i += 2; }
            }
            rt = new RenderTexture(Rl.kScreenW, Rl.kScreenH, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        }

        void Update()
        {
            ++frames;  // like frames_ in app.cpp: quit at the end of frame quitAfter
            time += 1.0f / 60.0f;
            Rl.BeginTextureMode(rt);
            Rl.ClearBackground(Rl.BLACK);
            Rl.BeginBlendMode(Rl.Blend.Frame);
            if (screen == "anim") ScreenPoses.DrawAnimSheet(Math.Max(0, tab), time);
            Rl.EndTextureMode();
            foreach (var (frame, path) in shots)
                if (frame == frames) SaveFrame(path);
            if (quitAfter > 0 && frames >= quitAfter) Application.Quit();
        }

        void OnGUI() => Rl.Show(rt);

        void SaveFrame(string path)
        {
            var keep = RenderTexture.active;
            RenderTexture.active = rt;
            var img = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false, true);
            img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = keep;
            File.WriteAllBytes(path, img.EncodeToPNG());
            Destroy(img);
        }
    }
}
