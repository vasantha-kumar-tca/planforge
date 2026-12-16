# API image (ADR 0027). Build context is the repository root:
#   docker build -f src/App/PlanForge.Api/Dockerfile .
# Configuration comes from the environment (see compose.yaml); nothing is baked into the image.

# SDK 11 matches global.json; the app targets net10.0, so it runs on the .NET 10 runtime.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Restore first, from project files only, so this layer is cached until a package changes.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Agents/Directory.Build.props src/Agents/
COPY src/Agents/PlanForge.Agents.Abstractions/*.csproj src/Agents/PlanForge.Agents.Abstractions/
COPY src/Agents/PlanForge.Agents/*.csproj src/Agents/PlanForge.Agents/
COPY src/Agents/PlanForge.Agents.Presentation/*.csproj src/Agents/PlanForge.Agents.Presentation/
COPY src/App/PlanForge.Domain/*.csproj src/App/PlanForge.Domain/
COPY src/App/PlanForge.Application.Contracts/*.csproj src/App/PlanForge.Application.Contracts/
COPY src/App/PlanForge.Application/*.csproj src/App/PlanForge.Application/
COPY src/App/PlanForge.Infrastructure/*.csproj src/App/PlanForge.Infrastructure/
COPY src/App/PlanForge.Api/*.csproj src/App/PlanForge.Api/
RUN dotnet restore src/App/PlanForge.Api

# Warnings stay errors, exactly like the local build.
COPY src/App src/App
COPY src/Agents src/Agents
RUN dotnet publish src/App/PlanForge.Api -c Release --no-restore -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
# curl is only for the container health check.
RUN apt-get update \
    && apt-get install --no-install-recommends -y curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
# A new named volume mounted here inherits this owner, so the non-root user can write uploads.
RUN mkdir /app/data && chown $APP_UID /app/data
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "PlanForge.Api.dll"]
