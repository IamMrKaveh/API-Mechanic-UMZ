# Base images are pinned by digest (security audit P3-002). Tags are kept for
# readability and are verified against the digest on pull. Refresh the digest
# from the registry API (Docker-Content-Digest of the tag's manifest list)
# when upgrading the SDK/runtime.
FROM mcr.microsoft.com/dotnet/sdk:11.0@sha256:df45bb838cf806ad4436aac1bf2246187824dd6b87c7c6d08b35238a33a57112 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
# Copy the whole filtered context (see .dockerignore) once: Presentation references
# Application, Domain, Infrastructure, SharedKernel and SharedContracts, so a
# single-project restore would fail.
COPY . .
RUN dotnet restore "Presentation/Presentation.csproj"
WORKDIR "/src/Presentation"
# MVC is not trim-safe. Use the ASP.NET Core runtime from the final image and
# keep a normal framework-dependent publish instead of risking missing metadata.
RUN dotnet publish "Presentation.csproj" -c ${BUILD_CONFIGURATION} -o /app/publish /p:SelfContained=false /p:UseAppHost=false /p:PublishTrimmed=false /p:PublishSingleFile=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0-alpine@sha256:d39b72ad1534fa0faf52b488bffb0762df7ba269d120f0338713d4dda2a41bf5 AS final
WORKDIR /app
COPY --from=build /app/publish .
RUN adduser -u 1000 --disabled-password --gecos "" appuser && chown -R appuser /app
USER appuser
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=10s CMD wget -qO- http://localhost:8080/health/live || exit 1
ENTRYPOINT ["dotnet", "Presentation.dll"]
