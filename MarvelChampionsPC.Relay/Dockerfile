# 마딱 멀티 릴레이 (MarvelChampionsPC.Relay/RelayHost) — Render 무료 Docker 배포용
#
# · 빌드 컨텍스트(context)는 이 Dockerfile 이 있는 MarvelChampionsPC.Relay 폴더다.
#   (render.yaml → dockerfilePath: ./MarvelChampionsPC.Relay/Dockerfile, dockerContext: ./MarvelChampionsPC.Relay)
# · 소스는 한 줄도 수정하지 않는다. RelayHost/Program.cs 는 바인딩 주소로 RELAY_URL 만 읽고
#   PORT 는 읽지 않으므로(없으면 http://127.0.0.1:5088), 맨 아래 CMD 셸 한 줄이
#   RELAY_URL="http://0.0.0.0:${PORT:-5088}" 를 만들어 넘긴다. (Render 는 PORT=10000 을 주입한다)
# · 외부 NuGet 패키지 0개 — RelayCore 는 net8.0 BCL, RelayHost 는 ASP.NET Core 공유 프레임워크만
#   참조하므로 csproj 2개만으로 restore 가 끝난다.
# · 확인한 실제 파일 이름(2026-12-28): RelayCore/MarvelChampionsPC.Relay.Core.csproj,
#   RelayHost/MarvelChampionsPC.Relay.Host.csproj (RelayHost.csproj 가 아님), 둘 다 net8.0.

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1

# 1) csproj 두 개만 먼저 복사해 restore (RelayHost → ..\RelayCore ProjectReference)
COPY RelayCore/MarvelChampionsPC.Relay.Core.csproj RelayCore/
COPY RelayHost/MarvelChampionsPC.Relay.Host.csproj RelayHost/
RUN dotnet restore RelayHost/MarvelChampionsPC.Relay.Host.csproj

# 2) 소스 복사 후 Release 게시 (테스트 프로젝트는 컨텍스트에서 빼 둠 — .dockerignore)
COPY RelayCore/ RelayCore/
COPY RelayHost/ RelayHost/
RUN dotnet publish RelayHost/MarvelChampionsPC.Relay.Host.csproj -c Release -o /app/publish --no-restore -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV DOTNET_RUNNING_IN_CONTAINER=true \
    ASPNETCORE_ENVIRONMENT=Production
USER $APP_UID

# Render 는 PORT(기본 10000)를 주입한다. 로컬 docker run 에 PORT 가 없으면 5088 을 쓴다.
# (EXPOSE 는 문서용이며 Render 라우팅에는 쓰이지 않는다 — 서비스는 PORT 로 들어온다.)
EXPOSE 10000

# 셸 형태 CMD 라서 ${PORT:-5088} 가 실행할 때 펼쳐진다.
# exec 로 dotnet 이 PID 1 이 되어 Render 의 정지 신호(SIGTERM)를 바로 받는다.
CMD RELAY_URL="http://0.0.0.0:${PORT:-5088}" exec dotnet MarvelChampionsPC.Relay.Host.dll
