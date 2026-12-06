using Chickxel.Core.Animation;
using Chickxel.Core.Model;
using Xunit;

namespace Chickxel.Core.Tests;

public class AnimClipTests
{
    /// <summary>프레임 4장(각 100ms) 그림, 태그 "walk" = 1~2. 장면 10fps라 장면 프레임 하나 = 그림 프레임 하나.</summary>
    private static (AnimScene Scene, AnimObject Object) Sample()
    {
        var o = new AnimObject { Name = "hero" };
        for (int i = 0; i < 4; i++)
        {
            o.Frames.Add(new PixelImage(2, 2));
            o.FrameDurations.Add(100);
        }
        o.Tags.Add(new AnimFrameTag("walk", 1, 2));
        var scene = new AnimScene { Fps = 10 };
        scene.Objects.Add(o);
        return (scene, o);
    }

    private static int[] Frames(AnimObject o, int count) => [.. Enumerable.Range(0, count).Select(f => o.FrameIndex(f, 10))];

    [Fact]
    public void Without_keys_all_frames_loop_on_scene_time()
    {
        var (scene, o) = Sample();
        Assert.Equal([0, 1, 2, 3, 0, 1], Frames(o, 6));
        Assert.Equal(4, scene.Length);
    }

    [Fact]
    public void A_key_restarts_its_clip_and_lasts_until_the_next_key()
    {
        var (scene, o) = Sample();
        var track = o.Tracks[AnimProperty.Clip] = new AnimTrack();
        track.Set(new AnimKey(0, 0, Clip: new AnimClip(AnimClipKind.Tag, "walk")));
        track.Set(new AnimKey(3, 0, Clip: new AnimClip(AnimClipKind.Frame, From: 3)));
        track.Set(new AnimKey(5, 0, Clip: new AnimClip(AnimClipKind.Range, From: 0, To: 3, Loop: AnimClipLoop.Once)));
        Assert.Equal([1, 2, 1, 3, 3, 0, 1, 2, 3, 3, 3], Frames(o, 11));
        // 마지막 키(프레임 5)가 고른 것을 한 번 다 틀 때(4프레임)까지
        Assert.Equal(9, scene.Length);
    }

    [Fact]
    public void Ping_pong_and_speed()
    {
        var (_, o) = Sample();
        o.Tracks[AnimProperty.Clip] = new AnimTrack();
        o.Tracks[AnimProperty.Clip].Set(new AnimKey(0, 0, Clip: new AnimClip(Loop: AnimClipLoop.PingPong, Speed: 2)));
        // 2배속: 장면 프레임마다 그림 프레임 두 장씩 — 0 1 2 3 2 1 0 … 의 짝수 자리
        Assert.Equal([0, 2, 2, 0, 2], Frames(o, 5));
        Assert.Equal(3, o.ClipFrames(new AnimClip(Loop: AnimClipLoop.PingPong, Speed: 2), 10));
    }

    [Fact]
    public void A_missing_tag_plays_all_frames()
    {
        var (_, o) = Sample();
        Assert.Equal([0, 1, 2, 3], o.Sequence(new AnimClip(AnimClipKind.Tag, "gone")));
    }

    [Fact]
    public void Clip_keys_and_tags_survive_save_and_load()
    {
        var (scene, o) = Sample();
        o.Tracks[AnimProperty.Clip] = new AnimTrack();
        var clip = new AnimClip(AnimClipKind.Tag, "walk", Loop: AnimClipLoop.PingPong, Speed: 1.5f);
        o.Tracks[AnimProperty.Clip].Set(new AnimKey(2, 0, Clip: clip));
        var loaded = AnimSceneFile.FromJson(AnimSceneFile.ToJson(scene)).Objects[0];
        Assert.Equal([new AnimFrameTag("walk", 1, 2)], loaded.Tags);
        Assert.Equal(clip, loaded.TrackOf(AnimProperty.Clip)!.At(2)!.Value.Clip);
    }

    [Fact]
    public void Without_keys_the_base_clip_plays_and_survives_the_file()
    {
        var (scene, o) = Sample();
        o.BaseClip = new AnimClip(AnimClipKind.Tag, "walk");
        Assert.Equal([1, 2, 1, 2], Frames(o, 4));
        Assert.Equal(2, scene.Length);
        var back = AnimSceneFile.FromJson(AnimSceneFile.ToJson(scene)).Objects[0];
        Assert.Equal(o.BaseClip, back.BaseClip);
        Assert.Equal(o.BaseClip, back.Clone().BaseClip);
    }

    [Fact]
    public void A_tagged_document_starts_on_its_first_tag()
    {
        var p = new SpriteProject(2, 2);
        p.AddFrame();
        p.AddFrame();
        var img = new PixelImage(2, 2);
        img[0, 0] = new Color32(255, 0, 0);
        for (int f = 0; f < 3; f++) p.SetCel(0, f, img);
        p.AddTag("idle", 1, 2);
        var o = AnimProjectImport.FromProject(p).First(x => x.Frames.Count > 1);
        Assert.Equal(new AnimClip(AnimClipKind.Tag, "idle"), o.BaseClip);
        Assert.Equal(1, o.FrameIndex(0, 10));
    }
}
