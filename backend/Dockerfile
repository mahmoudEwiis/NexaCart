# The API. With the command "migrate" it only updates the database.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
# The code is checked before, with the .editorconfig of the repository.
ENV RunAnalyzers=false

# The packages stay in the cache until a project file changes.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/NexaCart.Domain/*.csproj src/NexaCart.Domain/
COPY src/NexaCart.Application/*.csproj src/NexaCart.Application/
COPY src/NexaCart.Infrastructure/*.csproj src/NexaCart.Infrastructure/
COPY src/NexaCart.API/*.csproj src/NexaCart.API/
RUN dotnet restore src/NexaCart.API

COPY src src
RUN dotnet publish src/NexaCart.API --no-restore --configuration Release --output /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out ./
# A new volume takes over the owner of this folder.
RUN mkdir /data && chown "$APP_UID" /data
USER $APP_UID
EXPOSE 8080
# The image has no curl.
HEALTHCHECK --interval=10s --timeout=5s --start-period=60s --start-interval=2s --retries=3 \
  CMD ["bash", "-c", "exec 3<>/dev/tcp/127.0.0.1/8080 && printf 'GET /health HTTP/1.0\\r\\n\\r\\n' >&3 && grep -q Healthy <&3"]
ENTRYPOINT ["dotnet", "NexaCart.API.dll"]
