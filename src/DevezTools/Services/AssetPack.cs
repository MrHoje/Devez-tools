using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Media;

namespace DevezTools.Services;

/// <summary>
/// 글꼴은 설치 파일을 줄이려고 brotli 로 압축해 exe 에 넣는다(DevezTools.csproj 의 PackedAsset).
/// 설치 폴더는 MSI 가 관리하므로 쓰지 않고 %LocalAppData%\DevezTools\Assets\빌드식별자\ 에 풀어 쓴다.
/// </summary>
public static class AssetPack
{
    private const string Prefix = @"pack\";
    private static readonly Lazy<string> _dir = new(() => Extract(typeof(AssetPack).Assembly, AssetsRoot));

    private static string AssetsRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DevezTools", "Assets");

    /// <summary>글꼴을 풀어 둔 이 빌드의 폴더. 처음 부를 때 푼다.</summary>
    public static string Dir => _dir.Value;

    public static FontFamily Pretendard { get; } = Font("Pretendard");

    // 영문과 숫자는 줄을 맞추려고 고정폭 Consolas, 한글은 Pretendard
    public static FontFamily Code { get; } = Font("Consolas, ./#Pretendard", raw: true);

    private static FontFamily Font(string family, bool raw = false) =>
        new(new Uri(Path.Combine(Dir, "Fonts") + Path.DirectorySeparatorChar), raw ? family : "./#" + family);

    internal static string Extract(Assembly asm, string assetsRoot)
    {
        // 빌드마다 폴더가 달라 개발 빌드를 다시 만들어도 옛 글꼴이 섞이지 않는다.
        var dir = Path.Combine(assetsRoot, asm.ManifestModule.ModuleVersionId.ToString("N"));
        try
        {
            var names = asm.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)).ToArray();
            foreach (var name in names)
            {
                var path = Path.Combine(dir, name[Prefix.Length..]);
                if (File.Exists(path)) continue;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    var tmp = path + ".tmp";
                    using (var src = new BrotliStream(asm.GetManifestResourceStream(name)!, CompressionMode.Decompress))
                    using (var dst = File.Create(tmp))
                        src.CopyTo(dst);
                    File.Move(tmp, path, overwrite: true);
                }
                // 같은 빌드를 먼저 켠 프로세스가 글꼴을 쓰는 중이면 덮어쓰지 못하지만 내용이 같다.
                catch (IOException) when (File.Exists(path)) { }
            }
            DeleteOtherBuilds(assetsRoot, dir);
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine("AssetPack: " + ex); }   // 글꼴은 시스템 글꼴로 대신 보인다
        return dir;
    }

    /// <summary>다른 빌드가 풀어 둔 폴더를 지운다. 다른 빌드가 쓰는 중인 파일이 있으면 그 폴더는 다음에 지운다.</summary>
    internal static void DeleteOtherBuilds(string assetsRoot, string keepDir)
    {
        try
        {
            var keep = Path.TrimEndingDirectorySeparator(keepDir);
            foreach (var d in new DirectoryInfo(assetsRoot).EnumerateDirectories())
            {
                if (string.Equals(d.FullName, keep, StringComparison.OrdinalIgnoreCase)) continue;
                try { d.Delete(recursive: true); } catch { }
            }
        }
        catch { }
    }
}
