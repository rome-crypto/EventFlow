# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

# Copy project files
COPY ["src/EventFlow.Api/EventFlow.Api.csproj", "src/EventFlow.Api/"]
COPY ["src/EventFlow.Application/EventFlow.Application.csproj", "src/EventFlow.Application/"]
COPY ["src/EventFlow.Domain/EventFlow.Domain.csproj", "src/EventFlow.Domain/"]
COPY ["src/EventFlow.Infrastructure/EventFlow.Infrastructure.csproj", "src/EventFlow.Infrastructure/"]
COPY ["src/EventFlow.Contracts/EventFlow.Contracts.csproj", "src/EventFlow.Contracts/"]

# Restore dependencies
RUN dotnet restore "src/EventFlow.Api/EventFlow.Api.csproj"

# Copy source code
COPY . .

# Publish
WORKDIR /src/src/EventFlow.Api
RUN dotnet publish "EventFlow.Api.csproj" \
    --configuration Release \
    --output /app/publish \
    /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final

WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080

EXPOSE 8080

COPY --from=build /app/publish .

USER $APP_UID

ENTRYPOINT ["dotnet", "EventFlow.Api.dll"]
