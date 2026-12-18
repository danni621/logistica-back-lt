# Imagen de la API (la misma que se desplegaría en ECS Fargate)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props Logistica.slnx ./
COPY src/ src/
COPY tests/ tests/
RUN dotnet restore src/Logistica.Api/Logistica.Api.csproj
RUN dotnet publish src/Logistica.Api/Logistica.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "Logistica.Api.dll"]
