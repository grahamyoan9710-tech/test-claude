using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace ClashHorizon.Editor
{
    // Fighter sheets import the way fighter_art.cpp loads them in raylib: raw bytes, box mips,
    // trilinear with a -0.6 bias; glow sheets bilinear without mips; pictures (pictureOf: arenas, portraits, icons)
    // clamped, no bias; pfx effects (fxOf) trilinear, no bias.
    public class SpriteImport : AssetPostprocessor
    {
        static readonly Regex kFighterSheet = new Regex(@"^[hp]\d\d_");  // h01_idle.png, p02_w0_jab_glow.png

        public override uint GetVersion() => 2;  // 2: the pfx effects and the fighters' pictures

        void OnPreprocessTexture()
        {
            var name = Path.GetFileName(assetPath);
            bool arena = name.StartsWith("arena_"), fx = name.StartsWith("fx_pfx_");
            if (!assetPath.StartsWith("Assets/Resources/Sprites/") || !(arena || fx || kFighterSheet.IsMatch(name))) return;
            var ti = (TextureImporter)assetImporter;
            bool glow = name.EndsWith("_glow.png");
            bool picture = arena || name.EndsWith("_portrait.png") || name.EndsWith("_still.png") || name.Contains("_icon_");
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;          // raylib passes the bytes through untouched
            ti.alphaIsTransparency = false;  // no colour bleeding into transparent texels
            ti.ignorePngGamma = true;        // stb_image ignores the gAMA chunk
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 16384;
            ti.wrapMode = picture ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.mipmapEnabled = !glow;
            ti.mipmapFilter = TextureImporterMipFilter.BoxFilter;
            ti.filterMode = glow ? FilterMode.Bilinear : FilterMode.Trilinear;
            ti.mipMapBias = glow || picture || fx ? 0.0f : -0.6f;
            ti.isReadable = !glow && name.Contains("uspecial");  // lastAirFrame reads these pixels
        }
    }
}
