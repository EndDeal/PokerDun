using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PokerDungeon.Editor
{
    // Keep every source silhouette, including its transparent border. The bats' existing
    // two-pixel wing highlights follow the animation without a second sprite or material.
    internal sealed class SiegeRegalia : AssetPostprocessor
    {
        private const string Root = "Assets/_Game/Resources/SiegeArt/";
        // Also invalidate v4's cached equipment for the sheets that now pass through.
        public override uint GetVersion() => 5;

        private void OnPostprocessTexture(Texture2D texture)
        {
            if (!assetPath.StartsWith(Root+"Units/",StringComparison.Ordinal) &&
                !assetPath.StartsWith(Root+"Idle/",StringComparison.Ordinal)) return;
            string key=Path.GetFileNameWithoutExtension(assetPath);
            if (key is not ("s2" or "s5")) return;
            if (texture.height!=64 || texture.width%64!=0) throw new InvalidDataException(assetPath);

            bool fire=key=="s5";
            var tip=fire ? new Color32(255,219,105,255) : new Color32(217,238,255,255);
            var rim=fire ? new Color32(255,123,56,255) : new Color32(145,181,244,255);
            var pixels=texture.GetPixels32();
            for (int i=0;i<pixels.Length;i++)
            {
                var p=pixels[i];
                if (p.a!=255) continue;
                // Only these palette entries belong exclusively to the moving wing.
                // In the flat pose, the top seam shares a colour with the ear and foot.
                int rgb=p.r<<16 | p.g<<8 | p.b;
                if (rgb==(fire ? 0x714340 : 0x65536B)) pixels[i]=tip;
                else if (rgb==(fire ? 0x974E47 : 0x7E6486)) pixels[i]=rim;
                else if (rgb==(fire ? 0x544040 : 0x5B5467) && i%64<23 && 63-i/texture.width is >=32 and <=35)
                    pixels[i]=rim;
            }
            texture.SetPixels32(pixels);
        }
    }
}
