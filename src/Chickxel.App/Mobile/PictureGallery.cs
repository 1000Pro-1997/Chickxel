using Chickxel.App.Localization;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 모바일 시작 화면의 "내 그림": 앱 문서 폴더(하위 폴더 포함)의 프로젝트·그림을 최근에 고친 것부터 썸네일 칸으로 보인다.
/// 칸을 한 번 누르면 연다(터치). 썸네일은 백그라운드에서 읽고, 다시 읽으면 하던 읽기는 버린다.
/// </summary>
internal sealed class PictureGallery : UserControl
{
    /// <summary>썸네일 비트맵 크기(픽셀)와 칸 크기(DIP).</summary>
    private const int ThumbPixels = 192;
    private const double ThumbSize = 96;
    /// <summary>보일 그림 수 상한(폴더가 커도 시작 화면이 무겁지 않게).</summary>
    private const int MaxPictures = 300;

    private readonly WrapPanel _tiles = new();
    private readonly TextBlock _empty;
    private CancellationTokenSource? _cts;

    /// <summary>그림 칸을 누름(파일 경로).</summary>
    public event EventHandler<string>? FileChosen;

    public PictureGallery()
    {
        _empty = Ui.Label(StartStrings.MyPicturesEmpty);
        _empty.Foreground = AppTheme.DimTextBrush;
        _empty.TextWrapping = TextWrapping.Wrap;
        _empty.Margin = new Thickness(6, 4);
        DockPanel.SetDock(_empty, Dock.Top);
        Content = new DockPanel
        {
            Background = AppTheme.InputBrush,
            Children =
            {
                _empty,
                new ScrollViewer { Content = _tiles, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled },
            },
        };
    }

    /// <summary>폴더를 다시 읽어 칸을 새로 만든다.</summary>
    public void Refresh()
    {
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        foreach (var image in _tiles.Children.OfType<Button>().Select(b => b.Tag).OfType<Image>()) (image.Source as IDisposable)?.Dispose();
        _tiles.Children.Clear();
        var files = Find(MobileFiles.DocumentsFolder);
        _empty.IsVisible = files.Count == 0;
        var images = new List<(string Path, Image Image)>(files.Count);
        foreach (var path in files)
        {
            var image = new Image { Width = ThumbSize, Height = ThumbSize };
            RenderOptions.SetBitmapInterpolationMode(image, Avalonia.Media.Imaging.BitmapInterpolationMode.None);
            _tiles.Children.Add(Tile(path, image));
            images.Add((path, image));
        }
        LoadThumbnails(images, _cts.Token);
    }

    /// <summary>열 수 있는 그림(프로젝트·이미지)을 최근에 고친 것부터.</summary>
    private static List<string> Find(string folder)
    {
        if (!Directory.Exists(folder)) return [];
        try
        {
            return [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Where(p => MediaFormats.KindOf(p) is MediaKind.Project or MediaKind.Image)
                .Select(p => (Path: p, Time: File.GetLastWriteTimeUtc(p)))
                .OrderByDescending(x => x.Time)
                .Take(MaxPictures)
                .Select(x => x.Path)];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>그림 칸: 썸네일 + 파일 이름(넘치면 줄임). 누르면 연다.</summary>
    private Button Tile(string path, Image image)
    {
        var name = new TextBlock
        {
            Text = Path.GetFileNameWithoutExtension(path),
            TextTrimming = TextTrimming.CharacterEllipsis,
            HorizontalAlignment = HorizontalAlignment.Center,
            MaxWidth = ThumbSize,
            Margin = new Thickness(0, 4, 0, 0),
        };
        var button = new Button
        {
            Content = new StackPanel { Children = { image, name } },
            Tag = image,
            Background = Brushes.Transparent,
            Padding = new Thickness(6),
            Margin = new Thickness(2),
        };
        ToolTip.SetTip(button, path);
        button.Click += (_, _) => FileChosen?.Invoke(this, path);
        return button;
    }

    private static void LoadThumbnails(List<(string Path, Image Image)> items, CancellationToken token)
    {
        Task.Run(() =>
        {
            foreach (var (path, image) in items)
            {
                if (token.IsCancellationRequested) return;
                WriteableBitmap thumb;
                try
                {
                    var picture = SpriteProject.IsProjectFile(path) ? ProjectIO.LoadThumbnail(path, App.PathCipher)
                        : MediaFormats.NeedsFfmpeg(path) ? null
                        : MediaFormats.IsPsd(path) ? PsdImport.LoadPreview(path, ThumbPixels, token)
                        : ImageUtil.DecodeAnimation(path, maxFrames: 1)?.Images[0];
                    if (picture is null) continue;
                    thumb = ImageUtil.MakeThumbnail(picture, ThumbPixels);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or FormatException)
                {
                    continue;
                }
                Dispatcher.UIThread.Post(() =>
                {
                    if (token.IsCancellationRequested) thumb.Dispose();
                    else image.Source = thumb;
                });
            }
        }, token);
    }
}
