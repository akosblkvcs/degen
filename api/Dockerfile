# Build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Degen.slnx global.json Directory.Build.props Directory.Packages.props ./
COPY src/Degen.Domain/Degen.Domain.csproj src/Degen.Domain/packages.lock.json src/Degen.Domain/
COPY src/Degen.Application/Degen.Application.csproj src/Degen.Application/packages.lock.json src/Degen.Application/
COPY src/Degen.Infrastructure/Degen.Infrastructure.csproj src/Degen.Infrastructure/packages.lock.json src/Degen.Infrastructure/
COPY src/Degen.Api/Degen.Api.csproj src/Degen.Api/packages.lock.json src/Degen.Api/
RUN dotnet restore --locked-mode Degen.slnx
COPY .editorconfig ./
COPY src src
RUN dotnet publish src/Degen.Api --configuration Release --no-restore --output /app

# Run
FROM mcr.microsoft.com/dotnet/aspnet:10.0
RUN apt-get update \
    && apt-get install --yes --no-install-recommends wget \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Degen.Api.dll"]
