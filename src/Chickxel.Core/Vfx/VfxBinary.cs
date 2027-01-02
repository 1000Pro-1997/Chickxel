using System.Runtime.InteropServices;
using System.Text;
using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

/// <summary>
/// VFX의 이진 꼴 — 엔진 안 런타임(ChickxelVfxRuntime)에 효과를 넘길 때 쓴다(JSON 파서가 없는 엔진에서도 읽게, 값은 double 그대로).
/// 모든 항목을 차례대로 적고(<see cref="SchemaVersion"/>), 그림은 시트 픽셀을 ARGB 그대로. 읽을 때 길이는 상한으로 막는다(깨진 파일로 큰 할당을 하지 않게).
/// 이 파일은 Chickxel.Core와 ChickxelVfxRuntime이 함께 컴파일한다 — 모델에 항목을 더하면 여기에도 더한다(VfxBinaryTests가 빠진 항목을 잡음).
/// </summary>
public static class VfxBinary
{
    public const int SchemaVersion = 1;
    private const uint Magic = 0x46565843; // "CXVF"
    private const int MaxItems = 4096;
    private const int MaxTextureSide = 4096;

    public static byte[] Write(VfxEffect effect)
    {
        if (effect is null) throw new ArgumentNullException(nameof(effect));
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            w.Write(Magic);
            w.Write(SchemaVersion);
            w.Write(effect.Name);
            w.Write(effect.Duration);
            w.Write(effect.Loop);
            w.Write(effect.PixelsPerUnit);
            w.Write((int)effect.PreviewMotion);
            w.Write(effect.PreviewSpeed);
            w.Write((int)effect.PreviewProp);
            w.Write(effect.Textures.Count);
            foreach (var t in effect.Textures) WriteTexture(w, t);
            w.Write(effect.Emitters.Count);
            foreach (var e in effect.Emitters) WriteEmitter(w, e);
        }
        return stream.ToArray();
    }

    public static VfxEffect Read(byte[] bytes)
    {
        if (bytes is null) throw new ArgumentNullException(nameof(bytes));
        using var stream = new MemoryStream(bytes, writable: false);
        using var r = new BinaryReader(stream, Encoding.UTF8);
        if (r.ReadUInt32() != Magic) throw new InvalidDataException("This is not a Chickxel VFX binary file.");
        int version = r.ReadInt32();
        if (version != SchemaVersion) throw new InvalidDataException($"Chickxel VFX binary version {version} can't be read (this runtime reads version {SchemaVersion}). Export again from Chickxel.");
        var fx = new VfxEffect
        {
            Name = r.ReadString(),
            Duration = r.ReadDouble(),
            Loop = r.ReadBoolean(),
            PixelsPerUnit = r.ReadInt32(),
            PreviewMotion = (VfxMotion)r.ReadInt32(),
            PreviewSpeed = r.ReadDouble(),
            PreviewProp = (VfxPreviewProp)r.ReadInt32(),
        };
        int textures = Count(r);
        for (int i = 0; i < textures; i++) fx.Textures.Add(ReadTexture(r));
        int emitters = Count(r);
        for (int i = 0; i < emitters; i++) fx.Emitters.Add(ReadEmitter(r));
        return fx;
    }

    private static int Count(BinaryReader r)
    {
        int n = r.ReadInt32();
        if (n < 0 || n > MaxItems) throw new InvalidDataException("The Chickxel VFX binary file is damaged (bad list length).");
        return n;
    }

    private static void WriteTexture(BinaryWriter w, VfxTexture t)
    {
        w.Write(t.Id);
        w.Write(t.Name);
        w.Write(t.FrameWidth);
        w.Write(t.FrameHeight);
        w.Write(t.Columns);
        w.Write(t.Rows);
        w.Write(t.FrameCount);
        w.Write(t.PivotX);
        w.Write(t.PivotY);
        w.Write(t.Sheet.Width);
        w.Write(t.Sheet.Height);
        w.Write(MemoryMarshal.AsBytes(t.Sheet.Pixels.AsSpan(0, t.Sheet.Width * t.Sheet.Height)));
    }

    private static VfxTexture ReadTexture(BinaryReader r)
    {
        var t = new VfxTexture
        {
            Id = r.ReadString(),
            Name = r.ReadString(),
            FrameWidth = r.ReadInt32(),
            FrameHeight = r.ReadInt32(),
            Columns = r.ReadInt32(),
            Rows = r.ReadInt32(),
            FrameCount = r.ReadInt32(),
            PivotX = r.ReadDouble(),
            PivotY = r.ReadDouble(),
        };
        int w = r.ReadInt32(), h = r.ReadInt32();
        if (w < 1 || h < 1 || w > MaxTextureSide || h > MaxTextureSide) throw new InvalidDataException("The Chickxel VFX binary file is damaged (bad picture size).");
        var sheet = new PixelImage(w, h);
        var bytes = MemoryMarshal.AsBytes(sheet.Pixels.AsSpan(0, w * h));
        int read = 0;
        while (read < bytes.Length)
        {
            int n = r.Read(bytes.Slice(read));
            if (n <= 0) throw new EndOfStreamException();
            read += n;
        }
        t.Sheet = sheet;
        return t;
    }

    private static void WriteEmitter(BinaryWriter w, VfxEmitter e)
    {
        w.Write(e.Name);
        w.Write(e.Enabled);
        w.Write((int)e.Kind);
        w.Write(e.Delay);
        w.Write(e.Rate);
        w.Write(e.Bursts.Count);
        foreach (var b in e.Bursts)
        {
            w.Write(b.Time);
            w.Write(b.Count);
        }
        w.Write(e.RateOverDistance);
        w.Write(e.MaxParticles);
        WriteRange(w, e.Lifetime);
        w.Write(e.WorldSpace);
        var s = e.Shape;
        w.Write((int)s.Kind);
        w.Write(s.Radius);
        w.Write(s.Thickness);
        w.Write(s.Arc);
        w.Write(s.Width);
        w.Write(s.Height);
        w.Write(s.OffsetX);
        w.Write(s.OffsetY);
        w.Write(s.Angle);
        w.Write(e.Direction);
        w.Write(e.Spread);
        WriteRange(w, e.Speed);
        WriteRange(w, e.RadialSpeed);
        w.Write(e.GravityX);
        w.Write(e.GravityY);
        WriteRange(w, e.RadialAccel);
        WriteRange(w, e.TangentialAccel);
        w.Write(e.Drag);
        w.Write(e.NoiseStrength);
        w.Write(e.NoiseFrequency);
        WriteRange(w, e.StartRotation);
        WriteRange(w, e.AngularVelocity);
        w.Write(e.AlignToVelocity);
        WriteRange(w, e.StartSize);
        WriteCurve(w, e.SizeOverLife);
        WriteGradient(w, e.StartColor);
        WriteGradient(w, e.ColorOverLife);
        w.Write(e.Texture);
        w.Write((int)e.FrameMode);
        w.Write(e.FrameRate);
        w.Write((int)e.Blend);
        w.Write(e.Order);
        w.Write(e.Trail);
        w.Write(e.TrailLifetime);
        w.Write(e.TrailWidth);
        w.Write(e.SubEmitter);
        w.Write((int)e.SubTrigger);
        w.Write(e.SubCount);
    }

    private static VfxEmitter ReadEmitter(BinaryReader r)
    {
        var e = new VfxEmitter
        {
            Name = r.ReadString(),
            Enabled = r.ReadBoolean(),
            Kind = (VfxEmitterKind)r.ReadInt32(),
            Delay = r.ReadDouble(),
            Rate = r.ReadDouble(),
        };
        int bursts = Count(r);
        for (int i = 0; i < bursts; i++) e.Bursts.Add(new VfxBurst(r.ReadDouble(), r.ReadInt32()));
        e.RateOverDistance = r.ReadDouble();
        e.MaxParticles = r.ReadInt32();
        e.Lifetime = ReadRange(r);
        e.WorldSpace = r.ReadBoolean();
        e.Shape = new VfxShape
        {
            Kind = (VfxShapeKind)r.ReadInt32(),
            Radius = r.ReadDouble(),
            Thickness = r.ReadDouble(),
            Arc = r.ReadDouble(),
            Width = r.ReadDouble(),
            Height = r.ReadDouble(),
            OffsetX = r.ReadDouble(),
            OffsetY = r.ReadDouble(),
            Angle = r.ReadDouble(),
        };
        e.Direction = r.ReadDouble();
        e.Spread = r.ReadDouble();
        e.Speed = ReadRange(r);
        e.RadialSpeed = ReadRange(r);
        e.GravityX = r.ReadDouble();
        e.GravityY = r.ReadDouble();
        e.RadialAccel = ReadRange(r);
        e.TangentialAccel = ReadRange(r);
        e.Drag = r.ReadDouble();
        e.NoiseStrength = r.ReadDouble();
        e.NoiseFrequency = r.ReadDouble();
        e.StartRotation = ReadRange(r);
        e.AngularVelocity = ReadRange(r);
        e.AlignToVelocity = r.ReadBoolean();
        e.StartSize = ReadRange(r);
        e.SizeOverLife = ReadCurve(r);
        e.StartColor = ReadGradient(r);
        e.ColorOverLife = ReadGradient(r);
        e.Texture = r.ReadString();
        e.FrameMode = (VfxFrameMode)r.ReadInt32();
        e.FrameRate = r.ReadDouble();
        e.Blend = (VfxBlend)r.ReadInt32();
        e.Order = r.ReadInt32();
        e.Trail = r.ReadBoolean();
        e.TrailLifetime = r.ReadDouble();
        e.TrailWidth = r.ReadDouble();
        e.SubEmitter = r.ReadString();
        e.SubTrigger = (VfxSubTrigger)r.ReadInt32();
        e.SubCount = r.ReadInt32();
        return e;
    }

    private static void WriteRange(BinaryWriter w, VfxRange range)
    {
        w.Write(range.Min);
        w.Write(range.Max);
    }

    private static VfxRange ReadRange(BinaryReader r) => new(r.ReadDouble(), r.ReadDouble());

    private static void WriteCurve(BinaryWriter w, VfxCurve c)
    {
        w.Write(c.Keys.Count);
        foreach (var k in c.Keys)
        {
            w.Write(k.T);
            w.Write(k.V);
        }
    }

    private static VfxCurve ReadCurve(BinaryReader r)
    {
        int n = Count(r);
        var keys = new List<VfxKey>(n);
        for (int i = 0; i < n; i++) keys.Add(new VfxKey(r.ReadDouble(), r.ReadDouble()));
        return new VfxCurve { Keys = keys };
    }

    private static void WriteGradient(BinaryWriter w, VfxGradient g)
    {
        w.Write(g.Keys.Count);
        foreach (var k in g.Keys)
        {
            w.Write(k.T);
            w.Write(k.Color.Argb);
        }
    }

    private static VfxGradient ReadGradient(BinaryReader r)
    {
        int n = Count(r);
        var keys = new List<VfxColorKey>(n);
        for (int i = 0; i < n; i++) keys.Add(new VfxColorKey(r.ReadDouble(), new Color32(r.ReadUInt32())));
        return new VfxGradient { Keys = keys };
    }
}
