FROM mcr.microsoft.com/dotnet/sdk:11.0@sha256:df45bb838cf806ad4436aac1bf2246187824dd6b87c7c6d08b35238a33a57112

# One-shot database migration job for the local compose stack.
# The repo's canonical schema history lives in Infrastructure/Persistence/Migrations
# (the root migrate.sql is stale, see docs/07-operations/deployment.md), so the
# schema is applied with `dotnet ef database update`, not with a raw SQL script.
# Base image digest matches Presentation/Dockerfile (refresh both together).
WORKDIR /src
COPY . .
RUN dotnet restore "Presentation/Presentation.csproj"
RUN dotnet tool restore

ENTRYPOINT ["dotnet", "ef", "database", "update", \
            "--project", "Infrastructure", \
            "--startup-project", "Presentation", \
            "--connection", "$ConnectionStrings__DefaultConnection"]
