using System.Drawing;
using System.IO.Compression;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.Scene3D;

/// <summary>3D 오브젝트 레이어에 담은 모델의 출처.</summary>
public enum ModelSourceKind
{
    /// <summary>3D 모델 파일(glTF·GLB·OBJ·FBX)과 그 옆 파일(.bin·.mtl·텍스처).</summary>
    File,
    /// <summary>앱의 픽셀로 3D 만들기 모델(<see cref="PixelModel"/>, .chickxel-3d 글 하나).</summary>
    PixelModel,
}

/// <summary>
/// 3D 오브젝트 레이어가 프로젝트 안에 담은 모델 원본(바뀌지 않음 — 모델을 바꾸면 새 객체). 파일 묶음은 모델 파일 폴더 기준 상대 경로(<c>/</c> 구분) → 내용이고,
/// 장면과 쉬는 자세는 처음 쓸 때 한 번 읽어 둔다(여러 스레드에서 읽어도 됨).
/// </summary>
public sealed class ModelSource
{
    /// <summary>픽셀 3D 모델을 담을 때의 파일 이름.</summary>
    public const string PixelModelFileName = "model" + PixelModelFile.Extension;

    /// <summary>담은 파일을 읽을 때 쓰는 가짜 폴더(디스크에 쓰지 않음 — <see cref="ModelFiles.Serve"/>).</summary>
    private static readonly string VirtualRoot = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "chickxel-embedded-model"));

    private readonly Lazy<ModelScene> _scene;
    private readonly Lazy<PosedMesh> _rest;
    private string? _hash;

    private ModelSource(ModelSourceKind kind, string name, string mainFile, IReadOnlyDictionary<string, byte[]> files, ModelScene? scene)
    {
        Kind = kind;
        Name = name;
        MainFile = mainFile;
        Files = files;
        _scene = scene is null ? new Lazy<ModelScene>(LoadScene) : new Lazy<ModelScene>(scene);
        _rest = new Lazy<PosedMesh>(() => Kind == ModelSourceKind.PixelModel ? LoadPixelModel().Build().Mesh() : ModelPose.Pose(Scene));
    }

    public ModelSourceKind Kind { get; }
    /// <summary>보이는 이름(모델 파일 이름 확장자 빼고 · 픽셀 3D 모델은 레이어 이름).</summary>
    public string Name { get; }
    /// <summary>모델 파일(<see cref="Files"/>의 열쇠).</summary>
    public string MainFile { get; }
    /// <summary>담은 파일: 상대 경로(<c>/</c> 구분) → 내용.</summary>
    public IReadOnlyDictionary<string, byte[]> Files { get; }

    /// <summary>담은 파일 크기 합(바이트).</summary>
    public long ByteCount => Files.Values.Sum(b => (long)b.Length);

    /// <summary>모델 장면. 읽지 못하면 <see cref="InvalidDataException"/>.</summary>
    public ModelScene Scene => _scene.Value;

    /// <summary>애니메이션 없이 쉬는 자세의 삼각형 묶음.</summary>
    public PosedMesh RestPose => _rest.Value;

    /// <summary>내용 해시(종류·모델 파일·모든 파일) — 같은 내용이면 같은 값.</summary>
    public string Hash => _hash ??= ComputeHash();

    /// <summary>
    /// 디스크의 모델 파일을 읽어 담는다: 읽으면서 연 옆 파일(.bin·.mtl·텍스처)도 함께 담는다. 읽지 못하면 <see cref="InvalidDataException"/>·<see cref="IOException"/>.
    /// </summary>
    public static ModelSource FromFile(string path)
    {
        var read = new List<string>();
        ModelScene scene;
        using (ModelFiles.Record(read)) scene = ModelLoader.Load(path);
        var main = Path.GetFullPath(path);
        if (!read.Contains(main, StringComparer.OrdinalIgnoreCase)) read.Insert(0, main);
        var root = CommonFolder(read);
        var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var full in read)
            files[Path.GetRelativePath(root, full).Replace('\\', '/')] = File.ReadAllBytes(full);
        return new ModelSource(ModelSourceKind.File, Path.GetFileNameWithoutExtension(path), Path.GetRelativePath(root, main).Replace('\\', '/'), files, scene);
    }

    /// <summary>픽셀 3D 모델을 담는다(지금 내용의 사본 — 뒤에 모델을 고쳐도 이 원본은 그대로).</summary>
    public static ModelSource FromPixelModel(PixelModel model, string name)
    {
        var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal) { [PixelModelFileName] = Encoding.UTF8.GetBytes(PixelModelFile.ToJson(model)) };
        return new ModelSource(ModelSourceKind.PixelModel, name, PixelModelFileName, files, null);
    }

    /// <summary>
    /// 파일 없이 앱에서 만든 장면을 담는다: GLB(<see cref="GltfWriter"/> — 메시·재질·텍스처, 뼈대·애니메이션은 빠짐)로 바꿔 파일 모델 하나로.
    /// </summary>
    public static ModelSource FromScene(ModelScene scene, string name)
    {
        ArgumentNullException.ThrowIfNull(scene);
        using var glb = new MemoryStream();
        GltfWriter.Write(scene, glb);
        const string main = "model" + GltfWriter.Extension;
        var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal) { [main] = glb.ToArray() };
        return new ModelSource(ModelSourceKind.File, name, main, files, null);
    }

    /// <summary>저장해 둔 파일 묶음으로 만든다(프로젝트·편집 기록 읽기). 경로가 묶음 밖을 가리키거나 모델 파일이 없으면 <see cref="InvalidDataException"/>.</summary>
    internal static ModelSource FromStored(ModelSourceKind kind, string name, string mainFile, IReadOnlyDictionary<string, byte[]> files)
    {
        foreach (var key in files.Keys)
            if (!IsSafeKey(key)) throw new InvalidDataException(key);
        if (!files.ContainsKey(mainFile)) throw new InvalidDataException(mainFile);
        return new ModelSource(kind, name, mainFile, new SortedDictionary<string, byte[]>(files.ToDictionary(), StringComparer.Ordinal), null);
    }

    /// <summary>담은 픽셀 3D 모델(새 객체 — 고쳐도 이 원본은 그대로). 파일 모델이면 <see cref="InvalidOperationException"/>.</summary>
    public PixelModel LoadPixelModel()
    {
        if (Kind != ModelSourceKind.PixelModel) throw new InvalidOperationException();
        return PixelModelFile.Parse(Encoding.UTF8.GetString(Files[MainFile]));
    }

    private ModelScene LoadScene()
    {
        if (Kind == ModelSourceKind.PixelModel) return LoadPixelModel().Build().Scene(Name);
        var served = Files.ToDictionary(kv => Path.GetFullPath(Path.Combine(VirtualRoot, kv.Key)), kv => kv.Value, StringComparer.OrdinalIgnoreCase);
        using (ModelFiles.Serve(served)) return ModelLoader.Load(Path.Combine(VirtualRoot, MainFile));
    }

    /// <summary>상대 경로로만 된 열쇠인지(비거나 절대 경로이거나 <c>..</c>·<c>.</c> 마디가 있으면 아님).</summary>
    private static bool IsSafeKey(string key)
        => key.Length > 0 && !Path.IsPathRooted(key) && !key.Contains('\\') && !key.Contains(':')
            && key.Split('/').All(part => part.Length > 0 && part != "." && part != "..");

    /// <summary>파일들의 가장 깊은 공통 폴더.</summary>
    private static string CommonFolder(IReadOnlyList<string> files)
    {
        var root = Path.GetDirectoryName(files[0])!;
        foreach (var f in files.Skip(1))
            while (!f.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                root = Path.GetDirectoryName(root) ?? root;
        return root;
    }

    private string ComputeHash()
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        sha.AppendData(Encoding.UTF8.GetBytes($"{Kind}\n{MainFile}\n"));
        foreach (var (key, bytes) in Files.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            sha.AppendData(Encoding.UTF8.GetBytes($"{key}\n{bytes.Length}\n"));
            sha.AppendData(bytes);
        }
        return Convert.ToHexStringLower(sha.GetHashAndReset());
    }
}

