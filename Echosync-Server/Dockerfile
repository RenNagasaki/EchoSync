FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Echosync-Data/Echosync-Data.csproj Echosync-Data/
COPY Echosync-Server/Echosync-Server.csproj Echosync-Server/
RUN dotnet restore Echosync-Server/Echosync-Server.csproj

COPY Echosync-Data/ Echosync-Data/
COPY Echosync-Server/ Echosync-Server/
RUN dotnet publish Echosync-Server/Echosync-Server.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
RUN mkdir -p /app/Logs && chown "$APP_UID" /app/Logs

# Kestrel binds port 2053 itself; the image default of 8080 would only add an override warning.
ENV ASPNETCORE_HTTP_PORTS=
USER $APP_UID

EXPOSE 2053

ENTRYPOINT ["dotnet", "Echosync-Server.dll"]
