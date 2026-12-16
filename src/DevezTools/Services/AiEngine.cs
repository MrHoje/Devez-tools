using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace DevezTools.Services;

/// <summary>
/// 글 추출(OcrEngine)이 쓰는 네이티브 엔진(onnxruntime, libSkiaSharp).
/// 설치 파일(MSI)을 26 MB 줄이려고 넣지 않고 처음 쓸 때 Devez-models 릴리스에서 받아 해시가 맞을 때만 불러온다.
/// 패키지 버전을 바꾸면 묶음을 새로 올리고 아래 값을 함께 바꾼다(배포.md 의 "AI 엔진 묶음").
/// </summary>
internal static class AiEngine
{
    // 이 버전의 NuGet 패키지에서 꺼낸 DLL 이다. csproj 의 버전과 다르면 AiEngineTests 가 실패한다.
    public const string OnnxRuntimeVersion = "1.27.0";
    public const string SkiaSharpVersion = "3.119.1";
    public const string Url = "https://github.com/MrHoje/Devez-models/releases/download/engine-2/devez-engine-win-x64.zip";
    public const string Sha256 = "407a69829f5d3e2b48d9eedb53218054cc9f244158f81530d0ae672b7471f523";

    private static readonly string[] Libraries = ["onnxruntime.dll", "libSkiaSharp.dll"];
    private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(10) };
    private static readonly object _lock = new();
    private static bool _loaded;

    /// <summary>엔진을 불러온다. 없으면 받는다(progress 는 0~100). 백그라운드 스레드에서 부른다.</summary>
    public static void Ensure(Action<double>? progress = null)
    {
        lock (_lock)
        {
            if (_loaded) return;
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DevezTools", "Engine", Sha256[..12]);
            if (!Libraries.All(f => File.Exists(Path.Combine(dir, f)))) Download(dir, progress);
            // 엔진은 DLL 을 이름으로만 찾는다. Windows 는 같은 이름으로 이미 불러온 DLL 을 다시 쓰므로 먼저 불러 둔다.
            foreach (var f in Libraries) NativeLibrary.Load(Path.Combine(dir, f));
            _loaded = true;
        }
    }

    private static void Download(string dir, Action<double>? progress)
    {
        var zip = dir + ".zip";
        var tmp = dir + ".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(dir)!);
        Exception? last = null;
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                using (var resp = _http.GetAsync(Url, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult())
                {
                    resp.EnsureSuccessStatusCode();
                    var total = resp.Content.Headers.ContentLength ?? -1;
                    using var src = resp.Content.ReadAsStream();
                    using var dst = File.Create(zip);
                    var buf = new byte[81920];
                    long read = 0;
                    int n;
                    while ((n = src.Read(buf, 0, buf.Length)) > 0)
                    {
                        dst.Write(buf, 0, n);
                        read += n;
                        if (total > 0) progress?.Invoke((double)read / total * 100);
                    }
                    if (total > 0 && read != total) throw new IOException($"받은 크기가 맞지 않습니다({read:N0} / {total:N0}바이트).");
                }
                // 실행할 코드라 올려 둔 파일과 해시가 같을 때만 푼다.
                using (var fs = File.OpenRead(zip))
                    if (Convert.ToHexStringLower(SHA256.HashData(fs)) != Sha256)
                        throw new InvalidDataException("받은 엔진 파일이 배포한 파일과 다릅니다.");
                if (Directory.Exists(tmp)) Directory.Delete(tmp, recursive: true);
                ZipFile.ExtractToDirectory(zip, tmp);
                if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
                Directory.Move(tmp, dir);
                return;
            }
            catch (Exception ex)
            {
                last = ex;
                if (attempt < 3) Thread.Sleep(800 * attempt);
            }
            finally
            {
                try { File.Delete(zip); } catch { }
            }
        }
        throw new IOException($"엔진을 받지 못했습니다(3회 시도): {last?.Message}", last);
    }
}