/// <summary>
/// 3D 오브젝트 레이어의 한 프레임 변형: 회전 중심(<see cref="ModelObject.PivotPoint"/>)을 축으로 크기 → 회전 → 이동(월드 단위).
/// 회전은 도 단위 X(앞뒤로 숙임)·Y(좌우로 돎)·Z(옆으로 기울임) — <see cref="Quaternion.CreateFromYawPitchRoll"/>의 차례(Z → X → Y).
/// 크기는 모델 자체 축(회전 전) X·Y·Z마다 배율.
/// </summary>
public readonly record struct ModelTransform(Vector3 Position, Vector3 Rotation, Vector3 Scale)
{
    public const float MinScale = 0.01f;
    public const float MaxScale = 100f;

    public static ModelTransform Identity { get; } = new(Vector3.Zero, Vector3.Zero, Vector3.One);

    /// <summary>회전(사원수).</summary>
    public Quaternion Orientation => Quaternion.CreateFromYawPitchRoll(Rotation.Y * (MathF.PI / 180), Rotation.X * (MathF.PI / 180), Rotation.Z * (MathF.PI / 180));

    /// <summary>회전을 사원수로 바꾼 값(각도는 −180 초과 ~ 180 이하).</summary>
    public ModelTransform WithOrientation(Quaternion q)
    {
        q = Quaternion.Normalize(q);
        float sinp = 2 * (q.W * q.X - q.Y * q.Z);
        float pitch = MathF.Abs(sinp) >= 1 ? MathF.CopySign(MathF.PI / 2, sinp) : MathF.Asin(sinp);
        float yaw = MathF.Atan2(2 * (q.W * q.Y + q.X * q.Z), 1 - 2 * (q.X * q.X + q.Y * q.Y));
        float roll = MathF.Atan2(2 * (q.W * q.Z + q.X * q.Y), 1 - 2 * (q.X * q.X + q.Z * q.Z));
        const float deg = 180 / MathF.PI;
        return this with { Rotation = new Vector3(Wrap(pitch * deg), Wrap(yaw * deg), Wrap(roll * deg)) };
    }

    /// <summary>크기를 허용 범위로 자르고 NaN·무한대를 0(크기는 1)으로 바꾼 값.</summary>
    public ModelTransform Sanitized()
    {
        static float F(float v) => float.IsFinite(v) ? v : 0;
        static Vector3 V(Vector3 v) => new(F(v.X), F(v.Y), F(v.Z));
        static float S(float v) => float.IsFinite(v) ? Math.Clamp(v, MinScale, MaxScale) : 1;
        return new(V(Position), new Vector3(Wrap(F(Rotation.X)), Wrap(F(Rotation.Y)), Wrap(F(Rotation.Z))), new Vector3(S(Scale.X), S(Scale.Y), S(Scale.Z)));
    }

    /// <summary>각도를 −180 초과 ~ 180 이하로.</summary>
    private static float Wrap(float deg)
    {
        deg %= 360;
        if (deg > 180) deg -= 360;
        else if (deg <= -180) deg += 360;
        return MathF.Abs(deg) < 1e-4f ? 0 : deg;
    }

    /// <summary>꼭짓점 변환 행렬(행 벡터 규칙 — v' = v × M): 축 <paramref name="pivot"/> 기준 크기·회전 뒤 이동.</summary>
    public Matrix4x4 Matrix(Vector3 pivot)
        => Matrix4x4.CreateTranslation(-pivot) * Linear * Matrix4x4.CreateTranslation(pivot + Position);

    /// <summary>크기·회전만(이동 없음).</summary>
    public Matrix4x4 Linear => Matrix4x4.CreateScale(Scale) * Matrix4x4.CreateFromQuaternion(Orientation);
}

