FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/StockGenie.Api/StockGenie.Api.csproj src/StockGenie.Api/packages.lock.json src/StockGenie.Api/
# Resolved before the sources are copied, so a source change does not download the packages again.
RUN dotnet restore --locked-mode src/StockGenie.Api
COPY seed seed
COPY src src
RUN dotnet publish --no-restore -c Release -o /app src/StockGenie.Api

FROM mcr.microsoft.com/dotnet/aspnet:10.0
COPY --from=build /app /app
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["/app/StockGenie.Api"]
CMD ["serve"]
