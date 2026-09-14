# Build de production / test : multi-stage.
# Stage 1 : compile avec le SDK complet (lourd, mais jamais expédié).
# Stage 2 : exécute avec l'image runtime seule (légère, sans outils de build).
#
# Le contexte de build est la RACINE du repo (pas Api/), car Api référence
# Domain, Application et Infrastructure via des ProjectReference.

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# On copie d'abord uniquement les .csproj, projet par projet, pour que Docker
# mette en cache la couche "dotnet restore" tant que les dépendances ne changent
# pas -- même si tu modifies ensuite un fichier .cs, ce restore ne sera pas
# rejoué à chaque build.
COPY Domain/Domain.csproj Domain/
COPY Application/Application.csproj Application/
COPY Infrastructure/Infrastructure.csproj Infrastructure/
COPY Api/Api.csproj Api/

RUN dotnet restore Api/Api.csproj

# Seulement maintenant on copie le reste du code source.
COPY Domain/ Domain/
COPY Application/ Application/
COPY Infrastructure/ Infrastructure/
COPY Api/ Api/

RUN dotnet publish Api/Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "Api.dll"]
