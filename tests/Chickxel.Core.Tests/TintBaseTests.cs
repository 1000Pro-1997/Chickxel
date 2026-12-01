using System.Drawing;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Xunit;

namespace Chickxel.Core.Tests;

public class TintBaseTests
{
    [Fact]
    public void Brightest_pixel_becomes_white_and_others_keep_their_relative_brightness()
    {
        var img = new PixelImage(4, 1);
        img.Set(0, 0, new Color32(200, 200, 200));
        img.Set(1, 0, new Color32(100, 100, 100, 128));
        img.Set(2, 0, new Color32(0, 0, 255)); // 파랑은 같은 값의 초록보다 훨씬 어둡다
        TintBase.Apply(img);

        Assert.Equal(new Color32(255, 255, 255), img.Get(0, 0));
        var half = img.Get(1, 0);
        Assert.Equal(half.R, half.G);
        Assert.Equal(half.G, half.B);
        Assert.Equal(128, half.A);
        // 선형광 비율이 그대로: 밝기(100)/밝기(200)를 다시 sRGB로
        float ratio = TintBase.Luminance(new Color32(100, 100, 100)) / TintBase.Luminance(new Color32(200, 200, 200));
        Assert.InRange(TintBase.Luminance(new Color32(half.R, half.G, half.B)), ratio - 0.01f, ratio + 0.01f);
        Assert.True(img.Get(2, 0).R < half.R);
        Assert.Equal(0, img.Get(3, 0).A);
    }

    [Fact]
    public void Areas_in_one_group_share_the_brightest_pixel_and_overlaps_change_once()
    {
        var a = new PixelImage(2, 1);
        a.Set(0, 0, new Color32(255, 255, 255));
        var b = new PixelImage(2, 1);
        b.Set(0, 0, new Color32(128, 128, 128));
        TintBase.Apply([(a, a.Bounds), (b, b.Bounds), (b, new Rectangle(0, 0, 1, 1))]);
        // b의 회색은 a의 흰색 기준이라 그대로(두 번 늘리지 않음)
        Assert.Equal(new Color32(128, 128, 128), b.Get(0, 0));
    }

    [Fact]
    public void All_black_group_becomes_white()
    {
        var img = new PixelImage(1, 1);
        img.Set(0, 0, new Color32(0, 0, 0));
        TintBase.Apply(img);
        Assert.Equal(new Color32(255, 255, 255), img.Get(0, 0));
    }

    [Fact]
    public void Export_setting_turns_the_frame_sheet_into_white_shading_without_touching_the_project()
    {
        var frame = new PixelImage(2, 1);
        frame.Set(0, 0, new Color32(180, 60, 60));
        frame.Set(1, 0, new Color32(90, 30, 30));
        var p = SpriteProject.FromImage(frame);
        p.Export.TintBase = true;
        var sheet = Assert.Single(ProjectExport.BuildFrameSheets(p, "t")).Sheet;
        var cell = sheet.Entries.Single().Rect;
        Assert.Equal(new Color32(255, 255, 255), sheet.Image.Get(cell.X, cell.Y));
        var dark = sheet.Image.Get(cell.X + 1, cell.Y);
        Assert.True(dark.R == dark.G && dark.G == dark.B && dark.R < 255);
        Assert.Equal(new Color32(180, 60, 60), p.GetCel(0, 0)!.Get(0, 0));
    }

    [Fact]
    public void Layer_atlas_makes_the_brightest_pixel_of_every_skin_white()
    {
        var p = new SpriteProject(2, 1);
        var part = p.AddPart(p.AddEmptyParent("char"), "Hair", 2, 1, new System.Drawing.Point(0, 0));
        void Paint(Color32 a, Color32 b)
        {
            var cel = p.BeginCelStroke(p.IndexOf(part), 0);
            cel.Set(0, 0, a);
            cel.Set(1, 0, b);
            Assert.True(p.CommitCelStroke("paint"));
        }
        Paint(new Color32(250, 240, 200), new Color32(120, 110, 90));
        var dark = p.AddSkin(part, "dark");
        Paint(new Color32(90, 60, 40), new Color32(45, 30, 20));
        p.Export.ExportParts = true;
        p.Export.Common.Skins = SkinSource.Selected;
        p.Export.TintBase = true;
        var sheet = Assert.Single(ProjectExport.BuildPartsSheets(p, "t")).Sheet;
        foreach (var skin in part.Skins)
        {
            // 첫 스킨(기본) 칸은 스킨 없이 적힌다
            var cell = sheet.Entries.Single(e => e.Part == part && (e.Skin ?? part.BaseSkin) == skin).Rect;
            var bright = sheet.Image.Get(cell.X, cell.Y);
            Assert.Equal(new Color32(255, 255, 255), bright);
            var shade = sheet.Image.Get(cell.X + 1, cell.Y);
            Assert.True(shade.R == shade.G && shade.G == shade.B && shade.R < 255);
        }
        Assert.Contains(dark, part.Skins);
    }
}
