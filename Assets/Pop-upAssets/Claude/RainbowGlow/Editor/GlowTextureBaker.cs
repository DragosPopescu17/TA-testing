using System.IO;
using UnityEditor;
using UnityEngine;

/// Tools > Tech Art > Glow Texture Baker
/// Bakes the three textures used by TechArt/RainbowGlow:
///   1. Rainbow ramp   - from a Unity Gradient, written so it loops seamlessly
///   2. Ray noise      - looping 1D value noise for light rays
///   3. Glow mask      - distance field grown outward from a card texture's alpha
/// Everything is saved as PNG next to the path you choose, with import settings applied.
public class GlowTextureBaker : EditorWindow
{
    // Ramp
    Gradient _ramp = DefaultRamp();
    int _rampWidth = 256;

    // Rays
    int _rayWidth = 256;
    int _rayCells = 24;
    int _raySeed = 7;
    [Range(0, 1)] float _rayContrast = 0.7f;

    // Mask
    Texture2D _cardTexture;
    int _padding = 64;
    float _glowRadius = 60f;
    [Range(0, 1)] float _alphaThreshold = 0.5f;

    [MenuItem("Tools/Tech Art/Glow Texture Baker")]
    static void Open() => GetWindow<GlowTextureBaker>("Glow Baker");

