# Builds and runs the ASP.NET Core API inside a container.
# This keeps the app runtime consistent when used with Docker Compose.
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Copy project file first so Docker can cache NuGet restore when code changes.
COPY RealTimeNotificationSystem.csproj .
RUN dotnet restore

# Copy the rest of the source and publish a release build.
COPY . .
RUN dotnet publish -c Release -o /app/publish --no-restore

# Runtime image is smaller than the SDK image and only runs the compiled app.
FROM mcr.microsoft.com/dotnet/aspnet:9.0
WORKDIR /app
COPY --from=build /app/publish .

# The API listens on port 8080 inside the container.
EXPOSE 8080
ENTRYPOINT ["dotnet", "RealTimeNotificationSystem.dll"]
