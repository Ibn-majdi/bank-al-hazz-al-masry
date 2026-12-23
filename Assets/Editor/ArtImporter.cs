using System.IO;
using UnityEditor;
using UnityEngine;

namespace BankAlHazz.EditorTools
{
    /// <summary>Import settings for Assets/Resources/Art, so nobody sets them by hand.</summary>
    public class ArtImporter : AssetPostprocessor
    {
        /// <summary>Short sounds stay uncompressed: they start at once, and all of them together are under 2 MB.</summary>
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/Audio/")) return;
            var a = (AudioImporter)assetImporter;
            var s = a.defaultSampleSettings;
            if (assetPath.Contains("/music_"))
            {
                // Long pieces are packed and read from storage while they play.
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = .55f;
                a.defaultSampleSettings = s;
                return;
            }
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.PCM;
            s.preloadAudioData = true;
            a.defaultSampleSettings = s;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/Art/")) return;
            var t = (TextureImporter)assetImporter;
            string name = Path.GetFileNameWithoutExtension(assetPath);
            t.textureType = TextureImporterType.Sprite;
            t.spriteImportMode = SpriteImportMode.Single;
            t.spritePixelsPerUnit = 100;
            t.npotScale = TextureImporterNPOTScale.None;
            t.alphaIsTransparency = true;
            t.wrapMode = TextureWrapMode.Clamp;
            // Large pictures shown small (icons, tokens, cards on the board) shimmer without mipmaps.
            t.mipmapEnabled = !name.StartsWith("ui_");
            t.maxTextureSize = 2048;

            // Stretchable corners; keep in step with Tools/prepare_art.py.
            float b = name == "ui_pill" ? 56 : name == "ui_card" ? 32 : name == "ui_tile" ? 8 : name == "ui_shadow" ? 64 : 0;
            var s = new TextureImporterSettings();
            t.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect;
            s.spriteBorder = new Vector4(b, b, b, b);
            t.SetTextureSettings(s);

            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = 2048,
                format = name.StartsWith("ui_") ? TextureImporterFormat.RGBA32
                    : name.StartsWith("icon_") || name.StartsWith("dice_") ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6
            });
        }
    }
}
