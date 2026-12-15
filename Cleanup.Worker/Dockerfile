# See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.

# This stage is used when running from VS in fast mode (Default for Debug configuration)
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
USER $APP_UID
WORKDIR /app


# This stage is used to build the service project
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["Cleanup.Worker/Cleanup.Worker.csproj","Cleanup.Worker/"]
COPY ["Cleanup.Infra/Cleanup.Infra.csproj","Cleanup.Infra/"]
COPY ["Cleanup.Application/Cleanup.Application.csproj","Cleanup.Application/"]
COPY ["Cleanup.Domain/Cleanup.Domain.csproj","Cleanup.Domain/"]
COPY ["Cleanup.ServiceDefaults/Cleanup.ServiceDefaults.csproj","Cleanup.ServiceDefaults/"]
RUN dotnet restore "./Cleanup.Worker/Cleanup.Worker.csproj"
COPY . .
WORKDIR "/src/Cleanup.Worker"
RUN dotnet build "./Cleanup.Worker.csproj" -c $BUILD_CONFIGURATION -o /app/build

# This stage is used to publish the service project to be copied to the final stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./Cleanup.Worker.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

# This stage is used in production or when running from VS in regular mode (Default when not using the Debug configuration)
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Cleanup.Worker.dll"]