/// <summary>
/// 3D 오브젝트 레이어의 모델(바뀌지 않음): 담은 원본, 그리기 설정(카메라·빛·픽셀 다듬기·외곽선 — 가로·세로는 레이어 크기로 바뀜),
/// 카메라를 맞출 범위(모델을 넣을 때 정해 프레임마다 같음 — 오브젝트를 옮기면 그림 안에서 움직인다),
/// 회전·크기 중심(<see cref="Pivot"/> = 맞춤 범위 가운데에서 떨어진 정도, 월드 단위 — 모든 프레임에 같음).
/// </summary>
public sealed record ModelObject(ModelSource Source, ModelRenderSettings Render, ModelBounds Fit)
{
    /// <summary>회전·크기 중심이 맞춤 범위 가운데에서 떨어진 정도(쉬는 자세의 월드 단위).</summary>
    public Vector3 Pivot { get; init; }

    /// <summary>회전·크기 중심(쉬는 자세의 월드 자리).</summary>
    public Vector3 PivotPoint => Fit.Center + Pivot;

    /// <summary>쉬는 자세 범위를 맞춤 범위로 쓰는 모델.</summary>
    public static ModelObject Create(ModelSource source, ModelRenderSettings render, ModelBounds? fit = null)
        => new(source, render, fit ?? ModelRenderer.Bounds(source.RestPose));

