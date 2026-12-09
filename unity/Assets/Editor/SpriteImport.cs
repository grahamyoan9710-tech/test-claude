using System.IO;
using UnityEditor;
using UnityEngine;

namespace ClashHorizon.Editor
{
    // Fighter sheets import the way fighter_art.cpp loads them in raylib: raw bytes, box mips,
    // trilinear with a -0.6 bias; glow sheets bilinear without mips; pictures (pictureOf: arenas, portraits, icons)
    // clamped, no bias; effects (fxOf) trilinear, no bias. Every sprite imports raw: a sheet shrunk or rescaled on
    // import breaks DrawTexturePro's pixel rects (the brush wipe and the VICTOIRE swoosh showed the wrong frames).
    public class SpriteImport : AssetPostprocessor
    {
        public override uint GetVersion() => 4;  // 3: every sprite (menus, ui, all effects); 4: no mips on stretched ribbons

        void OnPreprocessTexture()
        {
            var name = Path.GetFileName(assetPath);
            if (!assetPath.StartsWith("Assets/Resources/Sprites/")) return;
            bool fx = name.StartsWith("fx_");
            var ti = (TextureImporter)assetImporter;
            bool glow = name.EndsWith("_glow.png");
            bool picture = name.StartsWith("arena_") || name.StartsWith("ui_") || name.StartsWith("menu_") || name.StartsWith("sys_") || name.EndsWith("_portrait.png") || name.EndsWith("_still.png") || name.Contains("_icon_");
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;          // raylib passes the bytes through untouched
            ti.alphaIsTransparency = false;  // no colour bleeding into transparent texels
            ti.ignorePngGamma = true;        // stb_image ignores the gAMA chunk
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 16384;
            ti.wrapMode = picture ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.mipmapEnabled = !glow && !name.Contains("_ribbon");  // the trail squeezes its ribbon along u: mips would blur the streaks
            ti.mipmapFilter = TextureImporterMipFilter.BoxFilter;
            ti.filterMode = glow ? FilterMode.Bilinear : FilterMode.Trilinear;
            ti.mipMapBias = glow || picture || fx ? 0.0f : -0.6f;
            ti.isReadable = !glow && name.Contains("uspecial");  // lastAirFrame reads these pixels
        }
    }
}
