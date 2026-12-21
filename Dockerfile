# Build Pairabox.dll without installing .NET:
#   docker build -t pairabox-build .
#   docker run --rm --network none -v /path/to/refs:/refs:ro -v "$PWD/out:/out" pairabox-build
# /refs must contain, from YOUR OWN game and BepInEx installation (never commit them):
#   Assembly-CSharp.dll, UnityEngine.dll, UnityEngine.CoreModule.dll, UnityEngine.IMGUIModule.dll,
#   UnityEngine.TextRenderingModule.dll, UnityEngine.ImageConversionModule.dll,
#   UnityEngine.ScreenCaptureModule.dll, Unity.InputSystem.dll  (game folder: Patrick's Parabox_Data/Managed)
#   BepInEx.dll, 0Harmony.dll                                     (BepInEx/core)
FROM mcr.microsoft.com/dotnet/sdk:8.0
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_CLI_HOME=/tmp NUGET_PACKAGES=/nuget
WORKDIR /src
COPY Directory.Build.props ./
COPY src/ ./src/
RUN dotnet restore src/CouchCoop.csproj && chmod -R a+rwX /src /nuget
USER 1000:1000
CMD dotnet build src/CouchCoop.csproj -c Release -p:GameRefs=/refs -o /out --no-restore \
    && cp /out/Parablox.CouchCoop.dll /out/Pairabox.dll
