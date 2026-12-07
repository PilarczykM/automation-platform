FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY src/Worktime.Domain/Worktime.Domain.csproj src/Worktime.Domain/
COPY src/Worktime.Application/Worktime.Application.csproj src/Worktime.Application/
COPY src/Worktime.Infrastructure/Worktime.Infrastructure.csproj src/Worktime.Infrastructure/
COPY src/Worktime.Api/Worktime.Api.csproj src/Worktime.Api/
RUN dotnet restore src/Worktime.Api/Worktime.Api.csproj
COPY src/ src/
RUN dotnet publish src/Worktime.Api/Worktime.Api.csproj -c Release --no-restore -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out ./
USER $APP_UID
ENV PORT=8080 ASPNETCORE_HTTP_PORTS=
EXPOSE 8080
ENTRYPOINT ["dotnet", "Worktime.Api.dll"]
