FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY FinTransfer.API/FinTransfer.API.csproj FinTransfer.API/
RUN dotnet restore FinTransfer.API/FinTransfer.API.csproj
COPY FinTransfer.API/ FinTransfer.API/
RUN dotnet publish FinTransfer.API/FinTransfer.API.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "FinTransfer.API.dll"]
