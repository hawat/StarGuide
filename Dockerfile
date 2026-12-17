FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /app
COPY server/Server.csproj .
RUN dotnet restore
COPY server/*.cs server/schema.sql ./
COPY server/wwwroot/ ./wwwroot/
RUN dotnet publish --no-restore -o /out
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
ENTRYPOINT ["dotnet","Server.dll"]