    /// <summary>프레임 하나: 변형 <paramref name="transform"/>을 입힌 모델을 <paramref name="size"/> 크기로 그린다(아무 스레드에서나).</summary>
    public PixelImage RenderFrame(ModelTransform transform, Size size, CancellationToken ct = default)
        => ModelRenderer.Render(Transform(Source.RestPose, PixelAligned(transform, size)), SettingsFor(size), Fit, ct);

    /// <summary>
    /// 정사영이면 이동을 그림 픽셀 단위로 맞춘 변형: 맞춤 범위 가운데가 변형으로 화면 가로·세로로 옮겨진 만큼(<paramref name="size"/> 그림의 픽셀)을
    /// 온 픽셀로 반올림하도록 이동을 고친다(앞뒤 깊이는 그대로). 그래서 오브젝트를 어디로 옮겨도 그림은 온 픽셀만큼만 밀리고 픽셀 모양은 그대로다
    /// (소수 자리 때문에 칸이 달라 보이지 않게). 회전 중심(<see cref="Pivot"/>)을 바꿔도 같은 모습이면 같은 결과. 원근이면 그대로.
    /// </summary>
    public ModelTransform PixelAligned(ModelTransform transform, Size size)
    {
        if (Render.Projection != ModelProjection.Orthographic || transform == ModelTransform.Identity) return transform;
        var (right, up, _, ppu) = ScreenAxes(size);
        var moved = Vector3.Transform(Fit.Center, transform.Matrix(PivotPoint)) - Fit.Center;
        double dx = Vector3.Dot(moved, right) * ppu, dy = Vector3.Dot(moved, up) * ppu;
        float ax = (float)((Math.Round(dx) - dx) / ppu), ay = (float)((Math.Round(dy) - dy) / ppu);
        return transform with { Position = transform.Position + right * ax + up * ay };
    }

    /// <summary>
    /// 프레임마다(<paramref name="transforms"/> 차례) 그린 그림. 같은 변형은 한 번만 그려 사본을 쓰고, 서로 다른 변형은 여러 코어에서 나눠 그린다.
    /// </summary>
    public PixelImage[] RenderFrames(IReadOnlyList<ModelTransform> transforms, Size size, CancellationToken ct = default)
    {
        var distinct = transforms.Distinct().ToArray();
        var rendered = new PixelImage[distinct.Length];
        _ = Source.RestPose; // 한 번만 읽게 먼저(여러 스레드가 같이 기다리지 않게)
        Parallel.For(0, distinct.Length, new ParallelOptions { CancellationToken = ct }, i => rendered[i] = RenderFrame(distinct[i], size, ct));
        var byTransform = new Dictionary<ModelTransform, PixelImage>();
        for (int i = 0; i < distinct.Length; i++) byTransform[distinct[i]] = rendered[i];
        var used = new HashSet<PixelImage>(ReferenceEqualityComparer.Instance);
        // 프레임마다 따로 고칠 수 있는 그림이 되게, 같은 그림을 두 번째부터는 사본으로
        return [.. transforms.Select(t => byTransform[t] is var image && used.Add(image) ? image : image.Clone())];
    }

    /// <summary>잘리지 않았는지 보려고 그림 둘레에 더 그리는 폭(픽셀): 긴 변만큼(256 이하, 최대 그림 크기를 넘지 않게).</summary>
    public static int OverflowMargin(Size size)
        => Math.Max(0, Math.Min(Math.Min(Math.Max(size.Width, size.Height), 256), (PixelImage.MaxSize - Math.Max(size.Width, size.Height)) / 2));

