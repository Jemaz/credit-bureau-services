FROM mcr.microsoft.com/dotnet/sdk:11.0 AS source
WORKDIR /repo
COPY Directory.Build.props Directory.Packages.props ./
COPY src/Directory.Build.props src/
COPY src/Common/Common.csproj src/Common/
COPY src/Identity.Api/Identity.Api.csproj src/Identity.Api/
COPY src/Customer.Api/Customer.Api.csproj src/Customer.Api/
COPY src/Loan.Api/Loan.Api.csproj src/Loan.Api/
COPY src/Scoring.Api/Scoring.Api.csproj src/Scoring.Api/
RUN for service in Identity Customer Loan Scoring; do dotnet restore "src/$service.Api" || exit 1; done
COPY src src
COPY seed seed

FROM source AS tests
COPY tests tests
RUN dotnet build tests/Unit -c Release && dotnet build tests/EndToEnd -c Release
CMD ["sh", "-c", "dotnet run --project tests/Unit -c Release --no-build && dotnet run --project tests/EndToEnd -c Release --no-build"]

FROM source AS publish
ARG SERVICE
RUN dotnet publish "src/$SERVICE.Api" -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:11.0-alpine AS service
ARG SERVICE
WORKDIR /app
COPY --from=publish /app .
RUN mkdir /keys && chown "$APP_UID" /keys
USER $APP_UID
ENV SERVICE_DLL="$SERVICE.Api.dll"
HEALTHCHECK --interval=5s --timeout=3s --start-period=30s --retries=12 CMD wget -qO- http://127.0.0.1:8080/health || exit 1
ENTRYPOINT ["sh", "-c", "exec dotnet \"$SERVICE_DLL\""]
