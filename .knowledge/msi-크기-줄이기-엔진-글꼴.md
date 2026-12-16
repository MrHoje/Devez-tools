# MSI 크기 줄이기: 엔진, 모델, 글꼴

설치 파일(MSI)은 자동 업데이트 때마다 통째로 받는다. 26.5 MB 에서 4.7 MB 로 줄였다.

## 무엇을 어떻게
- 네이티브 엔진(onnxruntime, onnxruntime_providers_shared, libSkiaSharp): 설치 파일에 넣지 않고 처음 글 추출을 쓸 때
  `Services/AiEngine.cs` 가 Devez-models 릴리스 `engine-2` 에서 받아 해시를 확인하고 `%LocalAppData%\DevezTools\Engine\<해시 앞 12자>\` 에서 불러온다.
- 검출 모델(v3.0 릴리스에 같은 파일), 방향 모델(engine-2 에 함께 올림): `OcrEngine.EnsureModelAsync` 가 크기와 SHA-256 을 확인하며 받는다.
- 글꼴: brotli 로 압축해 exe 에 넣고 `Services/AssetPack.cs` 가 `%LocalAppData%\DevezTools\Assets\<빌드 식별자>\Fonts` 에 푼다. 다른 빌드 폴더는 지운다.
  쓰는 굵기는 Regular, SemiBold, Bold 뿐이라 Medium 은 뺐다. 굵기를 새로 쓰면 그 글꼴을 `PackedAsset` 에 다시 넣는다(없으면 가짜 굵기로 그려진다. `AssetPackTests` 가 확인).
- 안 쓰는 라틴 인식 모델, 사전, onnxruntime .lib 은 패키지 build 규칙이 복사하던 것이라 `ExcludeAssets` 로 뺐다.

## 함정
- `Microsoft.ML.OnnxRuntime` 은 `native;build` 를 모두 빼야 한다(build 규칙이 DLL 과 .lib 를 다시 복사). 바꾼 뒤 `dotnet restore` 를 따로 돈다.
- RapidOcrNet 은 `ExcludeAssets="build"` 로 models\v5 복사를 끈다. onnxruntime 버전은 RapidOcrNet 이 끌어오는 버전(지금 1.27.0)과 같게 직접 적는다.
- 엔진은 `NativeLibrary.Load(전체경로)` 로 먼저 불러 둔다. 확인은 엔진 DLL 이 없는 별도 콘솔 하네스로 하고 Process.Modules 로 경로를 본다.
- 압축 작업(BrotliPack)은 `dotnet build` 에서만 돈다.
- 엔진 묶음 갱신 절차는 `배포.md` 의 "AI 엔진 묶음".