    /// <summary>
    /// <paramref name="size"/> 그림과 같은 픽셀 자리·크기로, 둘레를 <see cref="OverflowMargin"/>만큼 넓혀 그린 그림과 그 폭 — 레이어 밖으로 나간 부분까지 보인다
    /// (그림 (m, m)이 레이어 왼쪽 위).
    /// </summary>
    public (PixelImage Image, int Margin) RenderOverflow(ModelTransform transform, Size size, CancellationToken ct = default)
    {
        int m = OverflowMargin(size);
        var area = new Rectangle(-m, -m, size.Width + 2 * m, size.Height + 2 * m);
        return (Expand(size, area).RenderFrame(transform, area.Size, ct), m);
    }

    /// <summary>
    /// 변형 <paramref name="transform"/>을 입힌 모습이 잘리지 않게 <paramref name="size"/> 그림을 넓힐 범위(그 그림 좌표 — 그림 사각형을 늘 품음,
    /// 밖으로 나간 데가 없으면 그림 사각형 그대로).
    /// </summary>
    public Rectangle FitArea(ModelTransform transform, Size size, CancellationToken ct = default)
    {
        var area = new Rectangle(Point.Empty, size);
        var (image, m) = RenderOverflow(transform, size, ct);
        var shown = image.GetOpaqueBounds();
        if (shown.IsEmpty) return area;
        shown.Offset(-m, -m);
        return Rectangle.Union(area, shown);
    }

    /// <summary>
    /// 그리는 범위를 넓히거나 옮긴 모델: <paramref name="size"/> 그림에서 <paramref name="area"/>(그 그림 좌표)를 <c>area.Size</c> 그림으로 그리게
    /// 확대·옮기기를 고친다(같은 모습이 같은 픽셀 크기로 <c>area</c> 왼쪽 위만큼 옮겨져 그려짐 — 3D 레이어를 넓혀도 오브젝트가 제자리·제 크기).
    /// </summary>
    public ModelObject Expand(Size size, Rectangle area)
        => area == new Rectangle(Point.Empty, size) ? this : Expand(size, area.X, area.Y, area.Width, area.Height);

    /// <summary>
    /// 레이어 캔버스 크기를 바꾼 모델(2D 레이어 셀과 같은 대응): 예전 <paramref name="old"/> 그림 전체가 새 <paramref name="canvas"/> 그림의 <paramref name="image"/> 자리에 놓인다 —
    /// 그림 크기가 그대로면 오브젝트는 제 픽셀 크기·제자리(여백만 늘고 줆), 그림을 늘이거나 줄였으면 그만큼(3D라 가로·세로 배율의 평균으로 고르게).
    /// </summary>
    public ModelObject Reframe(Size old, Size canvas, Rectangle image)
    {
        if (canvas == old && image == new Rectangle(Point.Empty, old)) return this;
        double k = (image.Width / (double)old.Width + image.Height / (double)old.Height) / 2;
        return Expand(old, -image.X / k, -image.Y / k, canvas.Width / k, canvas.Height / k);
    }

    /// <summary><see cref="Expand(Size, Rectangle)"/>의 소수 범위판(그림은 <paramref name="aw"/>×<paramref name="ah"/>에 비례하는 크기로 그리면 같은 모습).</summary>
    private ModelObject Expand(Size size, double ax, double ay, double aw, double ah)
    {
        // ModelRenderer.ProjectOrthographic·Rasterizer와 같은 셈: 가운데 = 가로/2 + 옮기기 × 짧은 변, 배율 = (짧은 변 − 2 × 바깥 외곽선) / 2 × 확대 / 반지름
        int outline = Render.OutlineOuter && Render.OutlineOutside ? Math.Clamp(Render.OutlineWidth, 1, 3) : 0;
        double short0 = Math.Min(size.Width, size.Height), short1 = Math.Min(aw, ah);
        double scale0 = Math.Max(1, short0 - 2 * outline) * 0.5, scale1 = Math.Max(1, short1 - 2 * outline) * 0.5;
        float zoom = float.IsFinite(Render.Zoom) && Render.Zoom > 0 ? Math.Clamp(Render.Zoom, 1e-3f, 1e4f) : 1;
        float panX = float.IsFinite(Render.PanX) ? Render.PanX : 0, panY = float.IsFinite(Render.PanY) ? Render.PanY : 0;
        double cx = size.Width * 0.5 + panX * short0 - ax, cy = size.Height * 0.5 + panY * short0 - ay;
        return this with
        {
            Render = Render with
            {
                Zoom = (float)(zoom * scale0 / scale1),
                PanX = (float)((cx - aw * 0.5) / short1),
                PanY = (float)((cy - ah * 0.5) / short1),
            },
        };
    }

