using UnityEditor;
using UnityEngine;

namespace Rts.Client.Editor
{
    /// <summary>Import settings from file names, so new textures work without clicking through the inspector.</summary>
    internal sealed class TextureRules : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Game/Art/")) { return; }
            var importer = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.maxTextureSize = 4096;
            if (name.EndsWith("_Normal")) { importer.textureType = TextureImporterType.NormalMap; }
            else if (name.EndsWith("_Mask")) { importer.sRGBTexture = false; }
            // Mostly black, and the windows of a station stay sharp at this size
            else if (name.EndsWith("_Emission")) { importer.maxTextureSize = 2048; }
            else if (name == "StarMap")
            {
                importer.sRGBTexture = false;
                importer.mipmapEnabled = false;
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
            }
        }
    }
}
