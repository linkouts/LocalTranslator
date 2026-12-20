# Local Translator 0.3 (Windows x64)

A clean two-pane Chinese/English/Japanese translation workbench for Tencent Hy-MT3-1.8B GGUF.

## Current scope
- Two text panes: source and translation result (streaming output).
- Target languages: Chinese, English, Japanese.
- Uses a local `llama-server.exe` OpenAI-compatible endpoint.
- Startup self-check with three status indicators: llama.cpp executable found, inference server running, and GGUF model loaded.
- Automatically discovers `llama-server.exe` under `engine/cpu` or `engine/vulkan` (and legacy `engine` root for CPU) and a single `.gguf` file under `models` or the application folder.
- Displays diagnostic messages when the engine or model cannot be started.
- CPU (`--n-gpu-layers 0`) or Vulkan (`--n-gpu-layers 99`) selectable at runtime.
- No Python, Java, browser UI, account, or network translation service.
- Single request limit ~3,500 characters for the quick pane; long documents use “整本 TXT 翻译” with chunking and progressive write.

## Folder layout

```text
LocalTranslator/
  LocalTranslator.exe
  engine/
    cpu/          (or vulkan/)
      llama-server.exe and required DLLs
  models/
    Hy-MT3-1.8B-Q8_0.gguf (or another single GGUF model)
```

Place the Windows x64 llama.cpp release files in `engine/cpu` or `engine/vulkan`. Put one `.gguf` model in `models` or directly beside the application executable; the app discovers the file automatically. If multiple GGUF files are found, remove the extras so the app does not load the wrong model. The app starts the local server itself on 127.0.0.1:8080 and stops the server when the app exits.

## Build (single-file)

On Windows, install the .NET 8 SDK once, then run:

```powershell
.\build-windows.ps1
```

It publishes a self-contained, single-file Windows x64 application to `.\publish\LocalTranslator.exe`. End users do not need the .NET runtime or SDK.

You can also run manually:

```powershell
dotnet publish .\LocalTranslator.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o .\publish
```

## Model

Model: Tencent `Hy-MT3-1.8B-GGUF`, Q8_0 is supported (the app discovers the GGUF filename automatically). The official model card specifies an 8192-token context and recommends temperature 0.7, top_p 0.6, top_k 20, repetition penalty 1.05, and up to 4096 generated tokens for the 1.8B model.

Official model: https://huggingface.co/tencent/Hy-MT3-1.8B-GGUF  
llama.cpp releases: https://github.com/ggml-org/llama.cpp/releases

## Notes
This remains a focused UI/inference prototype. TXT import + chunking is available; EPUB/PDF, terminology memory, and more advanced job control are intentionally deferred.