    /// <summary>가로·세로를 <paramref name="size"/>로 바꾼 그리기 설정.</summary>
    public ModelRenderSettings SettingsFor(Size size) => Render with { Width = size.Width, Height = size.Height };

    /// <summary>변형을 입힌 삼각형 묶음(법선은 크기의 역수 → 회전 뒤 정규화).</summary>
    public PosedMesh Transform(PosedMesh mesh, ModelTransform transform)
    {
        if (transform == ModelTransform.Identity) return mesh;
        var m = transform.Matrix(PivotPoint);
        var rotation = transform.Orientation;
        var inverseScale = Vector3.One / transform.Scale;
        bool uniform = transform.Scale.X == transform.Scale.Y && transform.Scale.Y == transform.Scale.Z;
        return new PosedMesh([.. mesh.Primitives.Select(p =>
        {
            var pos = new Vector3[p.Positions.Length];
            for (int i = 0; i < pos.Length; i++) pos[i] = Vector3.Transform(p.Positions[i], m);
            var normals = new Vector3[p.Normals.Length];
            for (int i = 0; i < normals.Length; i++)
            {
                var n = Vector3.Transform(uniform ? p.Normals[i] : p.Normals[i] * inverseScale, rotation);
                normals[i] = uniform || n == Vector3.Zero ? n : Vector3.Normalize(n);
            }
            return p with { Positions = pos, Normals = normals };
        })]);
    }

    /// <summary>
    /// <paramref name="size"/> 크기 그림에서 월드 자리 <paramref name="point"/>가 놓이는 픽셀 자리(왼쪽 위 = (0, 0), 정사영으로 셈) — 캔버스 위 손잡이 자리.
    /// </summary>
    public Vector2 Project(Vector3 point, Size size) => ModelRenderer.ProjectOrthographic(point, SettingsFor(size), Fit);

    /// <summary>오브젝트 중심(<see cref="PivotPoint"/> + 이동 — 그릴 때처럼 픽셀에 맞춤, <see cref="PixelAligned"/>)이 <paramref name="size"/> 크기 그림에서 놓이는 픽셀 자리.</summary>
    public Vector2 ProjectPivot(ModelTransform transform, Size size) => Project(PivotPoint + PixelAligned(transform, size).Position, size);

    /// <summary>
    /// 화면 축(<paramref name="size"/> 크기 그림의 픽셀): 오른쪽 <c>Right</c>·위 <c>Up</c>(월드 단위 벡터), 카메라 쪽 <c>Back</c>, 월드 1이 몇 픽셀인지 <c>PixelsPerUnit</c>.
    /// </summary>
    public (Vector3 Right, Vector3 Up, Vector3 Back, float PixelsPerUnit) ScreenAxes(Size size)
    {
        var settings = SettingsFor(size);
        var o = ModelRenderer.ProjectOrthographic(Fit.Center, settings, Fit);
        var x = ModelRenderer.ProjectOrthographic(Fit.Center + Vector3.UnitX, settings, Fit) - o;
        var y = ModelRenderer.ProjectOrthographic(Fit.Center + Vector3.UnitY, settings, Fit) - o;
        var z = ModelRenderer.ProjectOrthographic(Fit.Center + Vector3.UnitZ, settings, Fit) - o;
        var rowX = new Vector3(x.X, y.X, z.X);
        var rowY = new Vector3(x.Y, y.Y, z.Y);
        float k = rowX.Length();
        if (!(k > 1e-9f)) return (Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, 1);
        var right = rowX / k;
        var up = -rowY / k;
        return (right, up, Vector3.Cross(right, up), k);
    }
}

