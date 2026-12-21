# Önce SDK ile projeyi derler, sonra yayın çıktısını daha küçük çalışma imajına kopyalar.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY StudioManagement.csproj packages.lock.json ./
RUN dotnet restore --locked-mode
COPY . .
RUN dotnet publish StudioManagement.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_ENVIRONMENT=Production \
    Demo__Public=true \
    Storage__Provider=Memory \
    AllowedHosts=* \
    PORT=10000
USER $APP_UID
EXPOSE 10000
ENTRYPOINT ["dotnet", "StudioManagement.dll"]
