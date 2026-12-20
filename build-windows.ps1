$ErrorActionPreference = 'Stop'
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
  throw '.NET 8 SDK is required to build. Install it from https://dotnet.microsoft.com/download/dotnet/8.0'
}
dotnet publish .\LocalTranslator.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o .\publish
Write-Host ''
Write-Host 'Build finished: .\publish\LocalTranslator.exe' -ForegroundColor Green
