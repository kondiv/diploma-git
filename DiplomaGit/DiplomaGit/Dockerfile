FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER root
# Сервер измеряет текст установленными шрифтами; платные Microsoft-шрифты не распространяются.
RUN apt-get update && apt-get install -y --no-install-recommends \
    git libfontconfig1 fonts-liberation2 fonts-crosextra-carlito fonts-crosextra-caladea \
    && rm -rf /var/lib/apt/lists/*
RUN mkdir -p /var/lib/diplomagit/versions && chown "$APP_UID" /var/lib/diplomagit/versions
USER $APP_UID
WORKDIR /app
EXPOSE 5000

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

# Копируем только .csproj всех проектов решения — это даёт кэшируемый слой restore
COPY ["Directory.Packages.props", "."]
COPY ["Directory.Build.props", "."]
COPY ["DiplomaGit/DiplomaGit.csproj", "DiplomaGit/"]
COPY ["DiplomaGit.Domain/DiplomaGit.Domain.csproj", "DiplomaGit.Domain/"]
COPY ["DiplomaGit.Application/DiplomaGit.Application.csproj", "DiplomaGit.Application/"]
COPY ["DiplomaGit.Infrastructure/DiplomaGit.Infrastructure.csproj", "DiplomaGit.Infrastructure/"]

RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet restore "DiplomaGit/DiplomaGit.csproj"

COPY . .

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
WORKDIR "/src/DiplomaGit"
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish "./DiplomaGit.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "DiplomaGit.dll"]