/// <summary>
/// 3D 오브젝트 레이어의 모델(<see cref="ModelObject"/>)을 바이트로(프로젝트 파일의 <c>models/L{레이어}.bin</c>·편집 기록 조각): ZIP 하나에
/// <c>object.json</c>(종류·이름·모델 파일·그리기 설정·맞춤 범위)과 <c>files/&lt;상대 경로&gt;</c>(담은 파일).
/// </summary>
public static class ModelObjectCodec
{
    private const string Format = "chickxel-3d-object";
    private const int Version = 1;
    private const string InfoEntry = "object.json";
    private const string FilesFolder = "files/";

    private sealed class InfoDto
    {
        public string Format { get; set; } = "";
        public int Version { get; set; }
        public ModelSourceKind Kind { get; set; }
        public string Name { get; set; } = "";
        public string Main { get; set; } = "";
        public ModelRenderSettings Render { get; set; } = new();
        /// <summary>맞춤 범위 [최소 X, Y, Z, 최대 X, Y, Z].</summary>
        public float[] Fit { get; set; } = [];
        /// <summary>회전 중심 [X, Y, Z](맞춤 범위 가운데에서 — 없으면 가운데).</summary>
        public float[]? Pivot { get; set; }
    }

    public static byte[] ToBytes(ModelObject model)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var f = model.Fit;
            var info = new InfoDto
            {
                Format = Format,
                Version = Version,
                Kind = model.Source.Kind,
                Name = model.Source.Name,
                Main = model.Source.MainFile,
                Render = model.Render,
                Fit = [f.Min.X, f.Min.Y, f.Min.Z, f.Max.X, f.Max.Y, f.Max.Z],
                Pivot = model.Pivot == Vector3.Zero ? null : [model.Pivot.X, model.Pivot.Y, model.Pivot.Z],
            };
            using (var s = zip.CreateEntry(InfoEntry, CompressionLevel.Optimal).Open())
                JsonSerializer.Serialize(s, info, ModelPresets.Options);
            foreach (var (key, bytes) in model.Source.Files.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            {
                using var s = zip.CreateEntry(FilesFolder + key, CompressionLevel.Optimal).Open();
                s.Write(bytes);
            }
        }
        return ms.ToArray();
    }

    /// <exception cref="InvalidDataException">손상·모르는 형식·더 새 판.</exception>
    public static ModelObject FromBytes(byte[] bytes)
    {
        try
        {
            using var zip = new ZipArchive(new MemoryStream(bytes, writable: false), ZipArchiveMode.Read);
            InfoDto info;
            using (var s = (zip.GetEntry(InfoEntry) ?? throw Corrupt(InfoEntry)).Open())
                info = JsonSerializer.Deserialize<InfoDto>(s, ModelPresets.Options) ?? throw Corrupt(InfoEntry);
            if (info.Format != Format) throw Corrupt(info.Format);
            if (info.Version > Version) throw Corrupt($"{Format} v{info.Version}");
            if (info.Fit is not [var x0, var y0, var z0, var x1, var y1, var z1]) throw Corrupt("fit");
            var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (var e in zip.Entries)
            {
                var name = e.FullName.Replace('\\', '/');
                if (!name.StartsWith(FilesFolder, StringComparison.Ordinal) || name.Length == FilesFolder.Length || name.EndsWith('/')) continue;
                using var s = e.Open();
                using var buffer = new MemoryStream();
                s.CopyTo(buffer);
                files[name[FilesFolder.Length..]] = buffer.ToArray();
            }
            var source = ModelSource.FromStored(info.Kind, info.Name, info.Main, files);
            var pivot = info.Pivot is [var px, var py, var pz] && float.IsFinite(px) && float.IsFinite(py) && float.IsFinite(pz) ? new Vector3(px, py, pz) : Vector3.Zero;
            return new ModelObject(source, info.Render ?? new ModelRenderSettings(), new ModelBounds(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1))) { Pivot = pivot };
        }
        catch (JsonException ex)
        {
            throw Corrupt(ex.Message, ex);
        }
    }

    private static InvalidDataException Corrupt(string detail, Exception? inner = null)
        => new(DomainStrings.FormatModel3D_Corrupt(error: detail), inner);
}
