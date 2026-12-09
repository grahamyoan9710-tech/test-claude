using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ClashHorizon.Tests
{
    public class SetupTests
    {
        [Test]
        public void Setup_Works()
        {
            var sheets = Resources.Load<TextAsset>("Sprites/sheets");
            Assert.IsNotNull(sheets, "Sprites/sheets missing from Resources: run scripts/unity_sync_assets.sh");
            var repoFile = Path.Combine(Application.dataPath, "../../assets/sprites/sheets.txt");
            CollectionAssert.AreEqual(File.ReadAllBytes(repoFile), sheets.bytes);
        }

        static TextureImporter Importer(string sheet) =>
            (TextureImporter)AssetImporter.GetAtPath("Assets/Resources/Sprites/" + sheet + ".png");

        [Test]
        public void FighterSheets_ImportLikeRaylib()
        {
            var idle = Importer("h01_idle");
            Assert.IsFalse(idle.sRGBTexture);
            Assert.AreEqual(FilterMode.Trilinear, idle.filterMode);
            Assert.AreEqual(-0.6f, idle.mipMapBias);
            Assert.IsFalse(idle.isReadable);
            Assert.IsTrue(Importer("h01_uspecial").isReadable);
            var glow = Importer("h01_w1_dash_glow");
            Assert.IsFalse(glow.mipmapEnabled);
            Assert.AreEqual(FilterMode.Bilinear, glow.filterMode);
        }
    }
}
