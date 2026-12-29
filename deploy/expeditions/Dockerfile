FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
# Preserve access for the unprivileged user even after extraction under umask 077.
COPY --chown=$APP_UID:$APP_UID app/ ./
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "BossOfTheDungeons.ExpeditionHost.dll"]
