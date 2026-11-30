# Build image for CI: .NET SDK + zip + the game/BepInEx reference DLLs the mod compiles against.
# The DLLs are game-derived, so the published image must stay PRIVATE. Build it with tools/publish-refs.sh,
# which stages only BepInEx/core/*.dll and BepInEx/interop/*.dll into the build context.
FROM mcr.microsoft.com/dotnet/sdk:10.0-noble

LABEL org.opencontainers.image.source="https://github.com/garrettluskey/NivalisModdingToolkit" \
      org.opencontainers.image.description="Private build references (BepInEx core + IL2CPP interop DLLs) for NivalisModdingToolkit CI" \
      org.opencontainers.image.licenses="NOASSERTION"

# The test project targets net6.0, so `dotnet test` needs the .NET 6 runtime next to the SDK.
RUN curl -fsSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh \
 && bash /tmp/dotnet-install.sh --channel 6.0 --runtime dotnet --install-dir /usr/share/dotnet \
 && rm /tmp/dotnet-install.sh \
 && dotnet --list-runtimes

# build.sh --package writes the release zip with zip.
RUN apt-get update  && apt-get install -y --no-install-recommends zip  && rm -rf /var/lib/apt/lists/*

ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1 \
    DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1

# Reference assemblies only; builds pass -p:GameDir=/refs.
COPY BepInEx/core/*.dll /refs/BepInEx/core/
COPY BepInEx/interop/*.dll /refs/BepInEx/interop/
COPY refs-manifest.txt /refs/refs-manifest.txt

ARG REFS_VERSION=unknown
LABEL org.opencontainers.image.version="${REFS_VERSION}"
