# Build the Windows EXE without installing a compiler locally

This project includes a GitHub Actions workflow that builds the Windows x64 EXE on a hosted Windows machine.

1. Create a new empty repository on GitHub.
2. Extract this ZIP and upload the contents of the `LocalTranslator` folder to the repository (keep the `.github/workflows` folder).
3. Open the repository's **Actions** tab.
4. Select **Build Windows EXE** on the left, then click **Run workflow**.
5. When the run finishes, open it and download the `LocalTranslator-win-x64` artifact.
6. Extract the artifact; it contains `LocalTranslator.exe`.

No compiler or .NET SDK is needed on your own PC. The GitHub-hosted Windows runner performs the compilation.

The app still needs the llama.cpp Windows runtime and the GGUF model placed in the adjacent `engine` and `models` folders as described in README.md.
