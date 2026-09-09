# Базовый образ для выполнения (runtime)
FROM mcr.microsoft.com/dotnet/runtime:10.0 AS base
USER $APP_UID
WORKDIR /app

# Образ для сборки
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

# Копируем файлы для восстановления зависимостей
COPY ["Directory.Packages.props", "."]
COPY ["Directory.Build.props", "."]
COPY ["Migrations/Migrations.csproj", "Migrations/"]

# Восстанавливаем пакеты (слой кэшируется)
RUN dotnet restore "Migrations/Migrations.csproj"

# Копируем все остальные исходники
COPY . .

# Собираем проект
WORKDIR "/src/Migrations"
RUN dotnet build "./Migrations.csproj" -c $BUILD_CONFIGURATION -o /app/build

# Публикуем (самостоятельное приложение)
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./Migrations.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

# Финальный образ
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

# Точка входа
ENTRYPOINT ["dotnet", "Migrations.dll"]