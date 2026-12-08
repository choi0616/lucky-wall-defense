using UnityEditor;

// Resources/Art 그림을 가져올 때 설정: 투명 가장자리 처리, 2의 거듭제곱으로 늘리지 않기.
// UI 그림(ui_)은 화면에 원래 크기 가까이 그려지므로 밉맵을 끈다.
public class ArtImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Contains("/Resources/Art/")) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Default;
        ti.alphaIsTransparency = true;
        ti.npotScale = TextureImporterNPOTScale.None;
        bool ui = assetPath.Contains("/ui_");
        ti.mipmapEnabled = !ui;
        ti.isReadable = false;
        ti.textureCompression = ui ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
    }
}
