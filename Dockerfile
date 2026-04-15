# Stage 1: Build
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy csproj and restore
COPY ["PricingSystem.csproj", "./"]
RUN dotnet restore

# Copy all files and build
COPY . .
RUN dotnet build "PricingSystem.csproj" -c Release -o /app/build

# Stage 2: Publish
FROM build AS publish
RUN dotnet publish "PricingSystem.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Stage 3: Runtime
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=publish /app/publish .

# Expose port 8080 (Default for .NET 8)
EXPOSE 8080

# Run the app
# Note: pricing.db will be created in /app inside the container
ENTRYPOINT ["dotnet", "PricingSystem.dll"]
