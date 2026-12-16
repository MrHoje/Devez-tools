using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Media;
using DevezTools.Services;

namespace DevezTools.Tests;

public class AssetPackTests
{
    private static string RepoFont(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "DevezTools", "Fonts", name);
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        throw new FileNotFoundException(name);
    }

    [Fact]
    public void Extract_RoundTripsFontsAndDropsMedium()
    {
        var root = Path.Combine(Path.GetTempPath(), "assetpack-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var asm = typeof(AssetPack).Assembly;
            var names = asm.GetManifestResourceNames().Where(n => n.StartsWith(@"pack\", StringComparison.Ordinal)).Order().ToArray();
            Assert.Equal([@"pack\Fonts\Pretendard-Bold.ttf", @"pack\Fonts\Pretendard-Regular.ttf", @"pack\Fonts\Pretendard-SemiBold.ttf"], names);

            var dir = AssetPack.Extract(asm, root);
            foreach (var name in names)
                Assert.Equal(File.ReadAllBytes(RepoFont(Path.GetFileName(name))), File.ReadAllBytes(Path.Combine(dir, name[@"pack\".Length..])));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void Extract_DeletesOtherBuildFolders()
    {
        var root = Path.Combine(Path.GetTempPath(), "assetpack-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var old = Path.Combine(root, "oldbuild", "Fonts");
            Directory.CreateDirectory(old);
            File.WriteAllText(Path.Combine(old, "a.ttf"), "x");

            var dir = AssetPack.Extract(typeof(AssetPack).Assembly, root);

            Assert.False(Directory.Exists(Path.Combine(root, "oldbuild")));
            Assert.True(Directory.Exists(dir));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    // 없는 굵기를 쓰면 WPF 가 가짜 굵기로 그려 모양이 달라진다. 앱이 쓰는 Normal, SemiBold, Bold 가 실제 글꼴 파일로 풀려야 한다.
    [Fact]
    public void UsedWeights_ResolveToRealFontFiles()
    {
        var failure = RunSta(() =>
        {
            var family = AssetPack.Pretendard;
            foreach (var (weight, file) in new[] { (FontWeights.Normal, "Pretendard-Regular.ttf"), (FontWeights.SemiBold, "Pretendard-SemiBold.ttf"), (FontWeights.Bold, "Pretendard-Bold.ttf") })
            {
                new Typeface(family, FontStyles.Normal, weight, FontStretches.Normal).TryGetGlyphTypeface(out var glyph);
                if (glyph is null) return $"{weight} 글꼴을 찾지 못했습니다.";
                if (!glyph.FontUri.LocalPath.EndsWith(file, StringComparison.OrdinalIgnoreCase)) return $"{weight} 가 {glyph.FontUri.LocalPath} 로 풀렸습니다.";
                if (glyph.StyleSimulations != StyleSimulations.None) return $"{weight} 가 가짜 굵기입니다.";
            }
            return null;
        });
        Assert.Null(failure);
    }

    private static string? RunSta(Func<string?> work)
    {
        string? result = null;
        Exception? error = null;
        var thread = new Thread(() => { try { result = work(); } catch (Exception ex) { error = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null) throw new InvalidOperationException(error.Message, error);
        return result;
    }
}
