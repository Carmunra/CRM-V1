FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/Renaissance.Api/Renaissance.Api.csproj src/Renaissance.Api/
RUN dotnet restore src/Renaissance.Api/Renaissance.Api.csproj

COPY src/Renaissance.Api/ src/Renaissance.Api/
RUN dotnet publish src/Renaissance.Api/Renaissance.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_ENVIRONMENT=Production
COPY --from=build /app/publish ./

USER app
EXPOSE 8080

ENTRYPOINT ["sh", "-c", "exec dotnet Renaissance.Api.dll --urls http://0.0.0.0:${PORT:-8080}"]
