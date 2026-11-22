# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

# Copy project files
COPY ["src/EventFlow.Worker/EventFlow.Worker.csproj", "src/EventFlow.Worker/"]
COPY ["src/EventFlow.Application/EventFlow.Application.csproj", "src/EventFlow.Application/"]
COPY ["src/EventFlow.Domain/EventFlow.Domain.csproj", "src/EventFlow.Domain/"]
COPY ["src/EventFlow.Infrastructure/EventFlow.Infrastructure.csproj", "src/EventFlow.Infrastructure/"]

# Restore dependencies
RUN dotnet restore "src/EventFlow.Worker/EventFlow.Worker.csproj"

# Copy source code
COPY . .

# Publish
WORKDIR /src/src/EventFlow.Worker
RUN dotnet publish "EventFlow.Worker.csproj" \
    --configuration Release \
    --output /app/publish \
    /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final

WORKDIR /app

COPY --from=build /app/publish .

USER $APP_UID

ENTRYPOINT ["dotnet", "EventFlow.Worker.dll"]
