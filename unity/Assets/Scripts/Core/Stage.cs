using System;
using System.Collections.Generic;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Core
{
    // Port of src/core/stage.hpp and stage.cpp.
    public struct Platform
    {
        public Rect rect;      // current position
        public Rect @base;     // rest position
        public bool solid;     // false = pass-through (land on top only)
        public bool ledges;    // corners can be grabbed
        public bool noDrops;   // random weapon drops never aim at it
        public Vec2 amplitude; // moving platforms: offset = amplitude * sin(phase)
        public int period;     // frames for a full cycle (0 = static)
        public Vec2 delta;     // displacement during the last frame

        public static readonly Platform Default = new Platform { solid = true };
    }

    public enum StageTheme : byte { Lunar, Frost, Crimson, Kurenai, Clouds, Volcano, Temple, Storm }

    public sealed class StageDef
    {
        public string name = "";
        public string series = "";
        public string blurb = "";
        public StageTheme theme = StageTheme.Lunar;
        public List<Platform> platforms = new List<Platform>();
        public Rect blast;   // leaving this rectangle = KO
        public List<Vec2> spawns = new List<Vec2>();
        public Vec2 respawn; // respawn platform position (feet)

        public StageDef Clone()
        {
            var c = (StageDef)MemberwiseClone();
            c.platforms = new List<Platform>(platforms);
            c.spawns = new List<Vec2>(spawns);
            return c;
        }
    }

    public static class Stage
    {
        static Platform Solid(float x0, float x1, float y, float h)
        {
            Platform p = Platform.Default;
            p.rect = p.@base = new Rect(x0, y, x1 - x0, h);
            p.solid = true;
            p.ledges = true;
            return p;
        }

        static Platform Thin(float x0, float x1, float y, float h = 12)
        {
            Platform p = Platform.Default;
            p.rect = p.@base = new Rect(x0, y, x1 - x0, h);
            p.solid = false;
            return p;
        }

        // A side cliff: a wall to bounce off and a top to land on, but no ledge to hang from (recoveries make for the
        // stage) and no weapon drops (CPUs do not fetch weapons up there).
        static Platform Cliff(float x0, float x1, float y, float h)
        {
            Platform p = Solid(x0, x1, y, h);
            p.noDrops = true;
            p.ledges = false;
            return p;
        }

        // Swings around its rest position: offset = amplitude * sin(2 pi frame / period).
        static Platform Moving(Platform p, Vec2 amplitude, int period)
        {
            p.amplitude = amplitude;
            p.period = period;
            return p;
        }

        static StageDef World(string name, string series, StageTheme theme) => new StageDef
        {
            name = name, series = series, theme = theme, blast = new Rect(-1150, -950, 2300, 1600), respawn = new Vec2(0, -360)
        };

        static StageDef AbimeLunaire()
        {
            var s = World("Abîme Lunaire", "Ombre", StageTheme.Lunar);
            s.blurb = "Un grand plateau suspendu sous une lune immense, deux corniches, et deux falaises où l'on rebondit.";
            // The main plateau stays first (the AI's home). The cliffs' inner walls (x ±805) face the plateau, a fall wide
            // apart: a low launch bounces off them, a high one flies over. The ledges are as thick as their stone slabs
            // (36): launched from below, a fighter bounces off them. tools/blender/maps/voxset.py builds the same layout.
            s.platforms = new List<Platform>
            {
                Solid(-520, 520, 0, 70), Thin(-400, -170, -170, 36), Thin(170, 400, -170, 36),
                Cliff(-1060, -805, -260, 440), Cliff(805, 1060, -260, 440),
            };
            s.spawns = new List<Vec2> { new Vec2(-300, 0), new Vec2(300, 0), new Vec2(-110, 0), new Vec2(110, 0) };
            s.respawn = new Vec2(0, -320);
            return s;
        }

        static StageDef CitadelleDeGivre()
        {
            var s = World("Citadelle de Givre", "Givre", StageTheme.Frost);
            s.blurb = "Les remparts enneigés d'une forteresse, sous l'aurore : trois corniches au-dessus du sol.";
            s.platforms = new List<Platform> { Solid(-313, 313, 0, 60), Thin(-300, -120, -150), Thin(120, 300, -150), Thin(-90, 90, -290) };
            s.blast = new Rect(-1100, -950, 2200, 1600);
            s.spawns = new List<Vec2> { new Vec2(-260, 0), new Vec2(260, 0), new Vec2(-210, -150), new Vec2(210, -150) };
            s.respawn = new Vec2(0, -420);
            return s;
        }

        static StageDef CanyonEcarlate()
        {
            var s = World("Canyon Écarlate", "Brasier", StageTheme.Crimson);
            s.blurb = "Deux corniches de grès rouge de part et d'autre d'un gouffre, sous les lanternes.";
            s.platforms = new List<Platform> { Solid(-470, -150, 0, 70), Solid(150, 470, 0, 70), Thin(-80, 80, -115) };
            s.spawns = new List<Vec2> { new Vec2(-330, 0), new Vec2(330, 0), new Vec2(-230, 0), new Vec2(230, 0) };
            s.blast = new Rect(-1200, -950, 2400, 1600);
            return s;
        }

        static StageDef ToitsKurenai()
        {
            var s = World("Toits Kurenai", "Foudre rouge", StageTheme.Kurenai);
            s.blurb = "Les toits d'une vieille ville sous la pluie : un long faîte, rien au-dessus.";
            s.platforms = new List<Platform> { Solid(-374, 374, 0, 60) };
            s.spawns = new List<Vec2> { new Vec2(-300, 0), new Vec2(300, 0), new Vec2(-120, 0), new Vec2(120, 0) };
            s.blast = new Rect(-1200, -950, 2400, 1600);
            return s;
        }

        // The old game's Kurenai roof (two beams), kept for the parity tests.
        static StageDef ToitsKurenaiOld()
        {
            var s = ToitsKurenai();
            s.blurb = "Les toits d'une vieille ville sous la pluie : un long faîte et deux poutres.";
            s.platforms = new List<Platform> { Solid(-374, 374, 0, 60), Thin(-370, -205, -175), Thin(205, 370, -175) };
            return s;
        }

        // The three new arenas (Dec 2026) have the Kurenai roof's floor and blast zone, each with its own platforms.
        static StageDef NewWorld(string name, string series, StageTheme theme, string blurb, params Platform[] above)
        {
            var s = World(name, series, theme);
            s.blurb = blurb;
            s.platforms = new List<Platform> { Solid(-374, 374, 0, 60) };
            s.platforms.AddRange(above);
            s.spawns = new List<Vec2> { new Vec2(-300, 0), new Vec2(300, 0), new Vec2(-120, 0), new Vec2(120, 0) };
            s.blast = new Rect(-1200, -950, 2400, 1600);
            return s;
        }

        // Three grates in a triangle.
        static StageDef ForgeDuVolcan()
        {
            var s = NewWorld("Forge du Volcan", "Brasier", StageTheme.Volcano,
                "Une ville de forges au cœur d'un volcan : un sol de basalte au-dessus de la lave, trois grilles en triangle.",
                Thin(-280, -110, -140), Thin(110, 280, -140), Thin(-85, 85, -270));
            s.respawn = new Vec2(0, -400);
            return s;
        }

        // One wide cornice over the middle, rising and sinking every 12 s.
        static StageDef TempleEngloutI() => NewWorld("Temple Englouti", "Abysses", StageTheme.Temple,
            "Les ruines d'un temple au fond de la mer, sous les rayons de la surface : une corniche qui monte et descend.",
            Moving(Thin(-130, 130, -185), new Vec2(0, 55), 720));

        // Two signal beams at different heights sliding along the roof, out of step (never past its ends).
        static StageDef TrainDeLOrage() => NewWorld("Train de l'Orage", "Tempête", StageTheme.Storm,
            "Le toit d'un train lancé dans l'orage, entre les éclairs : deux poutres de signaux qui glissent au-dessus.",
            Moving(Thin(-85, 85, -150), new Vec2(240, 0), 540), Moving(Thin(-80, 80, -285), new Vec2(-200, 0), 720));

        static StageDef MonastereDesNuees()
        {
            var s = World("Monastère des Nuées", "Lumière", StageTheme.Clouds);
            s.blurb = "Des îlots au-dessus d'une mer de nuages, une planche qui va et vient.";
            s.platforms = new List<Platform>
            {
                Solid(-300, 300, 0, 60), Solid(-640, -440, 70, 50), Solid(440, 640, 70, 50),
                Moving(Thin(-100, 100, -170), new Vec2(360, 0), 600)
            };
            s.blast = new Rect(-1300, -950, 2600, 1650);
            s.spawns = new List<Vec2> { new Vec2(-200, 0), new Vec2(200, 0), new Vec2(-540, 70), new Vec2(540, 70) };
            s.respawn = new Vec2(0, -340);
            return s;
        }

        // Shared and read-only by contract: a match must Clone() a StageDef before changing it. The old game's list
        // (Givre, Écarlate, Nuées, replaced in Dec 2026) stays for the tests that compare with its dumps (Match.oldGame).
        static readonly List<StageDef> all = Build(false), old = Build(true);

        static List<StageDef> Build(bool oldGame)
        {
            var v = oldGame ? new List<StageDef> { AbimeLunaire(), CitadelleDeGivre(), CanyonEcarlate(), ToitsKurenaiOld(), MonastereDesNuees() }
                            : new List<StageDef> { AbimeLunaire(), ForgeDuVolcan(), TempleEngloutI(), ToitsKurenai(), TrainDeLOrage() };
            foreach (var s in v)
            {
                // The sides and the top 20 % closer; the bottom stays.
                float bottom = s.blast.Bottom();
                s.blast.x *= 0.8f;
                s.blast.w *= 0.8f;
                s.blast.y *= 0.8f;
                s.blast.h = bottom - s.blast.y;
            }
            return v;
        }

        public static IReadOnlyList<StageDef> List() => Match.oldGame ? old : all;

        public static void UpdatePlatforms(List<Platform> plats, int frame)
        {
            for (int i = 0; i < plats.Count; i++)
            {
                Platform p = plats[i];
                if (p.period <= 0)
                {
                    p.delta = new Vec2(0, 0);
                    plats[i] = p;
                    continue;
                }
                float s = Sin((float)((float)(2.0f * kPi * (float)frame) / (float)p.period));  // (float): see MathUtil
                float nx = (float)(p.@base.x + (float)(p.amplitude.x * s));
                float ny = (float)(p.@base.y + (float)(p.amplitude.y * s));
                p.delta = new Vec2(nx - p.rect.x, ny - p.rect.y);
                p.rect.x = nx;
                p.rect.y = ny;
                plats[i] = p;
            }
        }
    }
}
