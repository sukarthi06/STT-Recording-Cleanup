# See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.

# This stage is used when running from VS in fast mode (Default for Debug configuration)
FROM mcr.microsoft.com/azure-functions/dotnet-isolated:4-dotnet-isolated11.0-chiseled AS base
COPY --from=mcr.microsoft.com/dotnet/aspnet:11.0 /usr/share/dotnet /usr/share/dotnet
ENV DOTNET_ROOT=/usr/share/dotnet
ENV PATH="/usr/share/dotnet:${PATH}" \
    FUNCTIONS_WORKER_RUNTIME=dotnet-isolated
WORKDIR /home/site/wwwroot
EXPOSE 80


# This stage is used to build the service project
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["global.json","."]
COPY ["Cleanup.Function/Cleanup.Function.csproj","Cleanup.Function/"]
COPY ["Cleanup.Infra/Cleanup.Infra.csproj","Cleanup.Infra/"]
COPY ["Cleanup.Application/Cleanup.Application.csproj","Cleanup.Application/"]
COPY ["Cleanup.Domain/Cleanup.Domain.csproj","Cleanup.Domain/"]
COPY ["Cleanup.ServiceDefaults/Cleanup.ServiceDefaults.csproj","Cleanup.ServiceDefaults/"]
RUN dotnet restore "./Cleanup.Function/Cleanup.Function.csproj"
COPY . .
WORKDIR "/src/Cleanup.Function"
RUN dotnet build "./Cleanup.Function.csproj" -c $BUILD_CONFIGURATION -o /app/build

# This stage is used to publish the service project to be copied to the final stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./Cleanup.Function.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

# This stage is used in production or when running from VS in regular mode (Default when not using the Debug configuration)
FROM base AS final
WORKDIR /home/site/wwwroot
COPY --from=publish /app/publish .
ENV AzureWebJobsScriptRoot=/home/site/wwwroot \
    AzureFunctionsJobHost__Logging__Console__IsEnabled=true