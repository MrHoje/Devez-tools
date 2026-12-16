using System.IO;
using System.Text.RegularExpressions;
using DevezTools.Services;

namespace DevezTools.Tests;

public class AiEngineTests
{
    // 받는 엔진 DLL 과 앱에 든 관리 코드의 버전이 다르면 글 추출이 실행 중에 깨진다.
    [Fact]
    public void EngineVersions_MatchPackageReferences()
    {
        var csproj = File.ReadAllText(FindRepoFile("src/DevezTools/DevezTools.csproj"));
        Assert.Equal(AiEngine.OnnxRuntimeVersion, PackageVersion(csproj, "Microsoft.ML.OnnxRuntime"));
        Assert.Equal(AiEngine.SkiaSharpVersion, PackageVersion(csproj, "SkiaSharp.NativeAssets.Win32"));
        Assert.Contains("engine-2", AiEngine.Url);
        Assert.Equal(64, AiEngine.Sha256.Length);
    }

    // 해시가 맞는 모델이 이미 있으면 받지 않고 그 경로를 쓴다. 해시가 다르면 쓰지 않고 다시 받으려 하며, 받지 못하면 오류로 알린다.
    [Fact]
    public async Task EnsureModel_UsesExistingFileOnlyWhenHashMatches()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ocrmodel-test-" + Guid.NewGuid().ToString("N"));
        var none = Path.Combine(dir, "none");
        Directory.CreateDirectory(dir);
        try
        {
            var bytes = new byte[2048];
            new Random(1).NextBytes(bytes);
            File.WriteAllBytes(Path.Combine(dir, "m.onnx"), bytes);
            var hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));
            var progress = new Progress<string>();

            var ok = await OcrEngine.EnsureModelAsync("m.onnx", "모델", progress, "http://127.0.0.1:1/", hash, dir, none);
            Assert.Equal(Path.Combine(dir, "m.onnx"), ok);

            var ex = await Assert.ThrowsAsync<IOException>(() =>
                OcrEngine.EnsureModelAsync("m.onnx", "모델", progress, "http://127.0.0.1:1/", new string('0', 64), dir, none));
            Assert.Contains("받지 못했습니다", ex.Message);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    private static string PackageVersion(string csproj, string id) =>
        Regex.Match(csproj, $"<PackageReference Include=\"{Regex.Escape(id)}\" Version=\"([^\"]+)\"").Groups[1].Value;

    private static string FindRepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        throw new FileNotFoundException(relative);
    }
}
