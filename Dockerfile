# For servers on the internet. At home, use start.cmd instead.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY server/*.csproj server/
RUN dotnet restore server
COPY server/ server/
RUN dotnet publish server --no-restore -c Release -o /game

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /game
COPY --from=build /game .
# Not ASPNETCORE_URLS, because appsettings.json comes before that one.
ENV URLS=http://*:3000 HighScores=/data/highscores.json
EXPOSE 3000
# A new disk belongs to root, so give /data to the user "app". The game also runs without a disk that it can write to.
# Then run it as that user, without any rights.
CMD ["sh", "-c", "mkdir -p /data; chown app:app /data; exec setpriv --reuid=app --regid=app --init-groups --bounding-set=-all --no-new-privs dotnet Asteroids.Server.dll"]
