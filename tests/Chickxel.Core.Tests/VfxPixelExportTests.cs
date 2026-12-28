using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Tests;

/// <summary>VFX 픽셀 버전(<see cref="VfxPixelExport"/>): 구운 프레임 → Unity 나눈 시트·클립·Controller·프리팹, Godot SpriteFrames·씬. 프레임 수·피벗(효과 원점)·되풀이.</summary>
public class VfxPixelExportTests
{
    /// <summary>10×6 프레임 5장, 원점 (3, 4) — 가운데가 아니라 피벗이 정말 원점을 따르는지 보임.</summary>
    private static VfxBakeResult Baked(bool loop)
    {
        var frames = Enumerable.Range(0, 5).Select(i =>
        {
            var img = new PixelImage(10, 6);
            img[i, 1] = new Color32(255, 0, 0);
            return img;
        }).ToList();
        return new VfxBakeResult { Frames = frames, FrameWidth = 10, FrameHeight = 6, Fps = 10, OriginX = 3, OriginY = 4, Loop = loop };
    }

    private static VfxEffect Fx(bool loop) => new() { Name = "Spark", Loop = loop, Duration = 0.5, PixelsPerUnit = 32 };

    [Fact]
    public void Unity_WritesSlicedSheetClipControllerAndPrefab_WithOriginPivot()
    {
        using var dir = new TempDir();
        var fx = Fx(loop: false);
        var paths = VfxPixelExport.Write(fx, Baked(loop: false), ExportEngine.Unity, dir.Path, "spark");
        string[] expected = [dir.File("spark_pixelart.png"), dir.File("spark_pixelart.prefab"), dir.File("spark_pixelart_play.anim"), dir.File("spark_pixelart.controller")];
        Assert.Equal(expected, paths);
        Assert.Equal(expected, VfxPixelExport.OutputPaths(fx, ExportEngine.Unity, dir.Path, "spark"));
        Assert.All(expected, p => Assert.True(File.Exists(p) && File.Exists(p + ".meta"), p));

        var meta = UnityMeta.TryRead(dir.File("spark_pixelart.png.meta"))!;
        Assert.Equal(SpriteMode.Multiple, meta.SpriteMode);
        Assert.Equal(32, meta.PixelsPerUnit);
        Assert.Equal(5, meta.Sprites.Count);
        Assert.All(meta.Sprites, s =>
        {
            Assert.Equal((10, 6), (s.UnityRect.Width, s.UnityRect.Height));
            Assert.Equal(0.3f, s.Pivot.X, 1e-4f);
            Assert.Equal(1 - 4 / 6f, s.Pivot.Y, 1e-4f);
        });

        var clip = File.ReadAllText(dir.File("spark_pixelart_play.anim"));
        Assert.Contains("m_LoopTime: 0", clip);
        Assert.Contains("m_Sprite", File.ReadAllText(dir.File("spark_pixelart.prefab")));
        Assert.Contains("Animator", File.ReadAllText(dir.File("spark_pixelart.prefab")));
    }

    [Fact]
    public void Godot_WritesSheetSpriteFramesAndScene_WithOriginOffset()
    {
        using var dir = new TempDir();
        File.WriteAllText(dir.File("project.godot"), "config_version=5\n");
        var fx = Fx(loop: true);
        var paths = VfxPixelExport.Write(fx, Baked(loop: true), ExportEngine.Godot, dir.Path, "spark");
        string[] expected = [dir.File("spark_pixelart.png"), dir.File("spark_pixelart.tres"), dir.File("spark_pixelart.tscn")];
        Assert.Equal(expected, paths);
        Assert.Equal(expected, VfxPixelExport.OutputPaths(fx, ExportEngine.Godot, dir.Path, "spark"));
        Assert.False(File.Exists(dir.File("spark_pixelart.png.meta")));

        var tres = File.ReadAllText(dir.File("spark_pixelart.tres"));
        Assert.Equal(5, tres.Split("type=\"AtlasTexture\"").Length - 1);
        Assert.Contains("path=\"res://spark_pixelart.png\"", tres);
        Assert.Contains("\"loop\": true", tres);
        Assert.Contains("\"name\": &\"play\"", tres);
        Assert.Contains("\"speed\": 10", tres);

        var tscn = File.ReadAllText(dir.File("spark_pixelart.tscn"));
        Assert.Contains("type=\"AnimatedSprite2D\"", tscn);
        Assert.Contains("autoplay = \"play\"", tscn);
        Assert.Contains("offset = Vector2(-3, -4)", tscn);
        // 프레임마다 한 점씩 — 시트에 다섯 칸이 다 들어감
        Assert.Equal(5, PngIO.Load(dir.File("spark_pixelart.png")).Pixels.Count(c => c.A != 0));
    }

    [Theory]
    [InlineData(ExportEngine.Unity)]
    [InlineData(ExportEngine.Godot)]
    public void PixelFiles_DoNotCollideWithParticleTextureFiles(ExportEngine engine)
    {
        // 기본 그림 "pixel"은 파티클 내보내기에서 {이름}_pixel.png가 됨 — 픽셀 버전이 그 이름을 덮어쓰면 안 됨
        using var dir = new TempDir();
        var fx = new VfxEffect { Name = "Boom", Emitters = [new VfxEmitter { Name = "E", Texture = VfxBuiltinTextures.Prefix + "pixel" }] };
        var particles = engine == ExportEngine.Unity ? VfxUnityExport.OutputPaths(fx, dir.Path, "Boom") : VfxGodotExport.OutputPaths(fx, dir.Path, "Boom");
        Assert.Contains(dir.File("Boom_pixel.png"), particles);
        VfxPixelExport.ThrowIfClash(VfxPixelExport.OutputPaths(fx, engine, dir.Path, "Boom"), particles);
    }
}