    // Colours picked by eye from the reference, ordered by angle (u = 0 is the card's LEFT side,
    // going bottom -> right -> top -> back to left). The first and last keys MUST match so it loops.
    static Gradient DefaultRamp()
    {
        var g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(Hex("B6FF4A"), 0.000f), // left: lime
                new GradientColorKey(Hex("FFE45A"), 0.125f), // bottom-left: yellow
                new GradientColorKey(Hex("5CE1FF"), 0.375f), // bottom-right: cyan
                new GradientColorKey(Hex("8A7CFF"), 0.500f), // right: violet
                new GradientColorKey(Hex("FF5CD6"), 0.625f), // top-right: magenta
                new GradientColorKey(Hex("6BFF5C"), 0.875f), // top-left: green
                new GradientColorKey(Hex("B6FF4A"), 1.000f), // = first key, closes the loop
            },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }

    static Color Hex(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }

    void OnGUI()
    {
        EditorGUILayout.LabelField("1. Rainbow Ramp", EditorStyles.boldLabel);
        _ramp = EditorGUILayout.GradientField("Gradient", _ramp);
        _rampWidth = EditorGUILayout.IntField("Width", _rampWidth);
        EditorGUILayout.HelpBox("Make the first and last colour keys identical, otherwise you'll see a seam on the left of the card.", MessageType.None);
        if (GUILayout.Button("Bake Ramp")) BakeRamp();

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("2. Ray Noise", EditorStyles.boldLabel);
        _rayWidth = EditorGUILayout.IntField("Width", _rayWidth);
        _rayCells = EditorGUILayout.IntSlider("Rays (cells)", _rayCells, 4, 64);
        _raySeed = EditorGUILayout.IntField("Seed", _raySeed);
        _rayContrast = EditorGUILayout.Slider("Contrast", _rayContrast, 0f, 1f);
        if (GUILayout.Button("Bake Ray Noise")) BakeRays();

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("3. Glow Mask (from card art)", EditorStyles.boldLabel);
        _cardTexture = (Texture2D)EditorGUILayout.ObjectField("Card Texture", _cardTexture, typeof(Texture2D), false);
        _padding = EditorGUILayout.IntField("Padding (px)", _padding);
        _glowRadius = EditorGUILayout.FloatField("Glow Radius (px)", _glowRadius);
        _alphaThreshold = EditorGUILayout.Slider("Alpha Threshold", _alphaThreshold, 0.01f, 0.99f);
        EditorGUILayout.HelpBox("Output is card size + 2 x padding. Scale the glow quad up by the same ratio so its edge lines up with the card.", MessageType.None);
        using (new EditorGUI.DisabledScope(_cardTexture == null))
            if (GUILayout.Button("Bake Glow Mask")) BakeMask();
    }

    // ---------- Ramp ----------
    void BakeRamp()
    {
        var path = EditorUtility.SaveFilePanelInProject("Save Ramp", "RainbowRamp", "png", "");
        if (string.IsNullOrEmpty(path)) return;

        var tex = new Texture2D(_rampWidth, 4, TextureFormat.RGBA32, false);
        for (int x = 0; x < _rampWidth; x++)
        {
            // sample at pixel centres over [0,1) so u=1 lands back on u=0
            var c = _ramp.Evaluate((x + 0.5f) / _rampWidth);
            for (int y = 0; y < 4; y++) tex.SetPixel(x, y, c);
        }
        Save(tex, path, srgb: true, wrap: TextureWrapMode.Repeat);
    }

    // ---------- Rays ----------
    void BakeRays()
    {
        var path = EditorUtility.SaveFilePanelInProject("Save Ray Noise", "RayNoise", "png", "");
        if (string.IsNullOrEmpty(path)) return;

        var rng = new System.Random(_raySeed);
        var cells = new float[_rayCells];
        for (int i = 0; i < _rayCells; i++) cells[i] = (float)rng.NextDouble();

        var tex = new Texture2D(_rayWidth, 4, TextureFormat.RGBA32, false);
        for (int x = 0; x < _rayWidth; x++)
        {
            float p = (x + 0.5f) / _rayWidth * _rayCells;
            int i0 = Mathf.FloorToInt(p) % _rayCells;
            int i1 = (i0 + 1) % _rayCells;                // wraps -> seamless
            float t = p - Mathf.Floor(p);
            t = t * t * (3f - 2f * t);                    // smoothstep between cells
            float v = Mathf.Lerp(cells[i0], cells[i1], t);
            v = Mathf.Lerp(0.5f, v, _rayContrast);        // 0.5 = neutral (rayMul 1 in the shader)
            var c = new Color(v, v, v, 1f);
            for (int y = 0; y < 4; y++) tex.SetPixel(x, y, c);
        }
        Save(tex, path, srgb: false, wrap: TextureWrapMode.Repeat);
    }

    // ---------- Glow mask (Euclidean distance transform, Felzenszwalb & Huttenlocher) ----------
    void BakeMask()
    {
        var path = EditorUtility.SaveFilePanelInProject("Save Glow Mask", _cardTexture.name + "_GlowMask", "png", "");
        if (string.IsNullOrEmpty(path)) return;

        Color32[] src = ReadPixelsAnyImportSettings(_cardTexture);
        int sw = _cardTexture.width, sh = _cardTexture.height;
        int w = sw + _padding * 2, h = sh + _padding * 2;
        byte threshold = (byte)(_alphaThreshold * 255f);

        const float INF = 1e20f;
        var grid = new float[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int sx = x - _padding, sy = y - _padding;
            bool inside = sx >= 0 && sy >= 0 && sx < sw && sy < sh && src[sy * sw + sx].a >= threshold;
            grid[y * w + x] = inside ? 0f : INF;
        }

        DistanceTransform2D(grid, w, h);

        var outPixels = new Color32[w * h];
        for (int i = 0; i < grid.Length; i++)
        {
            float d = Mathf.Sqrt(grid[i]);
            float m = Mathf.Clamp01(1f - d / _glowRadius);  // 1 at/inside edge -> 0 at radius
            byte b = (byte)(m * 255f);
            outPixels[i] = new Color32(b, b, b, 255);
        }

        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels32(outPixels);
        Save(tex, path, srgb: false, wrap: TextureWrapMode.Clamp);
    }

    static void DistanceTransform2D(float[] grid, int w, int h)
    {
        int n = Mathf.Max(w, h);
        var f = new float[n]; var d = new float[n]; var v = new int[n]; var z = new float[n + 1];

        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++) f[y] = grid[y * w + x];
            DistanceTransform1D(f, d, v, z, h);
            for (int y = 0; y < h; y++) grid[y * w + x] = d[y];
        }
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++) f[x] = grid[y * w + x];
            DistanceTransform1D(f, d, v, z, w);
            for (int x = 0; x < w; x++) grid[y * w + x] = d[x];
        }
    }

    static void DistanceTransform1D(float[] f, float[] d, int[] v, float[] z, int n)
    {
        const float INF = 1e20f;
        int k = 0;
        v[0] = 0; z[0] = -INF; z[1] = INF;
        for (int q = 1; q < n; q++)
        {
            float s = ((f[q] + q * q) - (f[v[k]] + v[k] * v[k])) / (2f * q - 2f * v[k]);
            while (s <= z[k])
            {
                k--;
                s = ((f[q] + q * q) - (f[v[k]] + v[k] * v[k])) / (2f * q - 2f * v[k]);
            }
            k++; v[k] = q; z[k] = s; z[k + 1] = INF;
        }
        k = 0;
        for (int q = 0; q < n; q++)
        {
            while (z[k + 1] < q) k++;
            float dq = q - v[k];
            d[q] = dq * dq + f[v[k]];
        }
    }

    // Reads a texture even if Read/Write is off or it's compressed, via a temporary RenderTexture
    static Color32[] ReadPixelsAnyImportSettings(Texture2D tex)
    {
        var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var prev = RenderTexture.active;
        Graphics.Blit(tex, rt);
        RenderTexture.active = rt;
        var readable = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
        readable.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
        readable.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        var px = readable.GetPixels32();
        DestroyImmediate(readable);
        return px;
    }

    static void Save(Texture2D tex, string assetPath, bool srgb, TextureWrapMode wrap)
    {
        tex.Apply();
        File.WriteAllBytes(assetPath, tex.EncodeToPNG());
        DestroyImmediate(tex);
        AssetDatabase.ImportAsset(assetPath);

        var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = srgb;
        importer.mipmapEnabled = false;
        importer.wrapMode = wrap;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed; // gradients band badly when compressed
        importer.alphaSource = TextureImporterAlphaSource.None;
        importer.SaveAndReimport();
        Debug.Log($"Baked {assetPath}");
    }
}
