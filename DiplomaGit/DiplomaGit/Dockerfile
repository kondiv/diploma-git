FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080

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
